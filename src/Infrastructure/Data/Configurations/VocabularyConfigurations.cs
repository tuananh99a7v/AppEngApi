using AppEng.Domain.Entities;
using AppEng.Domain.Enums;
using AppEng.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppEng.Infrastructure.Data.Configurations;

public class WordConfiguration : IEntityTypeConfiguration<Word>
{
    public void Configure(EntityTypeBuilder<Word> builder)
    {
        builder.HasKey(w => w.Id);

        builder.Property(w => w.UserId).IsRequired();
        builder.Property(w => w.Term).HasMaxLength(Word.TermMaxLength).IsRequired();
        builder.Property(w => w.TermNormalized).HasMaxLength(Word.TermMaxLength).IsRequired();
        builder.Property(w => w.Meaning).HasMaxLength(Word.MeaningMaxLength).IsRequired();
        builder.Property(w => w.Ipa).HasMaxLength(200);
        builder.Property(w => w.Note).HasMaxLength(4000);
        builder.Property(w => w.AudioUrl).HasMaxLength(500);
        builder.Property(w => w.SearchText).IsRequired();
        builder.Property(w => w.PartOfSpeech).HasConversion<short>();
        builder.Property(w => w.Source).HasConversion<short>();

        builder.OwnsMany(w => w.Examples, examples =>
        {
            examples.ToJson();
            examples.Property(e => e.Text).HasMaxLength(500);
            examples.Property(e => e.Translation).HasMaxLength(500);
        });

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(w => w.Tags)
            .WithMany(t => t.Words)
            .UsingEntity<WordTag>(
                r => r.HasOne(wt => wt.Tag).WithMany().HasForeignKey(wt => wt.TagId).OnDelete(DeleteBehavior.Cascade),
                l => l.HasOne(wt => wt.Word).WithMany().HasForeignKey(wt => wt.WordId).OnDelete(DeleteBehavior.Cascade),
                j =>
                {
                    j.ToTable("WordTags");
                    j.HasKey(wt => new { wt.WordId, wt.TagId });
                    j.HasIndex(wt => wt.TagId);
                });

        // Chặn trùng: cùng một từ + cùng loại từ trong kho của một user.
        builder.HasIndex(w => new { w.UserId, w.TermNormalized, w.PartOfSpeech }).IsUnique();
        builder.HasIndex(w => new { w.UserId, w.Created });

        // Tìm kiếm LIKE '%...%' nhanh bằng trigram (cột đã viết thường + bỏ dấu).
        builder.HasIndex(w => w.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.UserId).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(Tag.NameMaxLength).IsRequired();
        builder.Property(t => t.NameNormalized).HasMaxLength(Tag.NameMaxLength).IsRequired();
        builder.Property(t => t.Color).HasMaxLength(7);

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(t => new { t.UserId, t.NameNormalized }).IsUnique();
    }
}

public class ReviewCardConfiguration : IEntityTypeConfiguration<ReviewCard>
{
    public void Configure(EntityTypeBuilder<ReviewCard> builder)
    {
        builder.HasKey(c => c.Id);

        builder.Property(c => c.UserId).IsRequired();
        builder.Property(c => c.CardType).HasConversion<short>();
        builder.Property(c => c.State).HasConversion<short>();

        builder.HasOne(c => c.Word).WithMany(w => w.Cards).HasForeignKey(c => c.WordId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.WordId, c.CardType }).IsUnique();

        // Danh sách ôn hôm nay: thẻ đã học, sắp theo hạn.
        builder.HasIndex(c => new { c.UserId, c.Due })
            .HasFilter($"\"{nameof(ReviewCard.State)}\" <> {(int)CardState.New}")
            .HasDatabaseName("IX_ReviewCards_UserId_Due_Studied");

        // Từ mới chưa học, theo thứ tự thêm.
        builder.HasIndex(c => new { c.UserId, c.Created })
            .HasFilter($"\"{nameof(ReviewCard.State)}\" = {(int)CardState.New}")
            .HasDatabaseName("IX_ReviewCards_UserId_Created_New");
    }
}

public class ReviewLogConfiguration : IEntityTypeConfiguration<ReviewLog>
{
    public void Configure(EntityTypeBuilder<ReviewLog> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).UseIdentityAlwaysColumn();

        builder.Property(l => l.UserId).IsRequired();
        builder.Property(l => l.Rating).HasConversion<short>();
        builder.Property(l => l.Mode).HasConversion<short>();
        builder.Property(l => l.StateBefore).HasConversion<short>();
        builder.Property(l => l.StateAfter).HasConversion<short>();
        builder.Property(l => l.Answer).HasMaxLength(200);

        builder.HasOne(l => l.Card).WithMany().HasForeignKey(l => l.CardId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(l => l.ClientReviewId).IsUnique();
        builder.HasIndex(l => new { l.UserId, l.StudyDate });
        builder.HasIndex(l => new { l.CardId, l.ReviewedAt });
    }
}

public class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettings>
{
    public void Configure(EntityTypeBuilder<UserSettings> builder)
    {
        builder.HasKey(s => s.UserId);
        builder.Property(s => s.TimeZone).HasMaxLength(64).IsRequired();

        builder.HasOne<ApplicationUser>().WithOne().HasForeignKey<UserSettings>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
