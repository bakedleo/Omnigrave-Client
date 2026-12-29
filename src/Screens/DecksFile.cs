namespace Omnigrave.Screens;

/// <summary>Omnigrave's own file of decks, the same as today's app writes.</summary>
public static class DecksFile
{
    public const string Ending = ".json";
    public static bool Is(string text) => text.TrimStart().StartsWith('{') && text.Contains("\"omnigrave\"", StringComparison.Ordinal);

    public static string Write(string game, IEnumerable<J> decks) => J.Text(new Body
    {
        ["omnigrave"] = "decks", ["v"] = 1, ["game"] = game, ["exportedAt"] = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
        ["decks"] = decks.Select(d => new Body { ["name"] = d["name"].Str, ["format"] = d["format"].Str, ["line"] = d["line"].Str, ["cover"] = d["cover"].None ? null : d["cover"].Str, ["zones"] = Zones.From(d["zones"]) }).ToList()
    });

    /// <summary>The decks in a file. Throws an <see cref="ApiError"/> with what is wrong with it.</summary>
    public static List<Deck> Read(string game, string text)
    {
        J file;
        try { file = J.Parse(text); } catch (System.Text.Json.JsonException) { file = default; }
        if (file["omnigrave"].Str != "decks" || !file["decks"].IsList) throw new ApiError("bad_file", "This is no OmniGrave deck file", 0);
        if (file["game"].Str != game) throw new ApiError("other_game", $"These are decks for {Session.Game(file["game"].Str)["name"].Or(file["game"].Str)}", 0);
        List<Deck> decks = [];
        foreach (var d in file["decks"])
        {
            if (!d["name"].IsText || !d["zones"].IsObject) continue;
            var deck = Deck.From(d);
            (deck.Id, deck.Game, deck.Name) = ("", game, DeckBook.Cut(deck.Name, 60));
            decks.Add(deck);
        }
        return decks;
    }

    /// <summary>Saves decks that were read, each under a name no other has, and says how many.</summary>
    public static async Task Keep(IEnumerable<Deck> decks, Action<Deck>? kept = null)
    {
        var n = 0;
        foreach (var d in decks) { d.Name = DeckBook.FreeName(d.Game, d.Name); await DeckBook.Create(d); n++; kept?.Invoke(d); }
        if (n > 0) App.Say(n == 1 ? "1 deck imported" : $"{n} decks imported");
    }

    /// <summary>One file for each deck, in a zip. Names that would clash get a number.</summary>
    public static byte[] Zip(IEnumerable<(string Name, string Text)> files, string ending)
    {
        using var to = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(to, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, text) in files)
            {
                var clean = CardFiles.Clean(name);
                var free = clean;
                for (var i = 2; !taken.Add(free); i++) free = $"{clean} ({i})";
                using var one = zip.CreateEntry(free + ending).Open();
                one.Write(System.Text.Encoding.UTF8.GetBytes(text));
            }
        }
        return to.ToArray();
    }
}
