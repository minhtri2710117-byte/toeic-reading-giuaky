# Ứng dụng thi TOEIC Reading – Bài thi giữa kỳ

Mã sinh viên dùng cho bộ thẻ (Tags): **2380602324**

Hệ thống gồm hai phần:

| Thư mục | Nội dung | Công nghệ |
|---|---|---|
| `backend/` | Website cho **giảng viên**: import đề từ file Word, xem trước/chỉnh sửa, xuất bản ca thi, thống kê. Đồng thời cung cấp REST API cho ứng dụng sinh viên. | ASP.NET Boilerplate (template **TOEIC 10.2.0**, .NET 9, MVC + jQuery/AdminLTE), EF Core, **Microsoft SQL Server** |
| `frontend/` | Ứng dụng **di động** cho **sinh viên**: chọn đề, làm bài có đếm ngược 75 phút, nộp bài, xem kết quả. | Flutter (Android, chạy trên máy ảo) |
| `docs/` | File Word đề thi đã gắn thẻ, thiết kế CSDL, script SQL. | |

> Thư mục `backend` được tạo bằng cách **chèn source template TOEIC** do giảng viên cung cấp rồi **viết tiếp** (không viết lại từ đầu). Các phần viết thêm nằm ở: `TOEIC.Core/Exams`, `TOEIC.Application/Exams`, `TOEIC.Web.Mvc/{Controllers/ExamsController.cs, Views/Exams, Views/Home}`, `TOEIC.EntityFrameworkCore` (DbContext, migration `AddToeicExamTables`, seed sinh viên).

## 1. Chạy backend (giảng viên)

Yêu cầu: .NET 9 SDK, SQL Server (mặc định `localhost`, Windows Authentication), Node.js (để build thư viện giao diện).

```powershell
cd backend\aspnet-core\src\TOEIC.Web.Mvc
npm install --ignore-scripts      # tải thư viện giao diện (jQuery, AdminLTE...)
npx gulp buildDev                 # tạo wwwroot\view-resources\Views\_Bundles (chỉ lần đầu)

cd ..\TOEIC.Migrator
dotnet run -- -q                  # tạo CSDL TOEICDb trên SQL Server + dữ liệu mẫu

cd ..\TOEIC.Web.Mvc
dotnet run --urls http://localhost:5000
```

Chuỗi kết nối nằm ở `TOEIC.Web.Mvc/appsettings.json` và `TOEIC.Migrator/appsettings.json`:
`Server=localhost; Database=TOEICDb; Trusted_Connection=True; TrustServerCertificate=True;`

Tài khoản mẫu (mật khẩu `123qwe`): giảng viên `admin`; sinh viên `student01`, `student02`, `student03`.

## 2. Chạy ứng dụng sinh viên (máy ảo Android)

```powershell
cd frontend
flutter pub get
flutter emulators --launch Pixel_7
flutter run
```

Máy ảo truy cập backend qua `http://10.0.2.2:5000` (mặc định). Nếu chạy trên điện thoại thật, đổi địa chỉ ở màn hình đăng nhập (biểu tượng "Máy chủ").

## 3. Quy trình sử dụng

1. Giảng viên đăng nhập website → **Đề thi TOEIC** → tải lên `docs/TOEIC_Reading_Test1_2380602324.docx`.
2. Nếu file sai định dạng hệ thống **hủy toàn bộ, không lưu CSDL** và hiển thị danh sách lỗi (thiếu thẻ, thiếu đáp án, sai số thứ tự, trùng câu hỏi...).
3. Mở **Xem / sửa** để rà soát chính tả và chỉnh sửa nội dung.
4. Bấm **Xuất bản** (cho phép thi) → sinh viên mới nhìn thấy đề trên ứng dụng.
5. Sinh viên đăng nhập app, chọn đề, làm bài trong 75 phút, nộp bài và xem kết quả (đúng / sai / bỏ qua, gợi ý).
6. Giảng viên xem **Thống kê & phân tích**: số lượt làm bài, điểm trung bình, Top 10 câu sai nhiều nhất.

## 4. Bộ thẻ (Tags) trong file Word

Mỗi thẻ có dạng `[2380602324_TÊNTHẺ]` đặt ở đầu đoạn văn.

| Thẻ | Ý nghĩa |
|---|---|
| `EXAM` / `END_EXAM` | Tên đề thi / kết thúc đề (nội dung trước `EXAM` bị bỏ qua) |
| `DURATION` | Thời gian làm bài (phút) |
| `PART` | Mở đầu Part 5 / 6 / 7 + hướng dẫn |
| `SHUFFLE_Q` | **Cho phép hoán vị câu hỏi** (Part 5: từng câu; Part 6, 7: cả nhóm bài đọc) |
| `GROUP` | Nhóm câu hỏi dùng chung bài đọc, ví dụ `Questions 131-134 refer to the following advertisement.` |
| `PASSAGE` / `END_PASSAGE` | **Nội dung bài đọc** (chữ, bảng, hình ảnh) |
| `BLANK_n` | Chỗ trống số n trong bài đọc Part 6 |
| `QUESTION` | **Nội dung câu hỏi** (kèm số thứ tự: `101. ...`) |
| `ANSWER` | **Nội dung câu trả lời** `(A) ...` đến `(D) ...` |
| `CORRECT` | **Đáp án đúng** (A/B/C/D) |
| `HINT` | **Gợi ý câu trả lời** |
| `SHUFFLE_A` | **Cho phép hoán vị câu trả lời** của câu hỏi đó |

## 5. Các quy tắc kiểm tra khi import

- Có thẻ `EXAM` và `END_EXAM`, mọi thẻ dùng đúng mã sinh viên, không có thẻ lạ.
- Đủ Part 5 (30 câu), Part 6 (16 câu), Part 7 (54 câu); số thứ tự câu liên tục 101 → 200.
- Mỗi câu đủ 4 đáp án (A)–(D) không trùng nhau, có đúng một đáp án đúng.
- Nội dung câu hỏi (kèm bộ đáp án) không trùng lặp.
- Part 6: bài đọc có đủ chỗ trống `BLANK_n` cho từng câu; nhóm `GROUP` khớp khoảng số câu.
- Mọi thao tác ghi CSDL chỉ diễn ra **sau khi** toàn bộ file hợp lệ (một transaction duy nhất).

## 6. API cho ứng dụng sinh viên

Xác thực JWT: `POST /api/TokenAuth/Authenticate`. Các API (`/api/services/app/...`):

| API | Mô tả |
|---|---|
| `StudentExam/GetExams` | Danh sách đề đã xuất bản (tên đề, thời gian, số câu) |
| `StudentExam/StartAttempt` | Bắt đầu / tiếp tục làm bài, trả về đề đã hoán vị + thời gian còn lại |
| `StudentExam/SaveAnswers` | Lưu tạm đáp án |
| `StudentExam/Submit` | Nộp bài, chấm điểm tự động |
| `StudentExam/GetResult`, `GetMyAttempts` | Kết quả và lịch sử |

Xem thêm thiết kế CSDL ở `docs/Database-Design.md`.
