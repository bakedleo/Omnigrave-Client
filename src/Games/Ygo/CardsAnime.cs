using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>
/// Yu-Gi-Oh! cards as the show draws them: the art of the official picture in a plain frame of the pack, with stars, ATK and DEF. A picture is
/// asked for by its usual path and <see cref="Tag"/>; <see cref="Art"/> puts it together once and keeps it like any other.
/// </summary>
public static class Anime
{
    public const string Tag = "#ygo-anime";
    const string Key = "ygo.anime";
    /// <summary>The player wants cards this way, on every screen of the game.</summary>
    public static bool On { get => Settings.More.GetValueOrDefault(Key) == "1"; set { Settings.More[Key] = value ? "1" : ""; Settings.Save(); } }

    /// <summary>What the frames of the pack are drawn in.</summary>
    const int Wide = 600, High = 875;
    static readonly Rect2I Window = new(15, 15, 570, 621);

    /// <summary>Where the art lies on an official card, as shares of it.</summary>
    public static Rect2 ArtBox(Card c) => c.Scale >= 0 ? new(.066f, .179f, .868f, .44f) : new(.1218f, .183f, .7562f, .519f);

    static readonly Dictionary<string, Task<Image?>> Frames = [];
    static Task<Dictionary<char, Image>>? _signs;

    /// <summary>Call once: from then on <see cref="Art"/> knows these pictures.</summary>
    public static void Start() => Art.Dressed[Tag[1..]] = Make;

    static async Task<Image> Make(string path, Image official)
    {
        if (await Catalog.Load() is not { } all || all.Get(path[(path.LastIndexOf('/') + 1)..].Split('?')[0]) is not { } c || c.Frame == Frame.Skill) return official;
        var name = c.Frame.ToString().ToLowerInvariant() + (c.Scale >= 0 ? "_pendulum" : "");
        if (!Frames.TryGetValue(name, out var asked) || asked.IsCompleted && asked.Result is null) asked = Frames[name] = Read(name);
        if (await asked is not { } frame) return official;
        var signs = await (_signs ??= Signs());
        return await Task.Run(() => Compose(c, official, frame, signs));
    }

    static async Task<Image?> Read(string name)
    {
        try
        {
            var bytes = await Content.Bytes(Catalog.Game, $"data/anime/{name}.webp");
            return await Task.Run(() =>
            {
                var i = new Image();
                if (i.LoadWebpFromBuffer(bytes) != Error.Ok) return null;
                i.Convert(Image.Format.Rgba8);
                if (i.GetWidth() != Wide || i.GetHeight() != High) i.Resize(Wide, High);
                return i;
            });
        }
        catch (ApiError) { return null; }
    }

    static Image Compose(Card c, Image official, Image frame, Dictionary<char, Image> signs)
    {
        var (w, h) = (official.GetWidth(), official.GetHeight());
        var box = ArtBox(c);
        // As much of the art as has the window's shape, from its middle.
        var from = new Rect2(box.Position * new Vector2(w, h), box.Size * new Vector2(w, h));
        var shape = Window.Size.X / (float)Window.Size.Y;
        if (from.Size.X / from.Size.Y > shape) { var x = from.Size.Y * shape; from = new(from.Position.X + (from.Size.X - x) / 2, from.Position.Y, x, from.Size.Y); }
        else { var y = from.Size.X / shape; from = new(from.Position.X, from.Position.Y + (from.Size.Y - y) / 2, from.Size.X, y); }
        var art = official.GetRegion((Rect2I)from);
        art.ClearMipmaps();
        art.Convert(Image.Format.Rgba8);
        art.Resize(Window.Size.X, Window.Size.Y, Image.Interpolation.Cubic);
        var card = Image.CreateEmpty(Wide, High, false, Image.Format.Rgba8);
        card.BlitRect(art, new(Vector2I.Zero, Window.Size), Window.Position);
        card.BlendRect(frame, new(0, 0, Wide, High), Vector2I.Zero);

        void Put(string text, Vector2 middle, float high, float most)
        {
            var parts = text.Where(signs.ContainsKey).Select(ch => signs[ch]).ToArray();
            if (parts.Length == 0) return;
            var k = Math.Min(high / parts[0].GetHeight(), most / parts.Sum(p => p.GetWidth()));
            var at = middle.X - parts.Sum(p => p.GetWidth()) * k / 2;
            foreach (var p in parts)
            {
                var one = (Image)p.Duplicate();
                one.Resize(Math.Max(1, (int)(p.GetWidth() * k)), Math.Max(1, (int)(p.GetHeight() * k)), Image.Interpolation.Lanczos);
                card.BlendRect(one, new(Vector2I.Zero, one.GetSize()), new((int)at, (int)(middle.Y - one.GetHeight() / 2f)));
                at += p.GetWidth() * k;
            }
        }
        if (c.Monster)
        {
            static string Num(int v) => v < 0 ? "?" : v.ToString();
            Put(Num(c.Atk), new(162, 789), 74, 200);
            Put(c.Frame == Frame.Link ? $"LINK-{c.Level}" : Num(c.Def), new(437, 789), 74, 200);
            if (c.Frame != Frame.Link && c.Level > 0) Put(new string(c.Frame == Frame.Xyz ? Rank : Star, c.Level), new(300, 692), 46, 540);
            if (c.Scale >= 0) { Put(c.Scale.ToString(), new(39, 610), 40, 44); Put(c.Scale.ToString(), new(561, 610), 40, 44); }
        }
        // The corners of the frame are the card's; the picture takes the size the official one had.
        card.Resize(w, h, Image.Interpolation.Lanczos);
        card.GenerateMipmaps();
        return card;
    }

    const char Star = '*', Rank = '#';
    /// <summary>The numbers and stars, drawn once.</summary>
    static async Task<Dictionary<char, Image>> Signs()
    {
        const string text = "0123456789?LINK-";
        const int size = 84;
        var font = Look.Sans(800);
        var wide = text.Select(ch => (int)MathF.Ceiling(font.GetStringSize(ch.ToString(), HorizontalAlignment.Left, -1, 72).X)).ToArray();
        var sheet = new Control { Size = new(wide.Sum() + 2 * size, size) };
        sheet.Draw += () =>
        {
            float x = 0, line = size / 2f + (font.GetAscent(72) - font.GetDescent(72)) / 2;
            for (var i = 0; i < text.Length; x += wide[i++]) sheet.DrawString(font, new(x, line), text[i].ToString(), HorizontalAlignment.Left, -1, 72, new Color("1a120c"));
            foreach (var (disc, rim) in ((string, string)[])[("d8481c", "7c1c08"), ("1b1b22", "8d8d99")])
            {
                var middle = new Vector2(x + size / 2f, size / 2f);
                sheet.DrawCircle(middle, 38, new Color(rim), true, -1, true);
                sheet.DrawCircle(middle, 34, new Color(disc), true, -1, true);
                sheet.DrawColoredPolygon([.. Enumerable.Range(0, 10).Select(k => middle + Vector2.Up.Rotated(k * MathF.PI / 5) * (k % 2 == 0 ? 30 : 12.5f))], new Color("ffd84a"));
                x += size;
            }
        };
        var view = new SubViewport { Size = (Vector2I)sheet.Size, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa2D = Viewport.Msaa.Msaa4X };
        view.AddChild(sheet);
        App.It.AddChild(view);
        for (var i = 0; i < 2; i++) await App.It.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var all = view.GetTexture().GetImage();
        view.QueueFree();
        all.Convert(Image.Format.Rgba8);
        var signs = new Dictionary<char, Image>();
        var left = 0;
        for (var i = 0; i < text.Length; left += wide[i++]) signs[text[i]] = all.GetRegion(new(left, 0, wide[i], size));
        signs[Star] = all.GetRegion(new(left, 0, size, size));
        signs[Rank] = all.GetRegion(new(left + size, 0, size, size));
        return signs;
    }
}
