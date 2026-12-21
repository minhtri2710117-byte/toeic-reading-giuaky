namespace TOEIC.Exams;

/// <summary>Trạng thái đề thi: Nháp -> Đã xuất bản (sinh viên mới được thi) -> Đã đóng.</summary>
public enum ExamStatus
{
    Draft = 0,
    Published = 1,
    Closed = 2
}

/// <summary>Trạng thái một lượt làm bài.</summary>
public enum AttemptStatus
{
    InProgress = 0,
    Submitted = 1,
    AutoSubmitted = 2
}
