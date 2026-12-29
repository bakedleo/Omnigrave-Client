using Godot;

namespace Omnigrave;

/// <summary>The colours of the chosen theme, the fonts and the icons. Read colours at build time: a screen is built again when the theme changes.</summary>
public static class Look
{
    static readonly J Themes = J.File("res://data/themes.json"), Shapes = J.File("res://data/icons.json");
    static readonly Dictionary<string, Texture2D> Icons = [];
    static readonly Dictionary<(string, int), Font> Fonts = [];

    public static string Theme { get; private set; } = "midnight";
    public static IEnumerable<string> ThemeNames => Themes.Names;
    public static Theme Sheet { get; private set; } = null!;

    public static Color Bg0, Bg1, Bg2, Pn, Pn2, Head, Line, Line2, Text, Muted, Dim, Gold, Gold2, GoldHi, GoldLo, OnGold, Blue, Red, Red2, Green, Violet, Bright, PlateHi, PlateLo, Metal1, Metal2;
    public static Color Wash, Edge, Shade;
    public static bool Light => Theme == "ivory";
    /// <summary>A bright colour for the table, which stays dark in a light theme as well.</summary>
    public static Color Felt(string name) => new(Themes[Light ? "midnight" : Theme][name].Str);
    /// <summary>What the player's Text Size makes of every font size.</summary>
    public static float Type { get; private set; } = 1;
    public static readonly (string Name, float Type)[] TextSizes = [("S", .9f), ("M", 1), ("L", 1.15f), ("XL", 1.3f)];
    /// <summary>A font size as the player wants it.</summary>
    public static int Px(int size) => Mathf.RoundToInt(size * Type);

    public static void Use(string theme)
    {
        if (Themes[theme].None) theme = "midnight";
        Theme = theme;
        Type = TextSizes.FirstOrDefault(t => t.Name == Settings.TextSize, TextSizes[1]).Type;
        var t = Themes[theme];
        Color C(string name) => new(t[name].Str);
        Bg0 = C("bg0"); Bg1 = C("bg1"); Bg2 = C("bg2"); Pn = C("pn"); Pn2 = C("pn2"); Head = C("head"); Line = C("line"); Line2 = C("line2");
        Text = C("text"); Muted = C("muted"); Dim = C("dim"); Gold = C("gold"); Gold2 = C("gold2"); GoldHi = C("gold-hi"); GoldLo = C("gold-lo"); OnGold = C("on-gold");
        Blue = C("blue"); Red = C("red"); Red2 = C("red2"); Green = C("green"); Violet = C("violet"); Bright = C("bright");
        PlateHi = C("plate-hi"); PlateLo = C("plate-lo"); Metal1 = C("metal-1"); Metal2 = C("metal-2");
        Wash = Gold.A(.15f); Edge = Gold.A(.5f); Shade = Bg0.A(.92f);
        Icons.Clear();
        Sheet = LookTheme.Make();
    }

    public static Color A(this Color c, float alpha) => new(c, alpha);
    /// <summary>`k` of a in b, as CSS color-mix does.</summary>
    public static Color Mix(Color a, Color b, float k) => b.Lerp(a, k);

    /// <summary>Text font (Inter) of a weight from 100 to 900.</summary>
    public static Font Sans(int weight = 500) => Font_("inter", weight, 0);
    /// <summary>Heading font (Cinzel). Never for names that players chose.</summary>
    public static Font Display(int weight = 600) => Font_("cinzel", weight, 0);
    /// <summary>Small capital labels: heavy Inter with wide spacing.</summary>
    public static Font Caps() => Font_("inter", 700, 1);

    /// <summary>The same letters for the table: with smaller copies of each, so that they stay whole far away and at lower qualities.</summary>
    public static Font Far(string family, int weight) => Font_(family, weight, 0, true);

    /// <summary>The lettering an arena's numbers and names are written in: cut into stone, or by pen, upright or leaning.</summary>
    public static Font Pen(string arena)
    {
        var hand = arena switch { "cinder" or "astral" => "pen-cut", "lanternwick" or "corsair" => "pen-slant", _ => "pen-quill" };
        if (Fonts.TryGetValue((hand, 0), out var had)) return had;
        var made = new FontFile { Data = GD.Load<FontFile>($"res://fonts/{hand}.ttf").Data, GenerateMipmaps = true, Hinting = TextServer.Hinting.None };
        made.Fallbacks = [Far("inter", 700)];
        return Fonts[(hand, 0)] = made;
    }

    static readonly Dictionary<string, FontFile> FarFiles = [];
    static FontFile File(string file, bool far)
    {
        var plain = GD.Load<FontFile>($"res://fonts/{file}.woff2");
        if (!far) return plain;
        if (!FarFiles.TryGetValue(file, out var made)) FarFiles[file] = made = new FontFile { Data = plain.Data, GenerateMipmaps = true, Hinting = TextServer.Hinting.None };
        return made;
    }

    static Font Font_(string family, int weight, int spacing, bool far = false)
    {
        var at = weight * 10 + spacing + (far ? 5 : 0);
        if (Fonts.TryGetValue((family, at), out var had)) return had;
        Font One(string file) => new FontVariation { BaseFont = File(file, far), VariationOpentype = new() { [2003265652] = weight }, SpacingGlyph = spacing };
        var font = (FontVariation)One(family + "-latin");
        font.Fallbacks = family == "inter" ? [One("inter-latin-ext"), One("inter-greek"), One("inter-cyrillic")] : [One("cinzel-latin-ext"), One("inter-latin"), One("inter-greek"), One("inter-cyrillic")];
        return Fonts[(family, at)] = font;
    }

    /// <summary>One of our icons, white, so that a control can tint it. Names are the keys of data/icons.json.</summary>
    public static Texture2D Icon(string name, int size = 16, string ink = "#fff")
    {
        var scale = Math.Max(1, App.Scale);
        var key = $"{name} {size} {ink}";
        if (Icons.TryGetValue(key, out var had)) return had;
        var image = new Image();
        var shape = Shapes[name].Str.Replace("currentColor", ink);
        image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"{ink}\" stroke-width=\"2\" stroke-linecap=\"square\">{shape}</svg>", size * scale / 24f);
        var texture = ImageTexture.CreateFromImage(image);
        texture.SetSizeOverride(new(size, size));
        return Icons[key] = texture;
    }

    /// <summary>A drawing from brand/, at the size it is shown.</summary>
    public static Texture2D Brand(string name, int height)
    {
        var key = $"brand {name} {height}";
        if (Icons.TryGetValue(key, out var had)) return had;
        var image = new Image();
        var svg = FileAccess.GetFileAsString($"res://brand/{name}.svg");
        var box = System.Text.RegularExpressions.Regex.Match(svg, "viewBox=\"0 0 ([\\d.]+) ([\\d.]+)\"");
        float w = float.Parse(box.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), h = float.Parse(box.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        image.LoadSvgFromString(svg, height * App.Scale / h);
        var texture = ImageTexture.CreateFromImage(image);
        texture.SetSizeOverride(new((int)(height * w / h), height));
        return Icons[key] = texture;
    }
}
