using System.Text;
using System.Text.RegularExpressions;
using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>The icons in card text and on the table: the game's text icons (data/keyforge/icons.json) and the houses' badges, which come from the pack on the server.</summary>
static partial class Symbols
{
    static readonly J Drawn = J.File("res://data/keyforge/icons.json");
    static readonly Dictionary<string, Texture2D> Made = [];
    static readonly Dictionary<string, Image> Badges = [];
    static Task? _load;

    public static bool Knows(string code) => Drawn.Has(code) || Names.HouseId(code) == code;
    public static string Name(string code) => Drawn[code]["name"].Str is { Length: > 0 } n ? n : Names.House(code);
    public static Color Tint(string code) => Drawn.Has(code) ? new Color(Drawn[code]["tint"].Str) : Colors.White;

    /// <summary>Reads the badges of the installed pack. Screens await it before they draw a house.</summary>
    public static Task Load() => _load is null or { IsFaulted: true } ? _load = Read() : _load;

    static async Task Read()
    {
        // Today's pack carries the badges inside its program for the web, as pictures in text form.
        var text = Encoding.UTF8.GetString(await Content.Bytes(Catalog.Game, "client/plugin.js"));
        var found = await Task.Run(() =>
        {
            var all = new List<(string, Image)>();
            foreach (Match m in Badge().Matches(text))
                if (Art.Decode(Convert.FromBase64String(m.Groups[2].Value)) is { } image) all.Add((m.Groups[1].Value, image));
            return all;
        });
        foreach (var (house, image) in found) Badges[house] = image;
    }

    [GeneratedRegex("houses/([a-z-]+)\\.webp\"?:\\s*\"data:image/webp;base64,([A-Za-z0-9+/=]+)")]
    private static partial Regex Badge();

    /// <summary>A house's badge without its clear margin, for drawing.</summary>
    public static Image? House(string house) => Badges.GetValueOrDefault(house);

    /// <summary>The icon of a code, in its colour, at the size it is shown (points).</summary>
    public static Texture2D? Get(string code, int size, Color? tint = null)
    {
        var ink = tint ?? Tint(code);
        var key = $"{code} {size} {ink.ToHtml()} {App.Scale}";
        if (Made.TryGetValue(key, out var had)) return had;
        Image image;
        if (Drawn.Has(code))
        {
            image = new Image();
            var shape = Drawn[code]["shape"].Str.Replace("currentColor", "#" + ink.ToHtml(false));
            image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24' fill='none' stroke='#{ink.ToHtml(false)}' stroke-width='1.8' stroke-linejoin='round' stroke-linecap='round'>{shape}</svg>", size * Math.Max(1, App.Scale) / 24);
        }
        else if (Badges.TryGetValue(code, out var badge))
        {
            image = (Image)badge.Duplicate();
            image.ClearMipmaps();
            var px = (int)MathF.Round(size * Math.Max(1, App.Scale));
            image.Resize(px, px * badge.GetHeight() / badge.GetWidth(), Image.Interpolation.Lanczos);
        }
        else return null;
        var t = ImageTexture.CreateFromImage(image);
        t.SetSizeOverride(new(size, size));
        return Made[key] = t;
    }

    /// <summary>An icon as a control. `label` names it for the pointer.</summary>
    public static TextureRect Icon(string code, int size = 18, bool label = false, Color? tint = null) => new()
    {
        Texture = Get(code, size, tint), CustomMinimumSize = new(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TooltipText = label ? Name(code) : "", MouseFilter = label ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };

    /// <summary>Card text that wraps, with its icons in the line.</summary>
    public static RichTextLabel Text(string text, float size = 13, Color? color = null, bool italic = false)
    {
        var l = new RichTextLabel { FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
        l.AddThemeFontOverride("normal_font", italic ? Slanted() : Look.Sans(550));
        l.AddThemeFontSizeOverride("normal_font_size", (int)MathF.Round(size));
        l.AddThemeColorOverride("default_color", color ?? Look.Text);
        l.AddThemeConstantOverride("line_separation", (int)MathF.Round(size * .3f));
        // Some cards lack the space before a reminder: "Assault 2.(Before".
        text = Glued().Replace(text, "$1 (");
        var at = 0;
        foreach (Match m in Code().Matches(text))
        {
            var code = m.Groups[1].Value;
            var big = Drawn.Has(code) ? size * 1.25f : size * 1.5f;
            if (Get(code, (int)MathF.Round(big)) is not { } icon) continue;
            l.AddText(text[at..m.Index]);
            l.AddImage(icon, (int)MathF.Round(big), (int)MathF.Round(big), null, InlineAlignment.Center, default, default, false, Name(code));
            at = m.Index + m.Length;
        }
        l.AddText(text[at..]);
        return l;
    }

    static Font Slanted() => new FontVariation { BaseFont = Look.Sans(500), VariationTransform = new Transform2D(1, 0, .2f, 1, 0, 0) };
    [GeneratedRegex("\\{([a-z-]+)\\}")] private static partial Regex Code();
    [GeneratedRegex("([.!?])\\(")] private static partial Regex Glued();
}
