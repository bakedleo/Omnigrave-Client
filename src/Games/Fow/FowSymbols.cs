using System.Text;
using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>The will and cost symbols. Card texts write them as {W} or {3}.</summary>
public static class FowSymbols
{
    static readonly Dictionary<string, string> Names = [], Codes = [];
    static readonly Dictionary<string, Texture2D> Pictures = [];

    public static async Task Load()
    {
        if (Pictures.Count > 0) return;
        foreach (var (code, name) in (await Content.Json("fow", "client/skin.json"))["symbols"].Pairs) { Names[code] = name.Str; Codes[name.Str] = code; }
        await Task.WhenAll(Names.Keys.ToList().Select(async code =>
        {
            try { if (Art.Decode(await Content.Bytes("fow", $"data/symbols/{code}.webp")) is { } image) Pictures[code] = ImageTexture.CreateFromImage(image); }
            catch (ApiError) { }
        }));
    }

    public static string Name(string code) => Names.GetValueOrDefault(code, code);
    public static Texture2D? Picture(string code) => Pictures.GetValueOrDefault(Codes.GetValueOrDefault(code, code));

    /// <summary>One symbol. Its code when there is no picture.</summary>
    public static Control Icon(string code, float size = 17)
    {
        if (Picture(code) is not { } t) return Ui.Text(Name(code), null, 13, 700);
        return new TextureRect { Texture = t, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, CustomMinimumSize = new(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
    }

    /// <summary>Text split into words and symbols: (text, null) or (code, picture).</summary>
    public static IEnumerable<(string Text, Texture2D? Picture)> Split(string text)
    {
        var plain = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var end = text[i] == '{' ? text.IndexOf('}', i) : -1;
            if (end > 0 && Picture(text[(i + 1)..end]) is { } picture)
            {
                if (plain.Length > 0) { yield return (plain.ToString(), null); plain.Clear(); }
                yield return (text[(i + 1)..end], picture);
                i = end;
            }
            else plain.Append(text[i]);
        }
        if (plain.Length > 0) yield return (plain.ToString(), null);
    }

    /// <summary>Card text with its symbols, wrapping. `selects` lets a mouse mark and copy it.</summary>
    public static RichTextLabel Text(string text, int size = 13, Color? color = null, int weight = 500, bool wraps = true, bool selects = false)
    {
        var l = new RichTextLabel { FitContent = true, ScrollActive = false, AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off, SelectionEnabled = selects && !App.Touch, MouseFilter = selects && !App.Touch ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore };
        if (wraps) l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        l.AddThemeFontOverride("normal_font", Look.Sans(weight));
        l.AddThemeFontSizeOverride("normal_font_size", size);
        l.AddThemeColorOverride("default_color", color ?? Look.Text);
        Fill(l, text, size);
        return l;
    }

    public static void Fill(RichTextLabel l, string text, int size = 13)
    {
        l.Clear();
        var high = (int)Math.Round(size * 1.3);
        foreach (var (part, picture) in Split(text))
            if (picture is null) l.AddText(part);
            else l.AddImage(picture, high, high, null, InlineAlignment.Center, tooltip: Name(part));
    }
}
