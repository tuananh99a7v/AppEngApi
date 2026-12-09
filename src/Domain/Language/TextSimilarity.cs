using System.Text;

namespace AppEng.Domain.Language;

/// <summary>
/// So khớp câu trả lời với câu mẫu theo từ (F1 trên tập token, có tính lặp).
/// Chỉ đo độ trùng từ vựng — không hiểu nghĩa, nên câu đúng nhưng diễn đạt khác sẽ có điểm thấp hơn.
/// </summary>
public static class TextSimilarity
{
    private static readonly Dictionary<string, string> Contractions = new()
    {
        ["don't"] = "do not", ["doesn't"] = "does not", ["didn't"] = "did not",
        ["isn't"] = "is not", ["aren't"] = "are not", ["wasn't"] = "was not", ["weren't"] = "were not",
        ["can't"] = "can not", ["cannot"] = "can not", ["couldn't"] = "could not",
        ["won't"] = "will not", ["wouldn't"] = "would not", ["shouldn't"] = "should not",
        ["haven't"] = "have not", ["hasn't"] = "has not", ["hadn't"] = "had not",
        ["i'm"] = "i am", ["you're"] = "you are", ["we're"] = "we are", ["they're"] = "they are",
        ["he's"] = "he is", ["she's"] = "she is", ["it's"] = "it is", ["that's"] = "that is",
        ["i've"] = "i have", ["you've"] = "you have", ["we've"] = "we have", ["they've"] = "they have",
        ["i'll"] = "i will", ["you'll"] = "you will", ["we'll"] = "we will", ["they'll"] = "they will",
        ["i'd"] = "i would", ["you'd"] = "you would", ["let's"] = "let us",
    };

    public static IReadOnlyList<string> Tokenize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant().Replace('’', '\''))
            builder.Append(char.IsLetterOrDigit(c) || c == '\'' ? c : ' ');

        var tokens = new List<string>();
        foreach (var raw in builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = raw.Trim('\'');
            if (token.Length == 0) continue;
            if (Contractions.TryGetValue(token, out var expanded)) tokens.AddRange(expanded.Split(' '));
            else tokens.Add(token);
        }
        return tokens;
    }

    /// <summary>0..1; 1 là trùng khớp hoàn toàn (không tính dấu câu, hoa/thường, dạng viết tắt).</summary>
    public static double Score(string answer, string reference)
    {
        var a = Tokenize(answer);
        var r = Tokenize(reference);
        if (a.Count == 0 || r.Count == 0) return 0;

        var remaining = r.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        var common = 0;
        foreach (var t in a)
        {
            if (remaining.TryGetValue(t, out var n) && n > 0)
            {
                remaining[t] = n - 1;
                common++;
            }
        }

        if (common == 0) return 0;
        var precision = (double)common / a.Count;
        var recall = (double)common / r.Count;
        return 2 * precision * recall / (precision + recall);
    }
}
