using System.Text;
using System.Text.RegularExpressions;

namespace Omnigrave.Games.Fow;

/// <summary>Decks as plain text: a heading for each part, then lines such as "4 Card Name (SET-001)". A line that names no card is told, never dropped in silence.</summary>
public static partial class FowDeckText
{
    public sealed record Deck(string Name, Dictionary<string, List<string>> Zones, List<string> Missed)
    {
        public bool Any => Zones.Values.Any(z => z.Count > 0);
    }

    // Headings without spaces and signs, singular where a plural only adds an s.
    static readonly Dictionary<string, string> Headings = Make(
        ("ruler", "ruler jruler rulerjruler"), ("subruler", "subruler"), ("extension", "extension extensionrule extensionrulearea"),
        ("main", "main maindeck deck resonator chant spell addition regalia"), ("stone", "stone stonedeck magicstone magicstonedeck"),
        ("rune", "rune runedeck"), ("stranger", "stranger strangerdeck"), ("extra", "extra extradeck"), ("ex", "ex exdeck"), ("side", "side sidedeck sideboard"),
        ("sideRuler", "sideruler rulerside rulersidedeck jrulersidedeck"), ("sideSub", "sidesub sidesubruler subrulerside subrulersidedeck"), ("sideMain", "sidemain mainside mainsidedeck sidemaindeck"),
        ("sideStone", "sidestone sidemagicstone sidemagicstonedeck magicstoneside magicstonesidedeck stoneside stonesidedeck magicstonessidedeck"),
        ("sideRune", "siderune runeside runesidedeck"), ("sideStranger", "sidestranger strangerside strangersidedeck"), ("sideExtra", "sideextra extrasidedeck"), ("sideEx", "sideex exsidedeck"));
    static Dictionary<string, string> Make(params (string Zone, string Words)[] all) => all.SelectMany(x => x.Words.Split(' ').SelectMany(w => new[] { w, w + "s" }).Select(w => (w, x.Zone))).DistinctBy(x => x.w).ToDictionary(x => x.w, x => x.Zone);

    static string Plain(string name) => string.Join(' ', name.Replace('’', '\'').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    public static Deck Read(FowCatalog cards, string text)
    {
        var names = new Dictionary<string, string>();
        foreach (var c in cards.Newest) names[Plain(c.Name)] = c.Script;
        var ids = cards.Cards.GroupBy(c => c.Id.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.Last());
        FowCard? ByName(string name) => names.TryGetValue(Plain(name), out var script) ? cards.DefaultOf(script) : null;
        FowCard? ById(string id) => ids.GetValueOrDefault(id.Trim().ToLowerInvariant());
        FowCard? Card(string said)
        {
            if ((ByName(said) ?? ById(said)) is { } plain) return plain;
            // "Name (CMF-001)" or "Name [CMF-001 R]": the number decides, the name is there to read.
            var m = Tagged().Match(said);
            return m.Success ? ById(m.Groups[2].Value) ?? ById(m.Groups[2].Value.Trim().Split(' ')[0]) ?? ByName(m.Groups[1].Value) : null;
        }

        var deck = new Deck("", [], []);
        string? part = null;
        var at = 0;
        foreach (var raw in text.Split('\n'))
        {
            at++;
            var line = Bullet().Replace(raw.Trim(), "");
            if (line == "" || line.StartsWith('#') || line.StartsWith("//")) continue;
            if (line.StartsWith("name:", StringComparison.OrdinalIgnoreCase)) { deck = deck with { Name = line[5..].Trim() }; continue; }
            var word = Letters().Replace(Counted().Replace(line, ""), "").ToLowerInvariant();
            if (!char.IsAsciiDigit(line[0]) && Headings.TryGetValue(word, out var zone) && ByName(line) is null) { part = zone; continue; }
            var (count, name) = (1, line);
            if (Before().Match(line) is { Success: true } b) (count, name) = (int.Parse(b.Groups[1].Value), b.Groups[2].Value);
            else if (After().Match(line) is { Success: true } a) (count, name) = (int.Parse(a.Groups[2].Value), a.Groups[1].Value);
            if (count is < 1 or > 99 || Card(name.Trim()) is not { } card) { deck.Missed.Add($"Line {at}: {raw.Trim()}"); continue; }
            var to = part switch { "side" => card.Side, null => card.Home, _ => part };
            if (!deck.Zones.TryGetValue(to, out var list)) deck.Zones[to] = list = [];
            list.AddRange(Enumerable.Repeat(card.Id, count));
        }
        return deck;
    }

    public static string Write(FowCatalog cards, string name, IReadOnlyDictionary<string, List<string>> zones)
    {
        var text = new StringBuilder($"Name: {name}\n");
        foreach (var zone in Session.Game("fow")["zones"])
        {
            if (!zones.TryGetValue(zone["id"].Str, out var ids) || ids.Count == 0) continue;
            text.Append($"\n{zone["name"].Str}\n");
            foreach (var g in ids.GroupBy(id => id)) text.Append(cards.Get(g.Key) is { } c ? $"{g.Count()} {c.Name} ({c.Id})\n" : $"{g.Count()} {g.Key}\n");
        }
        return text.ToString();
    }

    [GeneratedRegex(@"^(.*?)\s*[(\[]([^()\[\]]+)[)\]]$")] private static partial Regex Tagged();
    [GeneratedRegex(@"^[-*•]\s+")] private static partial Regex Bullet();
    [GeneratedRegex(@"[(\[]\s*\d+[^)\]]*[)\]]|:\s*\d*\s*$")] private static partial Regex Counted();
    [GeneratedRegex("[^A-Za-z]")] private static partial Regex Letters();
    [GeneratedRegex(@"^(\d{1,3})\s*[xX×]?\s+(.+)$")] private static partial Regex Before();
    [GeneratedRegex(@"^(.+?)\s+[xX×]\s*(\d{1,3})$")] private static partial Regex After();
}
