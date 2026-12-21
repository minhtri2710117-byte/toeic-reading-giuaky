using System.Collections.Generic;

namespace TOEIC.Exams.Import;

public class ImportError
{
    /// <summary>Thứ tự đoạn/bảng trong file Word (bắt đầu từ 1). 0 = lỗi chung của file.</summary>
    public int Line { get; set; }
    public int? QuestionNumber { get; set; }
    public string Message { get; set; }
}

public class ParsedOption
{
    public string Label { get; set; }
    public string Content { get; set; }
}

public class ParsedQuestion
{
    public int Line { get; set; }
    public int Number { get; set; }
    public string Content { get; set; } = "";
    public List<ParsedOption> Options { get; } = new();
    public string Correct { get; set; }
    public string Hint { get; set; } = "";
    public bool ShuffleOptions { get; set; }
    public ParsedGroup Group { get; set; }
}

public class ParsedGroup
{
    public int Line { get; set; }
    public int From { get; set; }
    public int To { get; set; }
    public string Title { get; set; } = "";
    public string Html { get; set; } = "";
    public bool HasPassage { get; set; }
    public List<ParsedQuestion> Questions { get; } = new();
}

public class ParsedPart
{
    public int Line { get; set; }
    public int Number { get; set; }
    public string Directions { get; set; } = "";
    public bool ShuffleQuestions { get; set; }
    public List<ParsedGroup> Groups { get; } = new();
    public List<ParsedQuestion> Questions { get; } = new();
}

public class ParsedImage
{
    public string Token { get; set; }
    public byte[] Bytes { get; set; }
    public string Extension { get; set; }
}

public class ParsedExam
{
    public string Title { get; set; }
    public int DurationMinutes { get; set; } = 75;
    public List<ParsedPart> Parts { get; } = new();
    public List<ParsedImage> Images { get; } = new();
    public List<ImportError> Errors { get; } = new();
    public bool HasErrors => Errors.Count > 0;
}
