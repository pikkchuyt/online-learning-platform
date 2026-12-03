using LearnHub.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnHub.Infrastructure.Persistence.Configurations;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> b)
    {
        b.ToTable("courses");
        b.HasKey(x => x.Id);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000);
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();

        // Каталог: фільтр за категорією й статусом публікації + сортування «найновіші спочатку».
        // Складений B-tree індекс у тому ж порядку, що й WHERE/ORDER BY, дає Index Scan замість
        // Seq Scan + Sort по всій таблиці (див. docs/perf).
        b.HasIndex(x => new { x.Category, x.IsPublished, x.CreatedAt, x.Id })
            .IsDescending(false, false, true, false)
            .HasDatabaseName("IX_courses_catalog");

        // Викладач (1) — курси (N). Не даємо видалити викладача, у якого є курси.
        b.HasOne(x => x.Teacher)
            .WithMany(u => u.TaughtCourses)
            .HasForeignKey(x => x.TeacherId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
