using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.UI;
using TOEIC.Exams.Dto;
using TOEIC.Exams.Import;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace TOEIC.Exams;

/// <summary>
/// Import đề thi từ file Word. Quy tắc: đọc + kiểm tra TOÀN BỘ file trước; chỉ khi không có lỗi nào
/// mới ghi vào CSDL (trong một transaction duy nhất). Có lỗi => không lưu gì cả.
/// </summary>
public class ExamImportService : ITransientDependency
{
    private readonly ExamDocxParser _parser;
    private readonly IRepository<Exam> _exams;
    private readonly IExamImageStorage _imageStorage;
    private readonly IUnitOfWorkManager _uowManager;

    public ExamImportService(ExamDocxParser parser, IRepository<Exam> exams, IExamImageStorage imageStorage, IUnitOfWorkManager uowManager)
    {
        _parser = parser;
        _exams = exams;
        _imageStorage = imageStorage;
        _uowManager = uowManager;
    }

    public async Task<ImportExamResultDto> ImportAsync(Stream stream, string fileName)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".docx", StringComparison.OrdinalIgnoreCase))
            throw new UserFriendlyException("Chỉ hỗ trợ file Word định dạng .docx.");

        var parsed = _parser.Parse(stream, TOEICConsts.ExamTagPrefix);
        var result = new ImportExamResultDto { ExamName = parsed.Title };

        if (parsed.HasErrors)
        {
            result.Success = false;
            result.Errors = parsed.Errors
                .OrderBy(e => e.Line).ThenBy(e => e.QuestionNumber ?? 0)
                .Select(e => new ImportErrorDto { Line = e.Line, QuestionNumber = e.QuestionNumber, Message = e.Message })
                .ToList();
            return result;
        }

        // Không có lỗi -> lưu hình ảnh rồi lưu đề
        var urls = parsed.Images.ToDictionary(i => i.Token, i => _imageStorage.Save(i.Bytes, i.Extension));
        string Fix(string html)
        {
            if (string.IsNullOrEmpty(html)) return html;
            foreach (var kv in urls) html = html.Replace(kv.Key, kv.Value);
            return html;
        }

        var exam = new Exam
        {
            Name = parsed.Title.Trim(),
            DurationMinutes = parsed.DurationMinutes,
            StartNumber = ExamDocxParser.FirstNumber,
            Status = ExamStatus.Draft,
            SourceFileName = Path.GetFileName(fileName)
        };

        foreach (var pp in parsed.Parts)
        {
            var part = new ExamPart
            {
                Exam = exam,
                PartNumber = pp.Number,
                Directions = pp.Directions,
                ShuffleQuestions = pp.ShuffleQuestions
            };
            exam.Parts.Add(part);

            int groupOrder = 0;
            foreach (var pg in pp.Groups)
            {
                var group = new QuestionGroup
                {
                    Part = part,
                    OrderIndex = ++groupOrder,
                    FromNumber = pg.From,
                    ToNumber = pg.To,
                    Title = pg.Title,
                    PassageHtml = Fix(pg.Html)
                };
                part.Groups.Add(group);

                int qOrder = 0;
                foreach (var pq in pg.Questions) AddQuestion(part, group, pq, ++qOrder);
            }

            if (pp.Number == 5)
            {
                int qOrder = 0;
                foreach (var pq in pp.Questions) AddQuestion(part, null, pq, ++qOrder);
            }
        }

        exam.TotalQuestions = exam.Parts.Sum(p => p.Questions.Count);

        await _exams.InsertAsync(exam);
        await _uowManager.Current.SaveChangesAsync();

        result.Success = true;
        result.ExamId = exam.Id;
        result.ExamName = exam.Name;
        result.TotalQuestions = exam.TotalQuestions;
        result.Part5Count = exam.Parts.First(p => p.PartNumber == 5).Questions.Count;
        result.Part6Count = exam.Parts.First(p => p.PartNumber == 6).Questions.Count;
        result.Part7Count = exam.Parts.First(p => p.PartNumber == 7).Questions.Count;
        return result;
    }

    private static void AddQuestion(ExamPart part, QuestionGroup group, ParsedQuestion pq, int order)
    {
        var q = new Question
        {
            Part = part,
            Group = group,
            Number = pq.Number,
            OrderIndex = order,
            Content = pq.Content ?? "",
            Hint = pq.Hint ?? "",
            CorrectLabel = pq.Correct,
            ShuffleOptions = pq.ShuffleOptions
        };
        int i = 0;
        foreach (var po in pq.Options)
        {
            q.Options.Add(new QuestionOption
            {
                Question = q,
                Label = po.Label,
                Content = po.Content,
                IsCorrect = po.Label == pq.Correct,
                OrderIndex = ++i
            });
        }
        part.Questions.Add(q);
    }
}
