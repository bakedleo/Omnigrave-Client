using Godot;

namespace Omnigrave.Screens;

/// <summary>The shape of a game's cards: how tall one is for its width, and how round its corners are for its width.</summary>
public readonly record struct CardShape(float Tall, float Round)
{
    static readonly Dictionary<string, CardShape> Known = [];
    static readonly Dictionary<CardShape, ShaderMaterial> Cuts = [];

    /// <summary>From the skin of the game's pack once <see cref="Load"/> has read it, before that a usual card.</summary>
    public static CardShape Of(string game) => Known.TryGetValue(game, out var s) ? s : new(game == "ygo" ? 700f / 480 : game == "fow" ? 670f / 480 : 1.4f, .04f);
    public static async Task Load(string game)
    {
        if (Known.ContainsKey(game)) return;
        try { var c = (await Content.Json(game, "client/skin.json"))["card"]; if (!c.None) Known[game] = new(c["height"].F / c["width"].F, c["radius"].F); } catch (ApiError) { }
    }

    /// <summary>Cuts the corners of a picture that fills its control.</summary>
    public ShaderMaterial Cut
    {
        get
        {
            if (Cuts.TryGetValue(this, out var had)) return had;
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/Screens/CardsShape.gdshader") };
            m.SetShaderParameter("tall", Tall);
            m.SetShaderParameter("radius", Round);
            return Cuts[this] = m;
        }
    }
}

/// <summary>A deck's picture: the one its game draws, else its cover card. Empty when there is neither. Give it a width; `Tall` of the game's shape is its height.</summary>
public partial class DeckArt : TextureRect
{
    string _key = "";
    public DeckArt() { }
    /// <param name="deck">As the server's list has it (<see cref="DeckBook.Of"/>). A deck of another player may lack its zones.</param>
    public DeckArt(string game, J deck, string size = "small")
    {
        ExpandMode = ExpandModeEnum.IgnoreSize; StretchMode = StretchModeEnum.Scale; TextureFilter = TextureFilterEnum.LinearWithMipmaps; MouseFilter = MouseFilterEnum.Ignore;
        Show(game, deck, size);
    }

    public async void Show(string game, J deck, string size = "small")
    {
        var key = $"{game} {size} {deck["id"].Str} {deck["cover"].Str} {deck["rev"].Str} {deck["name"].Str}{Games.For(game).Dress} {Session.Game(game)["download"]["artVersion"].Str}";
        if (key == _key) return;
        _key = key;
        Material = CardShape.Of(game).Cut;
        Texture = null;
        var g = Games.For(game);
        var cover = deck["cover"].Str;
        if (!g.DrawsDecks && cover != "" && Art.Had(CardPath(game, cover, size)) is { } had) { Texture = had; return; }
        Texture2D? t = null;
        if (g.DrawsDecks) t = await g.DeckPicture(deck);
        if (t is null && cover != "") t = await Art.Get(CardPath(game, cover, size));
        if (IsInstanceValid(this) && _key == key) Texture = t;
    }
    internal static string CardPath(string game, string key, string size) => $"/content/art/{game}/{size}/{Api.Part(key)}{Games.For(game).Dress}";
}
