using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TOEIC.Exams.Dto;

// ------------------------------------------------------------------ Giảng viên

public class ExamListItemDto : EntityDto<int>
{
    public string Name { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public ExamStatus Status { get; set; }
    public string StatusText { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? PublishedTime { get; set; }
    public string SourceFileName { get; set; }
    public int AttemptCount { get; set; }
}

public class ExamDetailDto : EntityDto<int>
{
    public string Name { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public ExamStatus Status { get; set; }
    public string StatusText { get; set; }
    public string SourceFileName { get; set; }
    public int AttemptCount { get; set; }
    public List<PartDto> Parts { get; set; } = new();
}

public class PartDto : EntityDto<int>
{
    public int PartNumber { get; set; }
    public string Directions { get; set; }
    public bool ShuffleQuestions { get; set; }
    public int QuestionCount { get; set; }
    public List<SectionDto> Sections { get; set; } = new();
}

/// <summary>Một "mục" trong Part: Part 5 = một câu độc lập, Part 6/7 = một bài đọc + các câu hỏi.</summary>
public class SectionDto
{
    public int? GroupId { get; set; }
    public string Title { get; set; }
    public int FromNumber { get; set; }
    public int ToNumber { get; set; }
    public string PassageHtml { get; set; }
    public List<QuestionDto> Questions { get; set; } = new();
}

public class QuestionDto : EntityDto<int>
{
    public int Number { get; set; }
    public string Content { get; set; }
    public string Hint { get; set; }
    public string CorrectLabel { get; set; }
    public bool ShuffleOptions { get; set; }
    public List<OptionDto> Options { get; set; } = new();
}

public class OptionDto : EntityDto<int>
{
    public string Label { get; set; }
    public string Content { get; set; }
}

public class UpdateExamInfoInput : EntityDto<int>
{
    [Required, StringLength(Exam.MaxNameLength)]
    public string Name { get; set; }

    [Range(1, 300)]
    public int DurationMinutes { get; set; }
}

public class UpdatePartInput : EntityDto<int>
{
    public string Directions { get; set; }
    public bool ShuffleQuestions { get; set; }
}

public class UpdateGroupInput : EntityDto<int>
{
    [StringLength(500)]
    public string Title { get; set; }

    [Required]
    public string PassageHtml { get; set; }
}

public class UpdateOptionInput : EntityDto<int>
{
    [Required]
    public string Content { get; set; }
}

public class UpdateQuestionInput : EntityDto<int>
{
    public string Content { get; set; }
    public string Hint { get; set; }

    [Required, RegularExpression("^[A-D]$")]
    public string CorrectLabel { get; set; }

    public bool ShuffleOptions { get; set; }

    [Required]
    public List<UpdateOptionInput> Options { get; set; }
}

public class ImportErrorDto
{
    public int Line { get; set; }
    public int? QuestionNumber { get; set; }
    public string Message { get; set; }
}

public class ImportExamResultDto
{
    public bool Success { get; set; }
    public int? ExamId { get; set; }
    public string ExamName { get; set; }
    public int TotalQuestions { get; set; }
    public int Part5Count { get; set; }
    public int Part6Count { get; set; }
    public int Part7Count { get; set; }
    public List<ImportErrorDto> Errors { get; set; } = new();
}

// ------------------------------------------------------------------ Thống kê

public class ExamOverviewItemDto : EntityDto<int>
{
    public string Name { get; set; }
    public ExamStatus Status { get; set; }
    public string StatusText { get; set; }
    public int TotalQuestions { get; set; }
    public int AttemptCount { get; set; }
    public double AverageCorrect { get; set; }
    public double AverageScore { get; set; }
}

public class WrongQuestionDto
{
    public int QuestionId { get; set; }
    public int Number { get; set; }
    public int PartNumber { get; set; }
    public string Content { get; set; }
    public int WrongCount { get; set; }
    public int SkippedCount { get; set; }
    public int TotalAttempts { get; set; }
    public double WrongRate { get; set; }
    public string CorrectLabel { get; set; }
}

public class ExamStatisticsDto : EntityDto<int>
{
    public string Name { get; set; }
    public int TotalQuestions { get; set; }
    public int AttemptCount { get; set; }
    public double AverageCorrect { get; set; }
    public double AverageScore { get; set; }
    public int MaxScore { get; set; }
    public int MinScore { get; set; }
    public List<WrongQuestionDto> TopWrongQuestions { get; set; } = new();
}
