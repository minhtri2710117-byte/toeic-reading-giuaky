using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.UI;
using Microsoft.EntityFrameworkCore;
using TOEIC.Authorization;
using TOEIC.Exams.Dto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TOEIC.Exams;

[AbpAuthorize(PermissionNames.Pages_Exams)]
public class ExamAppService : TOEICAppServiceBase, IExamAppService
{
    private readonly IRepository<Exam> _exams;
    private readonly IRepository<ExamPart> _parts;
    private readonly IRepository<QuestionGroup> _groups;
    private readonly IRepository<Question> _questions;
    private readonly IRepository<ExamAttempt> _attempts;
    private readonly IRepository<AttemptAnswer> _answers;

    public ExamAppService(
        IRepository<Exam> exams,
        IRepository<ExamPart> parts,
        IRepository<QuestionGroup> groups,
        IRepository<Question> questions,
        IRepository<ExamAttempt> attempts,
        IRepository<AttemptAnswer> answers)
    {
        _exams = exams;
        _parts = parts;
        _groups = groups;
        _questions = questions;
        _attempts = attempts;
        _answers = answers;
    }

    public static string StatusText(ExamStatus s) => s switch
    {
        ExamStatus.Draft => "Nháp (chưa xuất bản)",
        ExamStatus.Published => "Đang mở thi",
        ExamStatus.Closed => "Đã đóng",
        _ => s.ToString()
    };

    #region danh sách / chi tiết

    public async Task<PagedResultDto<ExamListItemDto>> GetAllAsync(PagedAndSortedResultRequestDto input)
    {
        var query = _exams.GetAll();
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(e => e.CreationTime)
            .Skip(input.SkipCount).Take(input.MaxResultCount > 0 ? input.MaxResultCount : 100)
            .ToListAsync();

        var ids = items.Select(e => e.Id).ToList();
        var counts = await _attempts.GetAll()
            .Where(a => ids.Contains(a.ExamId) && a.Status != AttemptStatus.InProgress)
            .GroupBy(a => a.ExamId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();

        var dtos = items.Select(e => new ExamListItemDto
        {
            Id = e.Id,
            Name = e.Name,
            DurationMinutes = e.DurationMinutes,
            TotalQuestions = e.TotalQuestions,
            Status = e.Status,
            StatusText = StatusText(e.Status),
            CreationTime = e.CreationTime,
            PublishedTime = e.PublishedTime,
            SourceFileName = e.SourceFileName,
            AttemptCount = counts.FirstOrDefault(c => c.Key == e.Id)?.Count ?? 0
        }).ToList();
        return new PagedResultDto<ExamListItemDto>(total, dtos);
    }

    public async Task<ExamDetailDto> GetAsync(EntityDto<int> input)
    {
        var exam = await LoadFullAsync(input.Id);
        var attemptCount = await _attempts.CountAsync(a => a.ExamId == exam.Id && a.Status != AttemptStatus.InProgress);
        var dto = new ExamDetailDto
        {
            Id = exam.Id,
            Name = exam.Name,
            DurationMinutes = exam.DurationMinutes,
            TotalQuestions = exam.TotalQuestions,
            Status = exam.Status,
            StatusText = StatusText(exam.Status),
            SourceFileName = exam.SourceFileName,
            AttemptCount = attemptCount
        };

        foreach (var part in exam.Parts.OrderBy(p => p.PartNumber))
        {
            var pd = new PartDto
            {
                Id = part.Id,
                PartNumber = part.PartNumber,
                Directions = part.Directions,
                ShuffleQuestions = part.ShuffleQuestions,
                QuestionCount = part.Questions.Count
            };
            if (part.PartNumber == 5)
            {
                foreach (var q in part.Questions.OrderBy(q => q.OrderIndex))
                    pd.Sections.Add(new SectionDto { FromNumber = q.Number, ToNumber = q.Number, Questions = { ToDto(q) } });
            }
            else
            {
                foreach (var g in part.Groups.OrderBy(g => g.OrderIndex))
                {
                    var sd = new SectionDto
                    {
                        GroupId = g.Id,
                        Title = g.Title,
                        FromNumber = g.FromNumber,
                        ToNumber = g.ToNumber,
                        PassageHtml = ExamPaperBuilder.RenderPassage(g.PassageHtml, null)
                    };
                    foreach (var q in part.Questions.Where(q => q.GroupId == g.Id).OrderBy(q => q.OrderIndex)) sd.Questions.Add(ToDto(q));
                    pd.Sections.Add(sd);
                }
            }
            dto.Parts.Add(pd);
        }
        return dto;
    }

    private static QuestionDto ToDto(Question q) => new()
    {
        Id = q.Id,
        Number = q.Number,
        Content = q.Content,
        Hint = q.Hint,
        CorrectLabel = q.CorrectLabel,
        ShuffleOptions = q.ShuffleOptions,
        Options = q.Options.OrderBy(o => o.OrderIndex).Select(o => new OptionDto { Id = o.Id, Label = o.Label, Content = o.Content }).ToList()
    };

    private async Task<Exam> LoadFullAsync(int id)
    {
        var exam = await _exams.GetAll()
            .Include(e => e.Parts).ThenInclude(p => p.Groups)
            .Include(e => e.Parts).ThenInclude(p => p.Questions).ThenInclude(q => q.Options)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id);
        if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");
        return exam;
    }

    #endregion

    #region chỉnh sửa

    private static void EnsureEditable(Exam exam)
    {
        if (exam.Status == ExamStatus.Published)
            throw new UserFriendlyException("Đề thi đang mở cho sinh viên thi. Hãy bấm \"Đóng ca thi\" trước khi chỉnh sửa nội dung.");
    }

    public async Task UpdateInfoAsync(UpdateExamInfoInput input)
    {
        var exam = await _exams.GetAsync(input.Id);
        EnsureEditable(exam);
        exam.Name = input.Name.Trim();
        exam.DurationMinutes = input.DurationMinutes;
    }

    public async Task UpdatePartAsync(UpdatePartInput input)
    {
        var part = await _parts.GetAll().Include(p => p.Exam).FirstOrDefaultAsync(p => p.Id == input.Id)
                   ?? throw new UserFriendlyException("Không tìm thấy Part.");
        EnsureEditable(part.Exam);
        part.Directions = input.Directions;
        part.ShuffleQuestions = input.ShuffleQuestions;
    }

    public async Task UpdateGroupAsync(UpdateGroupInput input)
    {
        var group = await _groups.GetAll().Include(g => g.Part).ThenInclude(p => p.Exam).Include(g => g.Questions)
                        .FirstOrDefaultAsync(g => g.Id == input.Id)
                    ?? throw new UserFriendlyException("Không tìm thấy bài đọc.");
        EnsureEditable(group.Part.Exam);

        var html = Sanitize(input.PassageHtml);
        if (string.IsNullOrWhiteSpace(Regex.Replace(html, "<[^>]+>", "")) && !html.Contains("<img"))
            throw new UserFriendlyException("Nội dung bài đọc không được để trống.");

        if (group.Part.PartNumber == 6)
        {
            var blanks = Regex.Matches(html, "data-q=\"(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            foreach (var q in group.Questions)
                if (!blanks.Contains(q.Number))
                    throw new UserFriendlyException($"Bài đọc Part 6 phải giữ chỗ trống cho câu {q.Number} (ký hiệu [[{q.Number}]]).");
        }

        group.Title = input.Title?.Trim();
        group.PassageHtml = html;
    }

    public async Task UpdateQuestionAsync(UpdateQuestionInput input)
    {
        var q = await _questions.GetAll().Include(x => x.Options).Include(x => x.Part).ThenInclude(p => p.Exam)
                    .FirstOrDefaultAsync(x => x.Id == input.Id)
                ?? throw new UserFriendlyException("Không tìm thấy câu hỏi.");
        EnsureEditable(q.Part.Exam);

        if (q.Part.PartNumber != 6 && string.IsNullOrWhiteSpace(input.Content))
            throw new UserFriendlyException("Nội dung câu hỏi không được để trống.");
        if (input.Options.Count != q.Options.Count) throw new UserFriendlyException("Số lượng đáp án không hợp lệ.");

        var texts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var oi in input.Options)
        {
            var opt = q.Options.FirstOrDefault(o => o.Id == oi.Id) ?? throw new UserFriendlyException("Đáp án không thuộc câu hỏi này.");
            var text = (oi.Content ?? "").Trim();
            if (text.Length == 0) throw new UserFriendlyException($"Đáp án ({opt.Label}) không được để trống.");
            if (!texts.Add(Regex.Replace(text, @"\s+", " "))) throw new UserFriendlyException("Có hai đáp án trùng nội dung.");
            opt.Content = text;
        }
        if (!q.Options.Any(o => o.Label == input.CorrectLabel)) throw new UserFriendlyException("Đáp án đúng không hợp lệ.");

        foreach (var o in q.Options) o.IsCorrect = o.Label == input.CorrectLabel;
        q.CorrectLabel = input.CorrectLabel;
        q.Content = (input.Content ?? "").Trim();
        q.Hint = (input.Hint ?? "").Trim();
        q.ShuffleOptions = input.ShuffleOptions;

        // không cho trùng nội dung với câu khác trong cùng đề
        if (!string.IsNullOrWhiteSpace(q.Content))
        {
            var examId = q.Part.ExamId;
            var norm = Regex.Replace(q.Content, @"\s+", " ").ToLower();
            var others = await _questions.GetAll().Where(x => x.Part.ExamId == examId && x.Id != q.Id).Select(x => x.Content).ToListAsync();
            if (others.Any(c => Regex.Replace(c ?? "", @"\s+", " ").Trim().ToLower() == norm))
                throw new UserFriendlyException("Nội dung câu hỏi bị trùng với một câu khác trong đề.");
        }
    }

    private static string Sanitize(string html)
    {
        html ??= "";
        html = Regex.Replace(html, @"\[\[(\d+)\]\]", "<span class=\"blank\" data-q=\"$1\"></span>");
        html = Regex.Replace(html, @"<\s*(script|iframe|object|embed)[^>]*>.*?<\s*/\s*\1\s*>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"\son\w+\s*=\s*(""[^""]*""|'[^']*')", "", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"javascript:", "", RegexOptions.IgnoreCase);
        return html.Trim();
    }

    #endregion

    #region xuất bản

    public async Task PublishAsync(EntityDto<int> input)
    {
        var exam = await _exams.GetAsync(input.Id);
        if (exam.Status == ExamStatus.Published) return;
        if (exam.TotalQuestions <= 0) throw new UserFriendlyException("Đề thi chưa có câu hỏi.");
        exam.Status = ExamStatus.Published;
        exam.PublishedTime = DateTime.UtcNow;
    }

    public async Task CloseAsync(EntityDto<int> input)
    {
        var exam = await _exams.GetAsync(input.Id);
        if (exam.Status != ExamStatus.Published) throw new UserFriendlyException("Đề thi chưa được xuất bản.");
        exam.Status = ExamStatus.Closed;
    }

    public async Task DeleteAsync(EntityDto<int> input)
    {
        var exam = await _exams.GetAsync(input.Id);
        if (exam.Status == ExamStatus.Published) throw new UserFriendlyException("Không thể xóa đề thi đang mở thi. Hãy đóng ca thi trước.");
        await _exams.DeleteAsync(exam);
    }

    #endregion

    #region thống kê

    public async Task<List<ExamOverviewItemDto>> GetOverviewAsync()
    {
        var exams = await _exams.GetAll().OrderByDescending(e => e.CreationTime).ToListAsync();
        var stats = await _attempts.GetAll().Where(a => a.Status != AttemptStatus.InProgress)
            .GroupBy(a => a.ExamId)
            .Select(g => new { g.Key, Count = g.Count(), AvgCorrect = g.Average(a => (double)a.CorrectCount), AvgScore = g.Average(a => (double)a.Score) })
            .ToListAsync();

        return exams.Select(e =>
        {
            var s = stats.FirstOrDefault(x => x.Key == e.Id);
            return new ExamOverviewItemDto
            {
                Id = e.Id,
                Name = e.Name,
                Status = e.Status,
                StatusText = StatusText(e.Status),
                TotalQuestions = e.TotalQuestions,
                AttemptCount = s?.Count ?? 0,
                AverageCorrect = Math.Round(s?.AvgCorrect ?? 0, 1),
                AverageScore = Math.Round(s?.AvgScore ?? 0, 1)
            };
        }).ToList();
    }

    public async Task<ExamStatisticsDto> GetStatisticsAsync(EntityDto<int> input)
    {
        var exam = await _exams.GetAsync(input.Id);
        var done = _attempts.GetAll().Where(a => a.ExamId == exam.Id && a.Status != AttemptStatus.InProgress);
        var attemptCount = await done.CountAsync();

        var dto = new ExamStatisticsDto { Id = exam.Id, Name = exam.Name, TotalQuestions = exam.TotalQuestions, AttemptCount = attemptCount };
        if (attemptCount == 0) return dto;

        dto.AverageCorrect = Math.Round(await done.AverageAsync(a => (double)a.CorrectCount), 1);
        dto.AverageScore = Math.Round(await done.AverageAsync(a => (double)a.Score), 1);
        dto.MaxScore = await done.MaxAsync(a => a.Score);
        dto.MinScore = await done.MinAsync(a => a.Score);

        var answers = from a in _answers.GetAll()
                      join at in done on a.AttemptId equals at.Id
                      select a;

        var wrong = await answers.Where(a => a.SelectedOptionId != null && !a.IsCorrect)
            .GroupBy(a => a.QuestionId).Select(g => new { QuestionId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.QuestionId).Take(10).ToListAsync();

        var ids = wrong.Select(w => w.QuestionId).ToList();
        var skipped = await answers.Where(a => ids.Contains(a.QuestionId) && a.SelectedOptionId == null)
            .GroupBy(a => a.QuestionId).Select(g => new { QuestionId = g.Key, Count = g.Count() }).ToListAsync();
        var qs = await _questions.GetAll().Include(q => q.Part).Where(q => ids.Contains(q.Id)).ToListAsync();

        foreach (var w in wrong)
        {
            var q = qs.First(x => x.Id == w.QuestionId);
            dto.TopWrongQuestions.Add(new WrongQuestionDto
            {
                QuestionId = q.Id,
                Number = q.Number,
                PartNumber = q.Part.PartNumber,
                Content = string.IsNullOrWhiteSpace(q.Content) ? $"Câu {q.Number} (Part {q.Part.PartNumber}) - chỗ trống trong bài đọc" : q.Content,
                WrongCount = w.Count,
                SkippedCount = skipped.FirstOrDefault(s => s.QuestionId == w.QuestionId)?.Count ?? 0,
                TotalAttempts = attemptCount,
                WrongRate = Math.Round(100.0 * w.Count / attemptCount, 1),
                CorrectLabel = q.CorrectLabel
            });
        }
        return dto;
    }

    #endregion
}
