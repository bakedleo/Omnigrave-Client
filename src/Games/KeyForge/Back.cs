using System.Globalization;
using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>A deck's own back: its name on the banner and its three houses, drawn on the blank back of the pack. It is the deck's picture in lists and the back of its cards in a duel.</summary>
static class Backs
{
    const int Kept = 60;
    static readonly J Places = J.File("res://data/keyforge/back.json");
    static readonly Dictionary<string, Texture2D> Drawn = [];
    static readonly LinkedList<string> Order = [];
    static readonly Dictionary<string, Task<Texture2D?>> Coming = [];
    static readonly SemaphoreSlim One = new(1);
    static Texture2D? _blank;
    static FontFile? _font;

    /// <summary>The back without a name, for cards of nobody's deck. Null until <see cref="Load"/> is through.</summary>
    public static Texture2D? Blank => _blank;

    public static async Task Load()
    {
        await Symbols.Load();
        if (_blank is not null) return;
        if (Art.Decode(await Content.Bytes(Catalog.Game, "data/deck-back.webp")) is { } image) _blank ??= ImageTexture.CreateFromImage(image);
        try { _font ??= new FontFile { Data = await Content.Bytes(Catalog.Game, "data/fonts/selawik-bold.woff2"), MultichannelSignedDistanceField = true, MsdfSize = 96, MsdfPixelRange = 24, Hinting = TextServer.Hinting.None }; } catch (ApiError) { }
    }

    static string Key(string name, string[] houses) => $"{name}\n{string.Join('+', houses)}";
    /// <summary>The back when it is drawn already.</summary>
    public static Texture2D? Had(string name, string[] houses) => Drawn.GetValueOrDefault(Key(name, houses));

    /// <summary>What <see cref="Art.Had"/> knows a drawn back by.</summary>
    public static string PathOf(string name, string[] houses) => "keyforge/back/" + Key(name, houses);

    /// <summary>Draws a deck's back, one after the other so that a long list stays smooth. The newest are kept.</summary>
    public static Task<Texture2D?> Get(string name, string[] houses)
    {
        var key = Key(name, houses);
        if (Drawn.TryGetValue(key, out var had)) return Task.FromResult<Texture2D?>(had);
        if (Coming.TryGetValue(key, out var on)) return on;
        var work = Make(key, name, houses);
        if (!work.IsCompleted) Coming[key] = work;
        return work;
    }

    static async Task<Texture2D?> Make(string key, string name, string[] houses)
    {
        await One.WaitAsync();
        try
        {
            await Load();
            if (_blank is null) return null;
            var view = new SubViewport { Size = new(600, 840), RenderTargetUpdateMode = SubViewport.UpdateMode.Once, RenderTargetClearMode = SubViewport.ClearMode.Once, TransparentBg = true, Disable3D = true };
            view.AddChild(new BackDrawing(name, houses, _blank, _font, Places) { Size = view.Size });
            App.It.AddChild(view);
            await view.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = view.GetTexture().GetImage();
            view.QueueFree();
            await Task.Run(() => image.GenerateMipmaps());
            var texture = ImageTexture.CreateFromImage(image);
            Drawn[key] = texture;
            Art.Name(PathOf(name, houses), texture);
            Order.AddLast(key);
            if (Order.Count > Kept) { Drawn.Remove(Order.First!.Value); Order.RemoveFirst(); }
            return texture;
        }
        catch (ApiError) { return null; }
        finally { One.Release(); Coming.Remove(key); }
    }

    /// <summary>Text in the letters people see: an accent or an emoji stays with its letter.</summary>
    internal static List<string> Letters(string text)
    {
        var list = new List<string>();
        for (var e = StringInfo.GetTextElementEnumerator(text); e.MoveNext();) list.Add(e.GetTextElement());
        return list;
    }
}

/// <summary>Draws one back. Lengths are those of data/keyforge/back.json.</summary>
partial class BackDrawing : Control
{
    readonly string _name = "";
    readonly string[] _houses = [];
    readonly Texture2D _blank = null!;
    readonly Font _font = null!;
    readonly J _at;
    readonly List<Texture2D> _badges = [];

    public BackDrawing() { }
    public BackDrawing(string name, string[] houses, Texture2D blank, Font? font, J at)
    {
        (_name, _houses, _blank, _at) = (name.Replace("\u200b", "").Trim(), houses, blank, at);
        _font = font is null ? Look.Sans(700) : new FontVariation { BaseFont = font, Fallbacks = [Look.Sans(700)] };
    }

    float Wide(string text, float size) => Backs.Letters(text).Sum(l => _font.GetStringSize(l, HorizontalAlignment.Left, -1, 100).X) * size / 100;
    /// <summary>The largest whole size at which every text fits.</summary>
    int Fit(IEnumerable<string> texts, float most, float width) => (int)Math.Max(1, Math.Min(most, texts.Select(t => MathF.Floor(100 * width / Math.Max(1, Wide(t, 100)))).DefaultIfEmpty(most).Min()));

    public override void _Draw()
    {
        DrawTextureRect(_blank, new(Vector2.Zero, Size), false);
        var crop = _at["crop"];
        var scale = new Vector2(Size.X / crop["width"].F, Size.Y / crop["height"].F);
        var origin = -new Vector2(crop["x"].F, crop["y"].F) * scale;
        void Turn(Vector2 at, float angle) => DrawSetTransform(origin + at * scale, angle, scale);

        var ring = _at["icon"];
        for (var i = 0; i < _houses.Length; i++)
        {
            if (Symbols.House(_houses[i]) is not { } badge) continue;
            var spot = _at["houses"][i]["icon"].Floats;
            var used = badge.GetUsedRect();
            var texture = ImageTexture.CreateFromImage(badge);
            _badges.Add(texture);
            var k = ring["diameter"].F / Math.Max(used.Size.X, used.Size.Y);
            var size = (Vector2)used.Size * k;
            Turn(new(spot[0], spot[1]), 0);
            // Cut to the ring: a fan of the badge.
            var clip = ring["clipRadius"].F;
            var points = new Vector2[64];
            var uvs = new Vector2[64];
            for (var n = 0; n < 64; n++)
            {
                var p = Vector2.FromAngle(n * MathF.Tau / 64) * clip;
                p = p.Clamp(-size / 2, size / 2);
                points[n] = p;
                uvs[n] = ((Vector2)used.Position + (p + size / 2) / k) / badge.GetSize();
            }
            DrawColoredPolygon(points, Colors.White, uvs, texture);
        }

        var (one, two, radius, middle) = (_at["name"]["oneLine"], _at["name"]["twoLines"], _at["name"]["curveRadius"].F, _at["name"]["centerX"].F);
        string[] lines = [_name];
        float[] y = [one["lineY"].F];
        var big = Fit(lines, one["fontSize"].F, one["maxWidth"].F);
        if (big < one["minFontSize"].F && Halves() is { } halves) { lines = halves; y = two["lineY"].Floats; big = Fit(lines, two["fontSize"].F, two["maxWidth"].F); }
        for (var i = 0; i < lines.Length; i++)
        {
            // Steps go along the curve, so letters keep their distance where it is steep.
            var along = -Wide(lines[i], big) / 2;
            foreach (var letter in Backs.Letters(lines[i]))
            {
                var width = Wide(letter, big);
                var angle = (along + width / 2) / radius;
                along += width;
                Turn(new(middle + radius * MathF.Sin(angle), y[i] + radius * (1 - MathF.Cos(angle))), angle);
                Gold(letter, big);
            }
        }

        string[] labels = [.. _houses.Select(Names.House)];
        var small = Fit(labels, _at["label"]["fontSize"].F, _at["label"]["safeWidth"].F);
        for (var i = 0; i < labels.Length; i++)
        {
            var spot = _at["houses"][i]["label"].Floats;
            Turn(new(spot[0], spot[1]), 0);
            Gold(labels[i], small);
        }
    }

    /// <summary>The name in two lines of about the same length.</summary>
    string[]? Halves()
    {
        var words = _name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Enumerable.Range(1, Math.Max(0, words.Length - 1)).Select(n => new[] { string.Join(' ', words[..n]), string.Join(' ', words[n..]) }).MinBy(l => l.Max(t => Wide(t, 100)));
    }

    /// <summary>Gold letters with a soft shadow, their capitals' middle on the origin.</summary>
    void Gold(string text, int size)
    {
        var at = new Vector2(-_font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2, size * .35f);
        for (var r = 4; r > 0; r--) DrawStringOutline(_font, at + new Vector2(0, 3), text, HorizontalAlignment.Left, -1, size, r * 3, new Color(0, 0, 0, .28f));
        DrawString(_font, at + new Vector2(0, 1.5f), text, HorizontalAlignment.Left, -1, size, new Color("#a98457"));
        DrawString(_font, at, text, HorizontalAlignment.Left, -1, size, new Color("#e6cfa3"));
    }
}

/// <summary>A deck's back as a picture in a list. It fills in when it is drawn.</summary>
partial class DeckBack : TextureRect
{
    public DeckBack() { }
    public DeckBack(J deck) : this(deck["name"].Str, Decklist.HousesOf(deck)) { }
    public DeckBack(string name, string[] houses)
    {
        ExpandMode = ExpandModeEnum.IgnoreSize; StretchMode = StretchModeEnum.KeepAspectCentered; TextureFilter = TextureFilterEnum.LinearWithMipmaps; MouseFilter = MouseFilterEnum.Ignore;
        Texture = Backs.Had(name, houses);
        if (Texture is null) Fill(name, houses);
    }
    async void Fill(string name, string[] houses)
    {
        var t = await Backs.Get(name, houses);
        if (IsInstanceValid(this)) Texture = t;
    }
}
