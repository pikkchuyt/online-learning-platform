using LearnHub.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnHub.Infrastructure.Persistence.Configurations;

public sealed class BackgroundJobConfiguration : IEntityTypeConfiguration<BackgroundJob>
{
    public void Configure(EntityTypeBuilder<BackgroundJob> b)
    {
        b.ToTable("background_jobs");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasMaxLength(50).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Error).HasMaxLength(2000);

        // Пошук незавершених задач під час старту та активної задачі для сутності.
        b.HasIndex(x => new { x.Type, x.TargetId, x.Status });
    }
}

public sealed class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    public void Configure(EntityTypeBuilder<Certificate> b)
    {
        b.ToTable("certificates");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(40).IsRequired();
        b.HasIndex(x => x.Number).IsUnique();
        b.Property(x => x.StoredFileName).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.EnrollmentId).IsUnique();

        b.HasOne(x => x.Enrollment)
            .WithOne()
            .HasForeignKey<Certificate>(x => x.EnrollmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
