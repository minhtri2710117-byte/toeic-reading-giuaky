using Abp.Application.Services;
using Abp.Application.Services.Dto;
using TOEIC.Exams.Dto;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TOEIC.Exams;

/// <summary>API cho ứng dụng di động của sinh viên.</summary>
public interface IStudentExamAppService : IApplicationService
{
    Task<List<StudentExamItemDto>> GetExamsAsync();
    Task<AttemptPaperDto> StartAttemptAsync(StartAttemptInput input);
    Task<AttemptPaperDto> GetAttemptAsync(EntityDto<int> input);
    Task SaveAnswersAsync(SaveAnswersInput input);
    Task<AttemptResultDto> SubmitAsync(SubmitAttemptInput input);
    Task<AttemptResultDto> GetResultAsync(EntityDto<int> input);
    Task<List<AttemptHistoryItemDto>> GetMyAttemptsAsync();
}
