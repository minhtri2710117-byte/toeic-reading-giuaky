namespace TOEIC.Exams;

/// <summary>Lưu hình ảnh nhúng trong bài đọc (file Word) ra thư mục web, trả về URL tương đối.</summary>
public interface IExamImageStorage
{
    string Save(byte[] bytes, string extension);
}
