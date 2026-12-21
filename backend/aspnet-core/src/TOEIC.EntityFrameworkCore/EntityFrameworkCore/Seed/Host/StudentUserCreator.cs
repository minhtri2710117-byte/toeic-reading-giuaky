using Abp.Authorization.Users;
using TOEIC.Authorization.Roles;
using TOEIC.Authorization.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Linq;

namespace TOEIC.EntityFrameworkCore.Seed.Host;

/// <summary>Tạo vai trò "Student" (mặc định cho tài khoản đăng ký từ app) và vài tài khoản sinh viên mẫu.</summary>
public class StudentUserCreator
{
    public const string StudentRoleName = "Student";

    private readonly TOEICDbContext _context;
    private readonly int? _tenantId;

    public StudentUserCreator(TOEICDbContext context, int? tenantId)
    {
        _context = context;
        _tenantId = tenantId;
    }

    public void Create()
    {
        var role = _context.Roles.IgnoreQueryFilters().FirstOrDefault(r => r.TenantId == _tenantId && r.Name == StudentRoleName);
        if (role == null)
        {
            role = _context.Roles.Add(new Role(_tenantId, StudentRoleName, "Sinh viên") { IsStatic = false, IsDefault = true }).Entity;
            _context.SaveChanges();
        }

        var students = new[]
        {
            ("student01", "Nguyễn Văn", "An", "student01@toeic.local"),
            ("student02", "Trần Thị", "Bình", "student02@toeic.local"),
            ("student03", "Lê Minh", "Châu", "student03@toeic.local"),
        };

        var hasher = new PasswordHasher<User>(new OptionsWrapper<PasswordHasherOptions>(new PasswordHasherOptions()));
        foreach (var (userName, name, surname, email) in students)
        {
            if (_context.Users.IgnoreQueryFilters().Any(u => u.TenantId == _tenantId && u.UserName == userName)) continue;

            var user = new User
            {
                TenantId = _tenantId,
                UserName = userName,
                Name = name,
                Surname = surname,
                EmailAddress = email,
                IsEmailConfirmed = true,
                IsActive = true
            };
            user.Password = hasher.HashPassword(user, "123qwe");
            user.SetNormalizedNames();
            var saved = _context.Users.Add(user).Entity;
            _context.SaveChanges();

            _context.UserRoles.Add(new UserRole(_tenantId, saved.Id, role.Id));
            _context.SaveChanges();
        }
    }
}
