using Abp.Dependency;
using TOEIC.Exams.Dto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TOEIC.Exams;

/// <summary>Một câu hỏi trong bố cục (đã hoán vị) của một lượt thi.</summary>
public class LayoutEntry
{
    public int Q { get; set; }          // QuestionId
    public int N { get; set; }          // số thứ tự hiển thị
    public List<int> O { get; set; } = new(); // thứ tự OptionId hiển thị
}

/// <summary>Tạo bố cục đề thi cho từng lượt làm bài (hoán vị câu hỏi / đáp án) và dựng đề để gửi cho ứng dụng.</summary>
public class ExamPaperBuilder : ITransientDependency
{
    private static readonly Regex BlankRegex = new("<span class=\"blank\" data-q=\"(\\d+)\"></span>", RegexOptions.Compiled);

    /// <summary>Hoán vị theo seed. Part 5: hoán vị từng câu; Part 6/7: hoán vị nguyên nhóm bài đọc (giữ thứ tự câu trong nhóm).</summary>
    public List<LayoutEntry> BuildLayout(Exam exam, int seed)
    {
        var layout = new List<LayoutEntry>();
        int number = exam.StartNumber;

        foreach (var part in exam.Parts.OrderBy(p => p.PartNumber))
        {
            var rnd = new Random(unchecked(seed * 31 + part.PartNumber));
            var units = new List<List<Question>>();
            if (part.PartNumber == 5)
            {
                foreach (var q in part.Questions.OrderBy(q => q.OrderIndex)) units.Add(new List<Question> { q });
            }
            else
            {
                foreach (var g in part.Groups.OrderBy(g => g.OrderIndex))
                    units.Add(part.Questions.Where(q => q.GroupId == g.Id).OrderBy(q => q.OrderIndex).ToList());
            }

            if (part.ShuffleQuestions) Shuffle(units, rnd);

            foreach (var unit in units)
            {
                foreach (var q in unit)
                {
                    var opts = q.Options.OrderBy(o => o.OrderIndex).Select(o => o.Id).ToList();
                    if (q.ShuffleOptions) Shuffle(opts, rnd);
                    layout.Add(new LayoutEntry { Q = q.Id, N = number++, O = opts });
                }
            }
        }
        return layout;
    }

    public string Serialize(List<LayoutEntry> layout) => JsonSerializer.Serialize(layout);
    public List<LayoutEntry> Deserialize(string json) => JsonSerializer.Deserialize<List<LayoutEntry>>(json) ?? new();

    /// <summary>Dựng đề theo bố cục. Nếu withAnswers = true thì kèm đáp án đúng + gợi ý (dùng cho màn hình kết quả).</summary>
    public AttemptPaperDto BuildPaper(Exam exam, ExamAttempt attempt, Dictionary<int, AttemptAnswer> answers, bool withAnswers)
    {
        var layout = Deserialize(attempt.LayoutJson);
        var questions = exam.Parts.SelectMany(p => p.Questions).ToDictionary(q => q.Id);
        var groups = exam.Parts.SelectMany(p => p.Groups).ToDictionary(g => g.Id);
        var numberOf = layout.ToDictionary(l => l.Q, l => l.N);
        // số thứ tự gốc -> số hiển thị (để đổi chỗ trống Part 6)
        var originalToDisplay = layout.ToDictionary(l => questions[l.Q].Number, l => l.N);

        var dto = new AttemptPaperDto
        {
            AttemptId = attempt.Id,
            ExamId = exam.Id,
            ExamName = exam.Name,
            TotalQuestions = layout.Count,
            DurationSeconds = (int)(attempt.DeadlineTime - attempt.StartTime).TotalSeconds,
            StartTime = attempt.StartTime,
            DeadlineTime = attempt.DeadlineTime,
            ServerTime = DateTime.UtcNow,
            Status = attempt.Status
        };
        dto.RemainingSeconds = attempt.Status == AttemptStatus.InProgress
            ? Math.Max(0, (int)(attempt.DeadlineTime - dto.ServerTime).TotalSeconds)
            : 0;

        foreach (var part in exam.Parts.OrderBy(p => p.PartNumber))
        {
            var partDto = new PaperPartDto { PartNumber = part.PartNumber, Directions = part.Directions };
            var entries = layout.Where(l => questions[l.Q].PartId == part.Id).ToList();
            PaperSectionDto section = null;
            int? currentGroup = -1;
            foreach (var e in entries)
            {
                var q = questions[e.Q];
                if (section == null || q.GroupId != currentGroup || q.GroupId == null)
                {
                    currentGroup = q.GroupId;
                    section = new PaperSectionDto { GroupId = q.GroupId };
                    if (q.GroupId != null)
                    {
                        var g = groups[q.GroupId.Value];
                        var groupEntries = entries.Where(x => questions[x.Q].GroupId == g.Id).Select(x => x.N).ToList();
                        section.GroupTitle = $"Questions {groupEntries.Min()}-{groupEntries.Max()} refer to {g.Title}";
                        section.PassageHtml = RenderPassage(g.PassageHtml, originalToDisplay);
                    }
                    partDto.Sections.Add(section);
                }

                var optionById = q.Options.ToDictionary(o => o.Id);
                var pq = new PaperQuestionDto
                {
                    QuestionId = q.Id,
                    Number = e.N,
                    Content = q.Content
                };
                int idx = 0;
                foreach (var oid in e.O)
                {
                    var o = optionById[oid];
                    pq.Options.Add(new PaperOptionDto { Id = o.Id, Label = ((char)('A' + idx++)).ToString(), Content = o.Content });
                }
                if (answers != null && answers.TryGetValue(q.Id, out var ans)) pq.SelectedOptionId = ans.SelectedOptionId;

                if (withAnswers)
                {
                    var correct = pq.Options.First(o => optionById[o.Id].IsCorrect);
                    pq.CorrectOptionId = correct.Id;
                    pq.CorrectLabel = correct.Label;
                    pq.Hint = q.Hint;
                    pq.SelectedLabel = pq.Options.FirstOrDefault(o => o.Id == pq.SelectedOptionId)?.Label;
                    pq.IsCorrect = pq.SelectedOptionId.HasValue && pq.SelectedOptionId == correct.Id;
                }
                section.Questions.Add(pq);
            }
            dto.Parts.Add(partDto);
        }
        return dto;
    }

    /// <summary>Thay chỗ trống Part 6 bằng số thứ tự hiển thị: ( 133 ) ______</summary>
    public static string RenderPassage(string html, Dictionary<int, int> originalToDisplay)
    {
        if (string.IsNullOrEmpty(html)) return html;
        return BlankRegex.Replace(html, m =>
        {
            int orig = int.Parse(m.Groups[1].Value);
            int shown = originalToDisplay != null && originalToDisplay.TryGetValue(orig, out var d) ? d : orig;
            return $"<span class=\"blank\">({shown}) ______</span>";
        });
    }

    private static void Shuffle<T>(IList<T> list, Random rnd)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>Quy đổi số câu đúng (0-100) sang điểm TOEIC Reading ước tính (5-495), làm tròn bội số của 5.</summary>
    public static int ToToeicScore(int correct, int total)
    {
        if (total <= 0) return 0;
        double ratio = (double)correct / total;
        int score = (int)(Math.Round(ratio * 495.0 / 5.0) * 5);
        return correct == 0 ? 5 : Math.Clamp(score, 5, 495);
    }
}
