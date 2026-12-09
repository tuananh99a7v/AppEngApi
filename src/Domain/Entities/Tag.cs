namespace AppEng.Domain.Entities;

public class Tag : IUserOwned
{
    public const int NameMaxLength = 50;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string UserId { get; set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NameNormalized { get; private set; } = string.Empty;

    /// <summary>Màu hiển thị dạng "#RRGGBB".</summary>
    public string? Color { get; set; }

    public ICollection<Word> Words { get; } = new List<Word>();

    public void SetName(string name)
    {
        Name = name.Trim();
        NameNormalized = TextNormalizer.Key(name);
    }
}

/// <summary>Bảng nối Word ↔ Tag.</summary>
public class WordTag
{
    public Guid WordId { get; set; }

    public Word Word { get; set; } = null!;

    public Guid TagId { get; set; }

    public Tag Tag { get; set; } = null!;
}
