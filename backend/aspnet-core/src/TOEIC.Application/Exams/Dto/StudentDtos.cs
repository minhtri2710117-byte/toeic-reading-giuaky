using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TOEIC.Exams.Dto;

public class StudentExamItemDto : EntityDto<int>
{
    public string Name { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public DateTime? PublishedTime { get; set; }
    public int MyAttemptCount { get; set; }
    public int? MyBestScore { get; set; }
    public int? InProgressAttemptId { get; set; }
}

public class StartAttemptInput
{
    public int ExamId { get; set; }
}

public class AnswerInput
{
    public int QuestionId { get; set; }
    public int? OptionId { get; set; }
}

public class SaveAnswersInput
{
    public int AttemptId { get; set; }
    public List<AnswerInput> Answers { get; set; } = new();
}

public class SubmitAttemptInput
{
    public int AttemptId { get; set; }

    /// <summary>true nếu ứng dụng tự động thu bài khi hết giờ.</summary>
    public bool AutoSubmit { get; set; }

    public List<AnswerInput> Answers { get; set; } = new();
}

public class PaperOptionDto
{
    public int Id { get; set; }
    public string Label { get; set; }
    public string Content { get; set; }
}

public class PaperQuestionDto
{
    public int QuestionId { get; set; }
    public int Number { get; set; }
    public string Content { get; set; }
    public List<PaperOptionDto> Options { get; set; } = new();
    public int? SelectedOptionId { get; set; }

    // Chỉ có khi xem kết quả
    public int? CorrectOptionId { get; set; }
    public string CorrectLabel { get; set; }
    public string SelectedLabel { get; set; }
    public bool? IsCorrect { get; set; }
    public string Hint { get; set; }
}

public class PaperSectionDto
{
    public int? GroupId { get; set; }
    public string GroupTitle { get; set; }
    public string PassageHtml { get; set; }
    public List<PaperQuestionDto> Questions { get; set; } = new();
}

public class PaperPartDto
{
    public int PartNumber { get; set; }
    public string Directions { get; set; }
    public List<PaperSectionDto> Sections { get; set; } = new();
}

public class AttemptPaperDto
{
    public int AttemptId { get; set; }
    public int ExamId { get; set; }
    public string ExamName { get; set; }
    public int TotalQuestions { get; set; }
    public int DurationSeconds { get; set; }
    public int RemainingSeconds { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime DeadlineTime { get; set; }
    public DateTime ServerTime { get; set; }
    public AttemptStatus Status { get; set; }
    public List<PaperPartDto> Parts { get; set; } = new();
}

public class AttemptResultDto
{
    public int AttemptId { get; set; }
    public int ExamId { get; set; }
    public string ExamName { get; set; }
    public AttemptStatus Status { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? SubmitTime { get; set; }
    public int UsedSeconds { get; set; }
    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int SkippedCount { get; set; }
    public int Score { get; set; }
    public AttemptPaperDto Paper { get; set; }
}

public class AttemptHistoryItemDto
{
    public int AttemptId { get; set; }
    public int ExamId { get; set; }
    public string ExamName { get; set; }
    public AttemptStatus Status { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? SubmitTime { get; set; }
    public int CorrectCount { get; set; }
    public int TotalQuestions { get; set; }
    public int Score { get; set; }
}
