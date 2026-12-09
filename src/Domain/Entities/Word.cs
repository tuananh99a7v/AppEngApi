namespace AppEng.Domain.Entities;

/// <summary>Một từ vựng do user tự thêm (dữ liệu riêng từng người).</summary>
public class Word : IUserOwned, ITimestamped
{
    public const int TermMaxLength = 200;
    public const int MeaningMaxLength = 2000;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string UserId { get; set; } = string.Empty;

    public string Term { get; private set; } = string.Empty;

    /// <summary>Từ đã chuẩn hoá, dùng để chặn trùng (cùng từ + cùng loại từ).</summary>
    public string TermNormalized { get; private set; } = string.Empty;

    public PartOfSpeech PartOfSpeech { get; set; }

    /// <summary>Nghĩa tiếng Việt.</summary>
    public string Meaning { get; private set; } = string.Empty;

    public string? Ipa { get; set; }

    public List<WordExample> Examples { get; set; } = [];

    public string? Note { get; set; }

    public string? AudioUrl { get; set; }

    public WordSource Source { get; set; }

    /// <summary>Từ + nghĩa, viết thường, bỏ dấu — phục vụ tìm kiếm (có index trigram).</summary>
    public string SearchText { get; private set; } = string.Empty;

    public DateTimeOffset Created { get; set; }

    public DateTimeOffset LastModified { get; set; }

    public ICollection<Tag> Tags { get; } = new List<Tag>();

    public ICollection<ReviewCard> Cards { get; } = new List<ReviewCard>();

    public void SetContent(string term, string meaning)
    {
        Term = term.Trim();
        TermNormalized = TextNormalizer.Key(term);
        Meaning = meaning.Trim();
        SearchText = $"{TextNormalizer.Search(term)} {TextNormalizer.Search(meaning)}";
    }
}

/// <summary>Câu ví dụ (lưu dạng JSON trong cột của Word).</summary>
public class WordExample
{
    public string Text { get; set; } = string.Empty;

    public string? Translation { get; set; }
}
