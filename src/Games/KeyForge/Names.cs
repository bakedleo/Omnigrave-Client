namespace Omnigrave.Games.KeyForge;

/// <summary>The words of the game: houses, sets, types and rarities, in the order the app lists them.</summary>
static class Names
{
    public readonly record struct Named(string Id, string Name);

    public static readonly Named[] Houses = [.. new[] { "Brobnar", "Dis", "Ekwidon", "Geistoid", "Logos", "Mars", "Ouboros", "Sanctum", "Saurian", "Shadows", "Skyborn", "Star Alliance", "Unfathomable", "Untamed",
        // Only in special sets.
        "Elders", "Ironyx Rebels", "Keyraken", "Redemption" }.Select(n => new Named(n.ToLowerInvariant().Replace(' ', '-'), n))];

    /// <summary>Newest first.</summary>
    public static readonly Named[] Sets = [.. new[] { "Vault Masters 2026", "Draconian Measures", "Crucible Clash", "Prophetic Visions", "Vault Masters 2025", "Discovery", "More Mutation", "Tokens of Change", "Æmber Skies",
        "Martian Civil War", "Vault Masters 2024", "Menagerie 2024", "Grim Reminders", "Vault Masters 2023", "Winds of Exchange", "Dark Tidings", "Mass Mutation", "Anomaly Expansion", "Worlds Collide", "Age of Ascension", "Call of the Archons" }
        .Select(n => new Named(n.Replace("Æ", "AE").ToUpperInvariant().Replace(' ', '_'), n))];

    public static readonly string[] Types = ["Creature", "Action", "Artifact", "Upgrade", "Token Creature", "Prophecy", "Archon Power"];
    public static readonly string[] Rarities = ["Common", "Uncommon", "Rare", "Special", "Variant", "Evil Twin", "Token", "Fixed"];
    public static readonly string[] Keys = ["red", "blue", "yellow"];

    static readonly Dictionary<string, int> SetAt = Sets.Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
    static readonly Dictionary<string, Named> ByLetters = Houses.ToDictionary(h => Letters(h.Id));

    static string Letters(string text) => string.Concat(text.ToLowerInvariant().Where(c => c is >= 'a' and <= 'z'));

    /// <summary>0 for the newest set; one that is not listed yet comes before it.</summary>
    public static int SetOrder(string id) => SetAt.TryGetValue(id, out var i) ? i : -1;
    public static string Set(string id) => SetAt.TryGetValue(id, out var i) ? Sets[i].Name
        : string.Join(' ', id.ToLowerInvariant().Split('_', StringSplitOptions.RemoveEmptyEntries).Select(Capital));
    /// <summary>The house's id in any spelling: Star Alliance, StarAlliance, staralliance. Empty when it is none.</summary>
    public static string HouseId(string text) => ByLetters.TryGetValue(Letters(text), out var h) ? h.Id : "";
    public static string House(string id) => ByLetters.TryGetValue(Letters(id), out var h) ? h.Name : id;
    static readonly Dictionary<string, string> Inks = new()
    {
        ["brobnar"] = "ff6a2a", ["dis"] = "d5489a", ["ekwidon"] = "f0483a", ["geistoid"] = "9b6bff", ["logos"] = "5aa9ff", ["mars"] = "54dc7a", ["ouboros"] = "ff7d3c", ["sanctum"] = "4db8ff", ["saurian"] = "ffc93c",
        ["shadows"] = "e8c34a", ["skyborn"] = "a9d8ff", ["star-alliance"] = "4f8bff", ["unfathomable"] = "e06bd8", ["untamed"] = "5fd45a", ["redemption"] = "ffd98a", ["keyraken"] = "2fd3c0", ["elders"] = "e0a860", ["ironyx-rebels"] = "8fa3b8",
    };
    /// <summary>The light of a house: what its cards look like when something happens to them.</summary>
    public static Godot.Color? Ink(string house) => Inks.TryGetValue(HouseId(house), out var c) ? new(c) : null;
    /// <summary>The line under a deck's name, its houses spelled properly.</summary>
    public static string DeckLine(string line) => string.Join(" · ", line.Split(" · ").Select(p => HouseId(p) is { Length: > 0 } id ? House(id) : p));
    public static string Capital(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
