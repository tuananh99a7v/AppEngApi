using AppEng.Infrastructure.Language;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppEng.Infrastructure.Data.Configurations;

public class LookupCacheConfiguration : IEntityTypeConfiguration<LookupCacheEntry>
{
    public void Configure(EntityTypeBuilder<LookupCacheEntry> builder)
    {
        builder.ToTable("LookupCache");
        builder.HasKey(e => e.Key);
        builder.Property(e => e.Key).HasMaxLength(200);
        builder.Property(e => e.Value).HasColumnType("jsonb");
        builder.HasIndex(e => e.ExpiresAt);
    }
}
