using System.Globalization;
using System.Text;

namespace PlainStart.Core.Search;

/// <summary>Ranks apps for type-to-search: name prefix, then word prefix, then substring.</summary>
public static class AppSearch
{
    static readonly char[] WordBreaks = [' ', '-', '_', '.', '('];
    public static readonly StringComparer NameComparer = StringComparer.Create(CultureInfo.InvariantCulture, ignoreCase: true);

    public static IReadOnlyList<T> Rank<T>(IEnumerable<T> items, string query, Func<T, string> name, Func<T, double> score)
    {
        var q = Fold(query ?? "").Trim();
        if (q.Length == 0)
            return [];

        return items
            .Select(item => (item, folded: Fold(name(item))))
            .Select(x => (x.item, x.folded, tier: Tier(x.folded, q)))
            .Where(x => x.tier >= 0)
            .OrderBy(x => x.tier)
            .ThenByDescending(x => score(x.item))
            .ThenBy(x => x.folded, NameComparer)
            .Select(x => x.item)
            .ToList();
    }

    static int Tier(string folded, string q)
    {
        if (folded.StartsWith(q, StringComparison.Ordinal))
            return 0;
        if (folded.Split(WordBreaks, StringSplitOptions.RemoveEmptyEntries).Any(w => w.StartsWith(q, StringComparison.Ordinal)))
            return 1;
        return folded.Contains(q, StringComparison.Ordinal) ? 2 : -1;
    }

    /// <summary>Lower-case, diacritics removed: "Éclair" → "eclair".</summary>
    public static string Fold(string s)
    {
        var decomposed = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
