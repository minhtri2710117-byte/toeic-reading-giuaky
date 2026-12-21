using Abp.Application.Services;
using Abp.Application.Services.Dto;
using TOEIC.Exams.Dto;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TOEIC.Exams;

/// <summary>Các chức năng của giảng viên: xem/sửa/xuất bản đề thi, thống kê.</summary>
public interface IExamAppService : IApplicationService
{
    Task<PagedResultDto<ExamListItemDto>> GetAllAsync(PagedAndSortedResultRequestDto input);
    Task<ExamDetailDto> GetAsync(EntityDto<int> input);
    Task UpdateInfoAsync(UpdateExamInfoInput input);
    Task UpdatePartAsync(UpdatePartInput input);
    Task UpdateGroupAsync(UpdateGroupInput input);
    Task UpdateQuestionAsync(UpdateQuestionInput input);
    Task PublishAsync(EntityDto<int> input);
    Task CloseAsync(EntityDto<int> input);
    Task DeleteAsync(EntityDto<int> input);
    Task<List<ExamOverviewItemDto>> GetOverviewAsync();
    Task<ExamStatisticsDto> GetStatisticsAsync(EntityDto<int> input);
}
