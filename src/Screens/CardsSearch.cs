using System.Globalization;
using System.Text;

namespace Omnigrave.Screens;

/// <summary>
/// Finds things by name and text the way a player types: the best match first, small typos and one wrong word in three forgiven. A match in
/// the name counts twice one in the text. Made once (off the main thread for a long list), then fast enough for every key press.
/// </summary>
public sealed class SearchIndex<T>
{
    static readonly HashSet<string> Small = ["a", "an", "the", "of", "in", "on", "to", "and", "or", "for", "with", "at", "by", "from", "is"];
    readonly T[] _items;
    readonly string[] _names;
    readonly string[] _words;
    readonly int[][] _inName, _inText;

    /// <param name="read">The name of a thing, and what else finds it: rules text, type, code.</param>
    public SearchIndex(IEnumerable<T> items, Func<T, (string Name, string Text)> read)
    {
        _items = [.. items];
        _names = new string[_items.Length];
        var known = new Dictionary<string, (List<int> Name, List<int> Text)>();
        List<string> words = [];
        (List<int> Name, List<int> Text) At(string w) => known.TryGetValue(w, out var had) ? had : known[w] = ([], []);
        // Things come in order, so a word that stands twice in one is the last entry already.
        static void Note(List<int> list, int at) { if (list.Count == 0 || list[^1] != at) list.Add(at); }
        for (var i = 0; i < _items.Length; i++)
        {
            var (name, text) = read(_items[i]);
            Split(name, words);
            _names[i] = string.Join(' ', words);
            foreach (var w in words) Note(At(w).Name, i);
            Split(text, words);
            foreach (var w in words) Note(At(w).Text, i);
        }
        _words = [.. known.Keys];
        _inName = [.. _words.Select(w => known[w].Name.ToArray())];
        _inText = [.. _words.Select(w => known[w].Text.ToArray())];
    }

    /// <summary>What matches, best first; equal ones keep the order they were given in. No words: everything.</summary>
    public List<T> Find(string query, Func<T, bool>? keep = null)
    {
        List<string> asked = [];
        Split(query.Length > 200 ? query[..200] : query, asked);
        for (var i = 0; i < asked.Count; i++) asked[i] = asked[i].Length > 40 ? asked[i][..40] : asked[i];
        if (asked.Count == 0) return keep is null ? [.. _items] : [.. _items.Where(keep)];
        var whole = string.Join(' ', asked);
        var score = new float[_items.Length];
        var misses = new byte[_items.Length];
        var best = new float[_items.Length];
        for (var n = 0; n < asked.Count; n++)
        {
            Array.Clear(best);
            for (var w = 0; w < _words.Length; w++)
            {
                var near = Near(asked[n], _words[w], n == asked.Count - 1);
                if (near == 0) continue;
                foreach (var at in _inName[w]) if (best[at] < near * 2) best[at] = near * 2;
                foreach (var at in _inText[w]) if (best[at] < near) best[at] = near;
            }
            var small = Small.Contains(asked[n]);
            for (var i = 0; i < best.Length; i++) { score[i] += small ? best[i] / 4 : best[i]; if (best[i] == 0 && !small) misses[i]++; }
        }
        var allowed = asked.Count(w => !Small.Contains(w)) / 3;
        List<(int At, float Score)> hits = [];
        for (var i = 0; i < _items.Length; i++)
        {
            if (misses[i] > allowed || score[i] == 0 || keep is not null && !keep(_items[i])) continue;
            var name = _names[i];
            var s = score[i] - misses[i] * 3 - name.Length / 200f;
            s += name == whole ? 40 : name.StartsWith(whole, StringComparison.Ordinal) ? 20 : name.Contains(whole, StringComparison.Ordinal) ? 10 : 0;
            hits.Add((i, s));
        }
        hits.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.At - b.At);
        return [.. hits.Select(h => _items[h.At])];
    }

    /// <summary>How sure it is that a typed word stands for this one. The last word may be half typed.</summary>
    static float Near(string asked, string word, bool typing)
    {
        if (word.Length >= asked.Length && word.StartsWith(asked, StringComparison.Ordinal))
        {
            if (word.Length == asked.Length) return 1;
            if (typing) return .8f;
            if (asked.Length >= 3) return .5f;
        }
        var most = asked.Length >= 8 ? 2 : asked.Length >= 4 ? 1 : 0;
        if (most == 0 || Math.Abs(word.Length - asked.Length) > most) return 0;
        var d = Typos(asked, word, most);
        return d > most ? 0 : d == 1 ? .6f : .4f;
    }

    /// <summary>Letters added, left out, changed or swapped. Stops counting past `most`.</summary>
    static int Typos(string a, string b, int most)
    {
        Span<int> before = stackalloc int[b.Length + 1], row = stackalloc int[b.Length + 1], now = stackalloc int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) row[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            now[0] = i;
            var least = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var d = Math.Min(Math.Min(row[j] + 1, now[j - 1] + 1), row[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d = Math.Min(d, before[j - 2] + 1);
                now[j] = d;
                least = Math.Min(least, d);
            }
            if (least > most) return least;
            var spare = before; before = row; row = now; now = spare;
        }
        return row[b.Length];
    }

    static void Split(string text, List<string> into)
    {
        into.Clear();
        text = CardText.Plain(text);
        var from = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && char.IsLetterOrDigit(text[i])) { if (from < 0) from = i; }
            else if (from >= 0) { into.Add(text[from..i]); from = -1; }
        }
    }
}

public static class CardText
{
    /// <summary>Lower case and without accents, so that typing needs neither.</summary>
    public static string Plain(string text)
    {
        if (Ascii.IsValid(text)) return text.ToLowerInvariant();
        var b = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c));
        return b.ToString();
    }
}
