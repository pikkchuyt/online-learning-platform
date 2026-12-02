using LearnHub.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnHub.Infrastructure.Persistence.Configurations;

public sealed class LessonMaterialConfiguration : IEntityTypeConfiguration<LessonMaterial>
{
    public void Configure(EntityTypeBuilder<LessonMaterial> b)
    {
        b.ToTable("lesson_materials");
        b.HasKey(x => x.Id);
        b.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.StoredFileName).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.StoredFileName).IsUnique();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();

        b.HasOne(x => x.Lesson)
            .WithMany(l => l.Materials)
            .HasForeignKey(x => x.LessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
