using Abp.Domain.Entities.Auditing;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TOEIC.Exams;

/// <summary>Đề thi TOEIC Reading được import từ file Word.</summary>
public class Exam : FullAuditedEntity<int>
{
    public const int MaxNameLength = 256;

    [Required]
    [StringLength(MaxNameLength)]
    public string Name { get; set; }

    /// <summary>Thời gian làm bài (phút), mặc định 75.</summary>
    public int DurationMinutes { get; set; } = 75;

    public int TotalQuestions { get; set; }

    /// <summary>Số thứ tự câu đầu tiên (101).</summary>
    public int StartNumber { get; set; } = 101;

    public ExamStatus Status { get; set; } = ExamStatus.Draft;

    public DateTime? PublishedTime { get; set; }

    [StringLength(260)]
    public string SourceFileName { get; set; }

    public virtual ICollection<ExamPart> Parts { get; set; } = new List<ExamPart>();
}

/// <summary>Một Part (5, 6, 7) của đề thi.</summary>
public class ExamPart : Abp.Domain.Entities.Entity<int>
{
    public int ExamId { get; set; }
    public virtual Exam Exam { get; set; }

    public int PartNumber { get; set; }

    public string Directions { get; set; }

    /// <summary>Cho phép hoán vị câu hỏi (Part 5) / nhóm bài đọc (Part 6, 7).</summary>
    public bool ShuffleQuestions { get; set; }

    public virtual ICollection<QuestionGroup> Groups { get; set; } = new List<QuestionGroup>();
    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
}

/// <summary>Nhóm câu hỏi dùng chung một bài đọc (Part 6, Part 7). Part 5 không có nhóm.</summary>
public class QuestionGroup : Abp.Domain.Entities.Entity<int>
{
    public int PartId { get; set; }
    public virtual ExamPart Part { get; set; }

    public int OrderIndex { get; set; }
    public int FromNumber { get; set; }
    public int ToNumber { get; set; }

    /// <summary>Phần chữ sau "refer to", ví dụ "the following advertisement."</summary>
    [StringLength(500)]
    public string Title { get; set; }

    /// <summary>Nội dung bài đọc (HTML đơn giản: p, strong, table, ul, img, span.blank).</summary>
    public string PassageHtml { get; set; }

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
}

public class Question : Abp.Domain.Entities.Entity<int>
{
    public int PartId { get; set; }
    public virtual ExamPart Part { get; set; }

    public int? GroupId { get; set; }
    public virtual QuestionGroup Group { get; set; }

    /// <summary>Số thứ tự gốc trong đề (101..200).</summary>
    public int Number { get; set; }

    public int OrderIndex { get; set; }

    public string Content { get; set; }

    public string Hint { get; set; }

    [Required]
    [StringLength(1)]
    public string CorrectLabel { get; set; }

    public bool ShuffleOptions { get; set; }

    public virtual ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}

public class QuestionOption : Abp.Domain.Entities.Entity<int>
{
    public int QuestionId { get; set; }
    public virtual Question Question { get; set; }

    [Required]
    [StringLength(1)]
    public string Label { get; set; }

    [StringLength(2000)]
    public string Content { get; set; }

    public bool IsCorrect { get; set; }

    public int OrderIndex { get; set; }
}

/// <summary>Một lượt làm bài của sinh viên.</summary>
public class ExamAttempt : Abp.Domain.Entities.Entity<int>
{
    public int ExamId { get; set; }
    public virtual Exam Exam { get; set; }

    public long UserId { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime DeadlineTime { get; set; }
    public DateTime? SubmitTime { get; set; }

    public AttemptStatus Status { get; set; }

    public int Seed { get; set; }

    /// <summary>Thứ tự câu hỏi/đáp án đã hoán vị của lượt thi (JSON).</summary>
    public string LayoutJson { get; set; }

    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int SkippedCount { get; set; }

    /// <summary>Điểm quy đổi ước tính theo thang TOEIC Reading (5-495).</summary>
    public int Score { get; set; }

    public virtual ICollection<AttemptAnswer> Answers { get; set; } = new List<AttemptAnswer>();
}

public class AttemptAnswer : Abp.Domain.Entities.Entity<int>
{
    public int AttemptId { get; set; }
    public virtual ExamAttempt Attempt { get; set; }

    public int QuestionId { get; set; }
    public virtual Question Question { get; set; }

    /// <summary>Đáp án sinh viên chọn (null = bỏ qua).</summary>
    public int? SelectedOptionId { get; set; }

    public bool IsCorrect { get; set; }
}
