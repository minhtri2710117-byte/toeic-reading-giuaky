using Abp.AspNetCore.Mvc.Authorization;
using TOEIC.Authorization;
using TOEIC.Controllers;
using TOEIC.Exams;
using TOEIC.Exams.Dto;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.IO;
using System.Threading.Tasks;

namespace TOEIC.Web.Controllers;

/// <summary>Giảng viên: import đề thi từ Word, xem trước/chỉnh sửa, xuất bản, thống kê.</summary>
[AbpMvcAuthorize(PermissionNames.Pages_Exams)]
public class ExamsController : TOEICControllerBase
{
    private readonly ExamImportService _importService;

    public ExamsController(ExamImportService importService)
    {
        _importService = importService;
    }

    public IActionResult Index() => View();

    public IActionResult Details(int id)
    {
        ViewBag.ExamId = id;
        return View();
    }

    public IActionResult Statistics(int? id)
    {
        ViewBag.ExamId = id ?? 0;
        return View();
    }

    /// <summary>Upload file .docx. Có lỗi định dạng => không lưu gì, trả về danh sách lỗi.</summary>
    [HttpPost]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> Import(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return Json(new ImportExamResultDto
            {
                Success = false,
                Errors = { new ImportErrorDto { Line = 0, Message = "Chưa chọn file Word (.docx) để tải lên." } }
            });
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;
        var result = await _importService.ImportAsync(stream, file.FileName);
        return Json(result);
    }
}
