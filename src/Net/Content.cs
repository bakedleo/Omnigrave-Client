using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Godot;

namespace Omnigrave;

/// <summary>The files of a game's pack: cards, layouts, sounds. Fetched once for each version and kept in user://cache.</summary>
public static class Content
{
    static readonly ConcurrentDictionary<string, Task<byte[]>> Asked = new();
    static readonly ConcurrentDictionary<string, Task<J>> Read = new();

    /// <summary>A file of the installed pack, such as ("ygo", "data/cards.json") or ("ygo", "client/skin.json").</summary>
    public static string Path(string game, string path) => $"/content/games/{game}/{Session.Game(game)["version"].Str}/{path}";
    public static Task<byte[]> Bytes(string game, string path)
    {
        var version = Session.Game(game)["version"].Str;
        return Asked.GetOrAdd($"/content/games/{game}/{version}/{path}", async at =>
        {
            var file = Files.Cache($"games/{game}/{version}/{path}");
            if (File.Exists(file)) return await File.ReadAllBytesAsync(file);
            try
            {
                var (bytes, _) = await Api.Raw("GET", at);
                _ = Task.Run(() => Files.Save(file, bytes));
                return bytes;
            }
            catch { Asked.TryRemove(at, out _); throw; }
        });
    }

    /// <summary>The same as JSON, read off the main thread once.</summary>
    public static Task<J> Json(string game, string path) =>
        Read.GetOrAdd($"{game} {Session.Game(game)["version"].Str} {path}", async key =>
        {
            try { var bytes = await Bytes(game, path); return await Task.Run(() => J.Parse(bytes)); }
            catch { Read.TryRemove(key, out _); throw; }
        });
}

static class Files
{
    public static readonly string Root = ProjectSettings.GlobalizePath("user://cache");
    public static string Cache(string path) => Path.Combine(Root, path.Replace("..", ""));
    public static void Save(string file, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var part = file + "." + Guid.NewGuid().ToString("N")[..6];
            File.WriteAllBytes(part, bytes);
            File.Move(part, file, true);
        }
        catch (IOException) { }
    }
}

/// <summary>Pictures from the server, in memory while they are in use and on the disk after that.</summary>
public static class Art
{
    const int Loads = 6;
    static readonly SemaphoreSlim Busy = new(Loads);
    static readonly Dictionary<string, WeakRef> Known = [];
    static readonly Dictionary<string, Task<Texture2D?>> Coming = [];
    static readonly LinkedList<(Texture2D Picture, int Bytes)> Recent = [];
    static int _recent;
    /// <summary>How much memory the newest pictures may keep after the last screen let go of them. A small one takes 0.1 MB, a full one 0.4 to 1.3.</summary>
    static int Kept => (App.Touch ? 32 : Settings.Quality == 0 ? 48 : 96) << 20;

    /// <summary>A card's picture. `key` as the game's card data names it, `size` "small" or "full". Null when the server has none.</summary>
    public static Task<Texture2D?> Card(string game, string key, string size = "small") => Get($"/content/art/{game}/{size}/{Api.Part(key)}");

    /// <summary>Any picture of the server by its path: a game's icon, a player's face, a card back.</summary>
    public static Task<Texture2D?> Get(string path)
    {
        if (Had(path) is { } had) return Task.FromResult<Texture2D?>(had);
        if (Coming.TryGetValue(path, out var on)) return on;
        var load = Load(path);
        if (!load.IsCompleted) Coming[path] = load;
        return load;
    }

    /// <summary>No picture is on its way.</summary>
    public static bool Idle => Coming.Count == 0;

    public static Texture2D? Had(string path) => Known.TryGetValue(path, out var w) && w.GetRef().AsGodotObject() is Texture2D t ? t : null;

    /// <summary>Gives a picture that the app drew itself a path, for parts that take only a path. Whoever made it holds on to it.</summary>
    public static void Name(string path, Texture2D made) => Known[path] = GodotObject.WeakRef(made);

    /// <summary>Pictures a game makes from one of the server's: "PATH#NAME" is what the maker with that name turns PATH's picture into. It gets the path and the picture.</summary>
    public static readonly Dictionary<string, Func<string, Image, Task<Image>>> Dressed = [];

    static readonly Dictionary<string, (string Version, DateTime At)> Since = [];
    /// <summary>When the pictures of the path's game last changed: what was kept before that is asked for again when it is next shown.</summary>
    static DateTime NewSince(string path)
    {
        if (!path.StartsWith("/content/art/")) return DateTime.MinValue;
        var game = path.Split('/')[3];
        var version = Session.Game(game)["download"]["artVersion"].Str;
        if (version == "") return DateTime.MinValue;
        if (Since.TryGetValue(game, out var known) && known.Version == version) return known.At;
        var note = Files.Cache($"art/{game}.version");
        if (!File.Exists(note) || File.ReadAllText(note) != version) Files.Save(note, Encoding.UTF8.GetBytes(version));
        var at = File.Exists(note) ? File.GetLastWriteTimeUtc(note) : DateTime.MinValue;
        Since[game] = (version, at);
        return at;
    }

    /// <summary>The game has new pictures: those in memory are read again when they are next asked for.</summary>
    static void Renew(string game, bool data, bool art)
    {
        if (art) foreach (var path in Known.Keys.Where(k => k.StartsWith($"/content/art/{game}/")).ToList()) Known.Remove(path);
    }
    static Art() => Live.Updated += Renew;

    static async Task<Texture2D?> Load(string asked)
    {
        var (path, dress) = asked.Split('#') is [var plain, var name] ? (plain, name) : (asked, "");
        await Busy.WaitAsync();
        try
        {
            var file = Files.Cache("art/" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Api.Server + path)))[..24]);
            byte[] bytes;
            var kept = File.Exists(file);
            if (kept && File.GetLastWriteTimeUtc(file) >= NewSince(path)) bytes = await File.ReadAllBytesAsync(file);
            else
                try { bytes = (await Api.Raw("GET", path)).Bytes; _ = Task.Run(() => Files.Save(file, bytes)); }
                catch (ApiError e) when (kept && e.Status == 0) { bytes = await File.ReadAllBytesAsync(file); }
            var image = await Task.Run(() => Decode(bytes));
            if (image is null) return null;
            if (Dressed.TryGetValue(dress, out var make)) { var raw = image; image = await make(path, image); if (image != raw) raw.Dispose(); }
            var picture = image;
            // Logos and faces are few and small, and have soft edges.
            var texture = path.StartsWith("/content/art/") ? await Task.Run(() => Pressed.Texture(picture)) : ImageTexture.CreateFromImage(picture);
            Known[asked] = GodotObject.WeakRef(texture);
            var size = Pressed.Size(image.GetWidth(), image.GetHeight());
            image.Dispose();
            Recent.AddFirst((texture, size)); _recent += size;
            while (_recent > Kept && Recent.Count > 1) { _recent -= Recent.Last!.Value.Bytes; Recent.RemoveLast(); }
            return texture;
        }
        catch (ApiError) { return null; }
        finally { Busy.Release(); Coming.Remove(asked); }
    }

    /// <summary>PNG, JPEG, WebP or SVG, with smaller copies for the distance.</summary>
    public static Image? Decode(byte[] b)
    {
        var image = new Image();
        var bad = b.Length < 12 ? Error.InvalidData
            : b[0] == 0xFF ? image.LoadJpgFromBuffer(b)
            : b[0] == 0x89 ? image.LoadPngFromBuffer(b)
            : b[0] == 'R' && b[8] == 'W' ? image.LoadWebpFromBuffer(b)
            : image.LoadSvgFromBuffer(b, 2);
        if (bad != Error.Ok || image.IsEmpty()) return null;
        image.GenerateMipmaps();
        return image;
    }
}

/// <summary>Shows a picture of the server as soon as it is there.</summary>
public partial class CardArt : TextureRect
{
    /// <summary>Height over width of a card.</summary>
    public const float Tall = 1.4f;
    string _path = "";
    public CardArt() { }
    public CardArt(string game, string key, string size) : this(key == "" ? "" : $"/content/art/{game}/{size}/{Api.Part(key)}") { }
    public CardArt(string path)
    {
        ExpandMode = ExpandModeEnum.IgnoreSize; StretchMode = StretchModeEnum.KeepAspectCentered; TextureFilter = TextureFilterEnum.LinearWithMipmaps; MouseFilter = MouseFilterEnum.Ignore;
        Show(path);
    }
    public async void Show(string path)
    {
        if (_path == path) return;
        _path = path;
        if (_none) { _none = false; Visible = true; }
        Texture = path == "" ? null : Art.Had(path);
        if (path == "" || Texture is not null) return;
        var t = await Art.Get(path);
        if (!IsInstanceValid(this) || _path != path) return;
        Texture = t;
        if (t is null) { _none = true; QueueRedraw(); if (Bare) Visible = false; }
    }
    /// <summary>The place of a card without a picture yet.</summary>
    public override void _Draw()
    {
        if (Texture is not null || _path == "") return;
        DrawRect(new(Vector2.Zero, Size), Look.Bg2.A(.6f));
        if (!_none || Says == "") return;
        var (font, wide) = (Look.Sans(600), Size.X - 12);
        var high = font.GetMultilineStringSize(Says, HorizontalAlignment.Center, wide, 11).Y;
        DrawMultilineString(font, new(6, (Size.Y - high) / 2 + font.GetAscent(11)), Says, HorizontalAlignment.Center, wide, 11, -1, Look.Text);
    }
    bool _none;
    /// <summary>What stands in the card's place when there is no picture of it.</summary>
    public string Says = "";
    /// <summary>Without a picture there is no place for one either.</summary>
    public bool Bare { get; set { field = value; if (value && _none) Visible = false; } }
}
