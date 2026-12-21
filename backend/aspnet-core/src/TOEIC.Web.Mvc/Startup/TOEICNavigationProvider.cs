using Abp.Application.Navigation;
using Abp.Authorization;
using Abp.Localization;
using TOEIC.Authorization;

namespace TOEIC.Web.Startup;

/// <summary>Menu của website dành cho giảng viên.</summary>
public class TOEICNavigationProvider : NavigationProvider
{
    public override void SetNavigation(INavigationProviderContext context)
    {
        context.Manager.MainMenu
            .AddItem(
                new MenuItemDefinition(
                    PageNames.Home,
                    new FixedLocalizableString("Tổng quan"),
                    url: "",
                    icon: "fas fa-chart-pie",
                    requiresAuthentication: true
                )
            ).AddItem(
                new MenuItemDefinition(
                    PageNames.Exams,
                    new FixedLocalizableString("Đề thi TOEIC"),
                    url: "Exams",
                    icon: "fas fa-file-alt",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Exams)
                )
            ).AddItem(
                new MenuItemDefinition(
                    PageNames.Statistics,
                    new FixedLocalizableString("Thống kê & phân tích"),
                    url: "Exams/Statistics",
                    icon: "fas fa-chart-bar",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Exams)
                )
            ).AddItem(
                new MenuItemDefinition(
                    PageNames.Users,
                    new FixedLocalizableString("Người dùng"),
                    url: "Users",
                    icon: "fas fa-users",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Users)
                )
            ).AddItem(
                new MenuItemDefinition(
                    PageNames.Roles,
                    new FixedLocalizableString("Vai trò"),
                    url: "Roles",
                    icon: "fas fa-theater-masks",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Roles)
                )
            );
    }
}
