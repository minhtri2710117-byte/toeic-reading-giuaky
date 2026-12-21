using Abp.Zero.EntityFrameworkCore;
using TOEIC.Authorization.Roles;
using TOEIC.Exams;
using TOEIC.Authorization.Users;
using TOEIC.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace TOEIC.EntityFrameworkCore;

public class TOEICDbContext : AbpZeroDbContext<Tenant, Role, User, TOEICDbContext>
{
    /* Define a DbSet for each entity of the application */
    public DbSet<Exam> Exams { get; set; }
    public DbSet<ExamPart> ExamParts { get; set; }
    public DbSet<QuestionGroup> QuestionGroups { get; set; }
    public DbSet<Question> Questions { get; set; }
    public DbSet<QuestionOption> QuestionOptions { get; set; }
    public DbSet<ExamAttempt> ExamAttempts { get; set; }
    public DbSet<AttemptAnswer> AttemptAnswers { get; set; }

    public TOEICDbContext(DbContextOptions<TOEICDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Tất cả khóa ngoại dùng Restrict để tránh "multiple cascade paths" của SQL Server
        // (đề thi chỉ bị xóa mềm - soft delete nên không cần xóa dây chuyền).
        modelBuilder.Entity<ExamPart>(b =>
        {
            b.HasOne(x => x.Exam).WithMany(x => x.Parts).HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.ExamId, x.PartNumber }).IsUnique();
        });

        modelBuilder.Entity<QuestionGroup>(b =>
        {
            b.HasOne(x => x.Part).WithMany(x => x.Groups).HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.PartId);
        });

        modelBuilder.Entity<Question>(b =>
        {
            b.HasOne(x => x.Part).WithMany(x => x.Questions).HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Group).WithMany(x => x.Questions).HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.PartId);
            b.HasIndex(x => x.GroupId);
        });

        modelBuilder.Entity<QuestionOption>(b =>
        {
            b.HasOne(x => x.Question).WithMany(x => x.Options).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.QuestionId);
        });

        modelBuilder.Entity<ExamAttempt>(b =>
        {
            b.HasOne(x => x.Exam).WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.ExamId, x.Status });
            b.HasIndex(x => new { x.UserId, x.ExamId });
        });

        modelBuilder.Entity<AttemptAnswer>(b =>
        {
            b.HasOne(x => x.Attempt).WithMany(x => x.Answers).HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
            b.HasIndex(x => x.QuestionId);
        });
    }
}
