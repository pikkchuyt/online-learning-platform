using LearnHub.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnHub.Infrastructure.Persistence.Configurations;

public sealed class ExternalLoginConfiguration : IEntityTypeConfiguration<ExternalLogin>
{
    public void Configure(EntityTypeBuilder<ExternalLogin> b)
    {
        b.ToTable("external_logins");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Provider).HasMaxLength(50).IsRequired();
        b.Property(x => x.ProviderKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.DisplayName).HasMaxLength(200);

        // Один акаунт провайдера — один користувач LearnHub; один провайдер — не більше одного зв'язку на користувача.
        b.HasIndex(x => new { x.Provider, x.ProviderKey }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.Provider }).IsUnique();

        b.HasOne(x => x.User).WithMany(u => u.ExternalLogins).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
