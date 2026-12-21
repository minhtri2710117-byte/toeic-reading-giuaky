using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.Runtime.Session;
using Abp.UI;
using Microsoft.EntityFrameworkCore;
using TOEIC.Exams.Dto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TOEIC.Exams;

/// <summary>Sinh viên chọn đề, làm bài (đếm ngược 75 phút), nộp bài và xem kết quả.</summary>
[AbpAuthorize]
public class StudentExamAppService : TOEICAppServiceBase, IStudentExamAppService
{
    /// <summary>Thời gian châm chước (giây) cho độ trễ mạng khi ứng dụng tự động nộp bài lúc hết giờ.</summary>
    private const int GraceSeconds = 60;

    private readonly IRepository<Exam> _exams;
    private readonly IRepository<ExamAttempt> _attempts;
    private readonly IRepository<AttemptAnswer> _answers;
    private readonly ExamPaperBuilder _builder;

    public StudentExamAppService(
        IRepository<Exam> exams,
        IRepository<ExamAttempt> attempts,
        IRepository<AttemptAnswer> answers,
        ExamPaperBuilder builder)
    {
        _exams = exams;
        _attempts = attempts;
        _answers = answers;
        _builder = builder;
    }

    public async Task<List<StudentExamItemDto>> GetExamsAsync()
    {
        long userId = AbpSession.GetUserId();
        var exams = await _exams.GetAll().Where(e => e.Status == ExamStatus.Published)
            .OrderByDescending(e => e.PublishedTime).ToListAsync();
        var ids = exams.Select(e => e.Id).ToList();
        var mine = await _attempts.GetAll().Where(a => a.UserId == userId && ids.Contains(a.ExamId)).ToListAsync();
        var now = DateTime.UtcNow;

        return exams.Select(e =>
        {
            var my = mine.Where(a => a.ExamId == e.Id).ToList();
            var done = my.Where(a => a.Status != AttemptStatus.InProgress).ToList();
            var running = my.FirstOrDefault(a => a.Status == AttemptStatus.InProgress && a.DeadlineTime > now);
            return new StudentExamItemDto
            {
                Id = e.Id,
                Name = e.Name,
                DurationMinutes = e.DurationMinutes,
                TotalQuestions = e.TotalQuestions,
                PublishedTime = e.PublishedTime,
                MyAttemptCount = done.Count,
                MyBestScore = done.Count > 0 ? done.Max(a => a.Score) : null,
                InProgressAttemptId = running?.Id
            };
        }).ToList();
    }

    [UnitOfWork]
    public async Task<AttemptPaperDto> StartAttemptAsync(StartAttemptInput input)
    {
        long userId = AbpSession.GetUserId();
        var exam = await LoadFullAsync(input.ExamId);
        if (exam.Status != ExamStatus.Published) throw new UserFriendlyException("Đề thi này hiện chưa mở cho sinh viên làm bài.");

        var now = DateTime.UtcNow;
        var running = await _attempts.GetAll().Where(a => a.UserId == userId && a.ExamId == exam.Id && a.Status == AttemptStatus.InProgress).ToListAsync();
        foreach (var a in running)
        {
            if (a.DeadlineTime + TimeSpan.FromSeconds(GraceSeconds) < now) { await FinalizeAsync(exam, a, true); continue; }
            if (a.DeadlineTime <= now) { await FinalizeAsync(exam, a, true); continue; }
            return await BuildPaperAsync(exam, a, false);   // tiếp tục lượt đang làm dở
        }

        int seed = Random.Shared.Next(1, int.MaxValue);
        var layout = _builder.BuildLayout(exam, seed);
        var attempt = new ExamAttempt
        {
            ExamId = exam.Id,
            UserId = userId,
            StartTime = now,
            DeadlineTime = now.AddMinutes(exam.DurationMinutes),
            Status = AttemptStatus.InProgress,
            Seed = seed,
            LayoutJson = _builder.Serialize(layout),
            TotalQuestions = layout.Count
        };
        await _attempts.InsertAsync(attempt);
        await CurrentUnitOfWork.SaveChangesAsync();
        return _builder.BuildPaper(exam, attempt, new Dictionary<int, AttemptAnswer>(), false);
    }

    public async Task<AttemptPaperDto> GetAttemptAsync(EntityDto<int> input)
    {
        var attempt = await GetOwnAttemptAsync(input.Id);
        var exam = await LoadFullAsync(attempt.ExamId);
        if (attempt.Status == AttemptStatus.InProgress && attempt.DeadlineTime <= DateTime.UtcNow)
            await FinalizeAsync(exam, attempt, true);
        return await BuildPaperAsync(exam, attempt, attempt.Status != AttemptStatus.InProgress);
    }

    public async Task SaveAnswersAsync(SaveAnswersInput input)
    {
        var attempt = await GetOwnAttemptAsync(input.AttemptId);
        if (attempt.Status != AttemptStatus.InProgress) return;
        if (DateTime.UtcNow > attempt.DeadlineTime + TimeSpan.FromSeconds(GraceSeconds)) return;   // hết giờ: khóa chọn đáp án
        var exam = await LoadFullAsync(attempt.ExamId);
        await UpsertAnswersAsync(exam, attempt, input.Answers);
    }

    [UnitOfWork]
    public async Task<AttemptResultDto> SubmitAsync(SubmitAttemptInput input)
    {
        var attempt = await GetOwnAttemptAsync(input.AttemptId);
        var exam = await LoadFullAsync(attempt.ExamId);
        if (attempt.Status == AttemptStatus.InProgress)
        {
            var now = DateTime.UtcNow;
            bool inTime = now <= attempt.DeadlineTime + TimeSpan.FromSeconds(GraceSeconds);
            if (inTime && input.Answers != null) await UpsertAnswersAsync(exam, attempt, input.Answers);
            await FinalizeAsync(exam, attempt, input.AutoSubmit || now > attempt.DeadlineTime);
        }
        return await BuildResultAsync(exam, attempt);
    }

    public async Task<AttemptResultDto> GetResultAsync(EntityDto<int> input)
    {
        var attempt = await GetOwnAttemptAsync(input.Id);
        var exam = await LoadFullAsync(attempt.ExamId);
        if (attempt.Status == AttemptStatus.InProgress)
        {
            if (attempt.DeadlineTime > DateTime.UtcNow) throw new UserFriendlyException("Bài thi chưa được nộp.");
            await FinalizeAsync(exam, attempt, true);
        }
        return await BuildResultAsync(exam, attempt);
    }

    public async Task<List<AttemptHistoryItemDto>> GetMyAttemptsAsync()
    {
        long userId = AbpSession.GetUserId();
        var list = await _attempts.GetAll().Include(a => a.Exam)
            .Where(a => a.UserId == userId && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.StartTime).Take(50).ToListAsync();
        return list.Select(a => new AttemptHistoryItemDto
        {
            AttemptId = a.Id,
            ExamId = a.ExamId,
            ExamName = a.Exam.Name,
            Status = a.Status,
            StartTime = a.StartTime,
            SubmitTime = a.SubmitTime,
            CorrectCount = a.CorrectCount,
            TotalQuestions = a.TotalQuestions,
            Score = a.Score
        }).ToList();
    }

    #region nội bộ

    private async Task<ExamAttempt> GetOwnAttemptAsync(int id)
    {
        long userId = AbpSession.GetUserId();
        var attempt = await _attempts.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
        if (attempt == null) throw new UserFriendlyException("Không tìm thấy lượt làm bài.");
        return attempt;
    }

    private async Task<Exam> LoadFullAsync(int examId)
    {
        // Vẫn đọc được đề đã bị xóa mềm để xem lại kết quả cũ
        using (CurrentUnitOfWork.DisableFilter(Abp.Domain.Uow.AbpDataFilters.SoftDelete))
        {
            var exam = await _exams.GetAll()
                .Include(e => e.Parts).ThenInclude(p => p.Groups)
                .Include(e => e.Parts).ThenInclude(p => p.Questions).ThenInclude(q => q.Options)
                .AsSplitQuery()
                .FirstOrDefaultAsync(e => e.Id == examId);
            if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");
            return exam;
        }
    }

    private async Task<AttemptPaperDto> BuildPaperAsync(Exam exam, ExamAttempt attempt, bool withAnswers)
    {
        var rows = await _answers.GetAll().Where(a => a.AttemptId == attempt.Id).ToListAsync();
        return _builder.BuildPaper(exam, attempt, rows.ToDictionary(a => a.QuestionId), withAnswers);
    }

    private async Task UpsertAnswersAsync(Exam exam, ExamAttempt attempt, List<AnswerInput> inputs)
    {
        if (inputs == null || inputs.Count == 0) return;
        var questions = exam.Parts.SelectMany(p => p.Questions).ToDictionary(q => q.Id);
        var rows = await _answers.GetAll().Where(a => a.AttemptId == attempt.Id).ToListAsync();
        foreach (var ai in inputs)
        {
            if (!questions.TryGetValue(ai.QuestionId, out var q)) continue;
            int? optionId = ai.OptionId != null && q.Options.Any(o => o.Id == ai.OptionId) ? ai.OptionId : null;
            var row = rows.FirstOrDefault(r => r.QuestionId == ai.QuestionId);
            if (row == null)
            {
                row = new AttemptAnswer { AttemptId = attempt.Id, QuestionId = ai.QuestionId };
                await _answers.InsertAsync(row);
                rows.Add(row);
            }
            row.SelectedOptionId = optionId;
        }
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    /// <summary>Chấm điểm tự động: so khớp đáp án sinh viên chọn với đáp án đúng của đề.</summary>
    private async Task FinalizeAsync(Exam exam, ExamAttempt attempt, bool auto)
    {
        var questions = exam.Parts.SelectMany(p => p.Questions).ToDictionary(q => q.Id);
        var layout = _builder.Deserialize(attempt.LayoutJson);
        var rows = await _answers.GetAll().Where(a => a.AttemptId == attempt.Id).ToListAsync();

        int correct = 0, wrong = 0, skipped = 0;
        foreach (var entry in layout)
        {
            var q = questions[entry.Q];
            var row = rows.FirstOrDefault(r => r.QuestionId == q.Id);
            if (row == null)
            {
                row = new AttemptAnswer { AttemptId = attempt.Id, QuestionId = q.Id };
                await _answers.InsertAsync(row);
                rows.Add(row);
            }

            var correctOptionId = q.Options.First(o => o.IsCorrect).Id;
            if (row.SelectedOptionId == null) { row.IsCorrect = false; skipped++; }
            else if (row.SelectedOptionId == correctOptionId) { row.IsCorrect = true; correct++; }
            else { row.IsCorrect = false; wrong++; }
        }

        attempt.CorrectCount = correct;
        attempt.WrongCount = wrong;
        attempt.SkippedCount = skipped;
        attempt.TotalQuestions = layout.Count;
        attempt.Score = ExamPaperBuilder.ToToeicScore(correct, layout.Count);
        var now = DateTime.UtcNow;
        attempt.SubmitTime = now > attempt.DeadlineTime ? attempt.DeadlineTime : now;
        attempt.Status = auto ? AttemptStatus.AutoSubmitted : AttemptStatus.Submitted;
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    private async Task<AttemptResultDto> BuildResultAsync(Exam exam, ExamAttempt attempt)
    {
        var paper = await BuildPaperAsync(exam, attempt, true);
        return new AttemptResultDto
        {
            AttemptId = attempt.Id,
            ExamId = exam.Id,
            ExamName = exam.Name,
            Status = attempt.Status,
            StartTime = attempt.StartTime,
            SubmitTime = attempt.SubmitTime,
            UsedSeconds = (int)Math.Max(0, ((attempt.SubmitTime ?? attempt.DeadlineTime) - attempt.StartTime).TotalSeconds),
            TotalQuestions = attempt.TotalQuestions,
            CorrectCount = attempt.CorrectCount,
            WrongCount = attempt.WrongCount,
            SkippedCount = attempt.SkippedCount,
            Score = attempt.Score,
            Paper = paper
        };
    }

    #endregion
}
