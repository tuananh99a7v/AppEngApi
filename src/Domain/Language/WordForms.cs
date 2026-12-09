using System.Text.RegularExpressions;

namespace AppEng.Domain.Language;

/// <summary>
/// Nhận diện một từ (kể cả dạng biến đổi: số nhiều, chia động từ, so sánh) trong câu tiếng Anh.
/// Dùng để tạo bài điền từ và kiểm tra người học có dùng đúng từ khi đặt câu.
/// Là heuristic: phủ quy tắc thông dụng + một số động từ bất quy tắc phổ biến, không phải bộ phân tích hình thái đầy đủ.
/// </summary>
public static class WordForms
{
    private static readonly Dictionary<string, string[]> Irregular = new(StringComparer.OrdinalIgnoreCase)
    {
        ["be"] = ["am", "is", "are", "was", "were", "been", "being"],
        ["have"] = ["has", "had", "having"],
        ["do"] = ["does", "did", "done", "doing"],
        ["go"] = ["goes", "went", "gone", "going"],
        ["get"] = ["gets", "got", "gotten", "getting"],
        ["make"] = ["makes", "made", "making"],
        ["take"] = ["takes", "took", "taken", "taking"],
        ["give"] = ["gives", "gave", "given", "giving"],
        ["come"] = ["comes", "came", "coming"],
        ["see"] = ["sees", "saw", "seen", "seeing"],
        ["know"] = ["knows", "knew", "known", "knowing"],
        ["think"] = ["thinks", "thought", "thinking"],
        ["find"] = ["finds", "found", "finding"],
        ["tell"] = ["tells", "told", "telling"],
        ["say"] = ["says", "said", "saying"],
        ["bring"] = ["brings", "brought", "bringing"],
        ["buy"] = ["buys", "bought", "buying"],
        ["catch"] = ["catches", "caught", "catching"],
        ["teach"] = ["teaches", "taught", "teaching"],
        ["seek"] = ["seeks", "sought", "seeking"],
        ["fight"] = ["fights", "fought", "fighting"],
        ["keep"] = ["keeps", "kept", "keeping"],
        ["leave"] = ["leaves", "left", "leaving"],
        ["feel"] = ["feels", "felt", "feeling"],
        ["meet"] = ["meets", "met", "meeting"],
        ["run"] = ["runs", "ran", "running"],
        ["write"] = ["writes", "wrote", "written", "writing"],
        ["speak"] = ["speaks", "spoke", "spoken", "speaking"],
        ["break"] = ["breaks", "broke", "broken", "breaking"],
        ["choose"] = ["chooses", "chose", "chosen", "choosing"],
        ["drive"] = ["drives", "drove", "driven", "driving"],
        ["eat"] = ["eats", "ate", "eaten", "eating"],
        ["fall"] = ["falls", "fell", "fallen", "falling"],
        ["forget"] = ["forgets", "forgot", "forgotten", "forgetting"],
        ["grow"] = ["grows", "grew", "grown", "growing"],
        ["begin"] = ["begins", "began", "begun", "beginning"],
        ["drink"] = ["drinks", "drank", "drunk", "drinking"],
        ["swim"] = ["swims", "swam", "swum", "swimming"],
        ["sing"] = ["sings", "sang", "sung", "singing"],
        ["build"] = ["builds", "built", "building"],
        ["send"] = ["sends", "sent", "sending"],
        ["spend"] = ["spends", "spent", "spending"],
        ["lose"] = ["loses", "lost", "losing"],
        ["pay"] = ["pays", "paid", "paying"],
        ["lay"] = ["lays", "laid", "laying"],
        ["lie"] = ["lies", "lay", "lain", "lying", "lied"],
        ["hold"] = ["holds", "held", "holding"],
        ["stand"] = ["stands", "stood", "standing"],
        ["understand"] = ["understands", "understood", "understanding"],
        ["sleep"] = ["sleeps", "slept", "sleeping"],
        ["read"] = ["reads", "reading"],
        ["put"] = ["puts", "putting"],
        ["set"] = ["sets", "setting"],
        ["cut"] = ["cuts", "cutting"],
        ["let"] = ["lets", "letting"],
        ["hit"] = ["hits", "hitting"],
        ["sell"] = ["sells", "sold", "selling"],
        ["wear"] = ["wears", "wore", "worn", "wearing"],
        ["win"] = ["wins", "won", "winning"],
        ["rise"] = ["rises", "rose", "risen", "rising"],
        ["arise"] = ["arises", "arose", "arisen", "arising"],
        ["overcome"] = ["overcomes", "overcame", "overcoming"],
        ["good"] = ["better", "best"],
        ["bad"] = ["worse", "worst"],
        ["child"] = ["children"],
        ["person"] = ["people"],
        ["man"] = ["men"],
        ["woman"] = ["women"],
        ["foot"] = ["feet"],
        ["tooth"] = ["teeth"],
        ["mouse"] = ["mice"],
    };

    private const string Vowels = "aeiou";

    /// <summary>Các dạng có thể gặp của một từ đơn (đã viết thường), gồm chính nó.</summary>
    public static IReadOnlySet<string> FormsOf(string word)
    {
        var w = word.Trim().ToLowerInvariant();
        var forms = new HashSet<string> { w };
        if (w.Length == 0) return forms;

        if (Irregular.TryGetValue(w, out var irregular)) forms.UnionWith(irregular);

        // -s / -es
        if (w.EndsWith('y') && w.Length > 1 && !Vowels.Contains(w[^2])) forms.Add(w[..^1] + "ies");
        else if (w.EndsWith('s') || w.EndsWith('x') || w.EndsWith('z') || w.EndsWith("ch") || w.EndsWith("sh") || w.EndsWith('o')) forms.Add(w + "es");
        forms.Add(w + "s");

        // -ed / -ing / -er / -est
        if (w.EndsWith('e'))
        {
            forms.Add(w + "d");
            forms.Add(w + "r");
            forms.Add(w + "st");
            forms.Add(w.EndsWith("ee") ? w + "ing" : w[..^1] + "ing");
            if (w.EndsWith("ie")) forms.Add(w[..^2] + "ying");
        }
        else if (w.EndsWith('y') && w.Length > 1 && !Vowels.Contains(w[^2]))
        {
            var stem = w[..^1];
            forms.UnionWith([stem + "ied", stem + "ier", stem + "iest", stem + "ily", w + "ing"]);
        }
        else
        {
            forms.UnionWith([w + "ed", w + "ing", w + "er", w + "est", w + "ly"]);
            if (IsCvc(w))
            {
                var doubled = w + w[^1];
                forms.UnionWith([doubled + "ed", doubled + "ing", doubled + "er", doubled + "est"]);
            }
        }

        if (w.EndsWith("le") && w.Length > 2) forms.Add(w[..^1] + "y"); // simple → simply
        return forms;
    }

    /// <summary>
    /// Tìm lần xuất hiện đầu tiên của <paramref name="term"/> trong câu. Cụm nhiều từ: chỉ từ đầu được biến đổi
    /// ("give up" khớp "gave up", "giving up").
    /// </summary>
    public static (int Index, int Length)? Find(string term, string sentence)
    {
        var parts = term.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || string.IsNullOrWhiteSpace(sentence)) return null;

        var first = string.Join('|', FormsOf(parts[0]).OrderByDescending(f => f.Length).Select(Regex.Escape));
        var rest = string.Concat(parts.Skip(1).Select(p => @"\s+" + Regex.Escape(p)));
        var pattern = $@"(?<![\p{{L}}'])(?:{first}){rest}(?![\p{{L}}])";

        var match = Regex.Match(sentence, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
        return match.Success ? (match.Index, match.Length) : null;
    }

    public static bool Contains(string term, string sentence) => Find(term, sentence) is not null;

    // phụ âm-nguyên âm-phụ âm ở cuối, từ ngắn (stop → stopped). Bỏ qua w/x/y cuối.
    private static bool IsCvc(string w)
        => w.Length is >= 3 and <= 5
           && !Vowels.Contains(w[^1]) && "wxy".IndexOf(w[^1]) < 0
           && Vowels.Contains(w[^2])
           && !Vowels.Contains(w[^3]);
}
