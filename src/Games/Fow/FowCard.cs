namespace Omnigrave.Games.Fow;

/// <summary>One side of one printing, as data/cards.json lists it. Printings of a card share <see cref="Script"/>.</summary>
public sealed class FowCard
{
    public string Id = "", Name = "", Script = "", Type = "", Text = "", Image = "";
    /// <summary>Letters of W R U G B V.</summary>
    public string Attribute = "";
    public string Set = "", Cluster = "", Race = "", Rarity = "", Will = "";
    /// <summary>Numbers as printed. Null when the card has none.</summary>
    public string? Cost, Atk, Def, Divinity;
    /// <summary>For a back side, the id of its front. Empty for a front.</summary>
    public string Front = "";
    /// <summary>Place in the release order, and in the order of names.</summary>
    public int At, Rank;
    string[] _types = [];

    public static FowCard Read(J c, int at)
    {
        var f = c["facts"];
        string? Number(string name) => f.Has(name) ? f[name].Str : null;
        var type = c["type"].Str;
        return new()
        {
            Id = c["id"].Str, Name = c["name"].Str, Script = c["script"].Str, Type = type, Text = c["text"].Str, Image = c["image"].Str, At = at,
            Attribute = f["attribute"].Str, Set = f["set"].Str, Cluster = f["cluster"].Str, Race = f["race"].Str, Rarity = f["rarity"].Str, Will = f["will"].Str, Front = f["front"].Str,
            Cost = Number("cost"), Atk = Number("atk"), Def = Number("def"), Divinity = Number("divinity"), _types = type.Split(" / ")
        };
    }

    public bool Back => Front != "";
    public int CostOr(int none) => int.TryParse(Cost, out var n) ? n : none;

    // ---- kinds ----
    public bool Ruler => _types.Any(t => t is "Ruler" or "Basic Ruler" or "Paradoxical Ruler");
    public bool JRuler => _types.Any(t => t.EndsWith("J-Ruler") && !t.StartsWith("Addition"));
    public bool SubRuler => _types.Any(t => t.EndsWith("Sub-Ruler"));
    public bool Stone => Type.Contains("Magic Stone");
    public bool Rune => _types.Any(t => t is "Rune" or "Master Rune");
    public bool ChantOrAddition => _types.Any(t => t.Contains("Chant") || t.StartsWith("Addition"));
    public bool Stranger => _types.Contains("Resonator (Stranger)");
    public bool Extension => _types.Contains("Extension Rule");
    public bool Paradoxical => Type.Contains("Paradoxical");
    bool Basic => _types.Any(t => t.StartsWith("Basic "));
    /// <summary>A rune for the rune deck: not one that is played from the main deck.</summary>
    bool PlainRune => Rune && !ChantOrAddition;

    /// <summary>Whether the card may lie in this part of a deck.</summary>
    public bool Fits(string zone) => !Back && zone switch
    {
        "ruler" => Ruler && !Basic && !Race.Split(" / ").Contains("Arcana"),
        "main" => !(Stone || Ruler || JRuler || SubRuler || Extension || Stranger || PlainRune),
        "sideMain" => !(Stone || Ruler || JRuler || SubRuler || Stranger || PlainRune),
        "sideRuler" => JRuler || Ruler && !Basic,
        "stone" or "sideStone" => Stone,
        "rune" or "sideRune" => Rune,
        "stranger" or "sideStranger" => Stranger,
        "subruler" or "sideSub" => SubRuler,
        "extension" => Extension,
        "extra" or "ex" or "sideExtra" or "sideEx" => !(Ruler || JRuler || Stone) || zone == "ex",
        _ => true
    };

    /// <summary>The part of a deck the card normally goes in.</summary>
    public string Home => Ruler ? "ruler" : Stone ? "stone" : PlainRune ? "rune" : Stranger ? "stranger" : SubRuler ? "subruler" : Extension ? "extension" : "main";
    /// <summary>The side deck it goes in.</summary>
    public string Side => SubRuler ? "sideSub" : Ruler || JRuler ? "sideRuler" : Stone ? "sideStone" : PlainRune ? "sideRune" : Stranger ? "sideStranger" : "sideMain";
}
