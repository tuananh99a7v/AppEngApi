using System.Globalization;
using System.Text;

namespace AppEng.Domain.Common;

/// <summary>Chuẩn hoá chuỗi để so trùng và tìm kiếm.</summary>
public static class TextNormalizer
{
    /// <summary>Viết thường, bỏ khoảng trắng thừa. Dùng để so trùng từ / tag.</summary>
    public static string Key(string value)
        => string.Join(' ', value.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Như <see cref="Key"/> và bỏ dấu tiếng Việt ("kiên cường" → "kien cuong"),
    /// để tìm kiếm không cần gõ dấu.
    /// </summary>
    public static string Search(string value)
    {
        var decomposed = Key(value).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(c switch { 'đ' => 'd', 'Đ' => 'd', _ => c });
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
