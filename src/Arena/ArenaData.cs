using System.IO.Compression;
using System.Runtime.InteropServices;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>An arena as its files describe it (CONTRIBUTING.md, "arena.json"). Read off the main thread.</summary>
public sealed class ArenaData
{
    public string Id = "";
    public bool Mini;
    public J Info;
    /// <summary>The unpacked shapes; empty once the arena stands (<see cref="LetGo"/>).</summary>
    public byte[] Bin = [];
    string _dir = "";
    public MeshData[] Meshes = [];
    public ImageTexture?[] Images = [];

    /// <summary>The arenas the app knows, in the order of the picker.</summary>
    public static readonly (string Id, string Name)[] All =
    [
        ("moonwell", "Moonwell Shrine"), ("cinder", "Cinder Sanctum"), ("lanternwick", "Lanternwick Inn"), ("pearlwater", "Pearlwater"),
        ("corsair", "Corsair's Wake"), ("astral", "Astral Meridian"), ("candlemere", "Candlemere Hall"), ("badger", "The Badger & Barrel")
    ];

    public static bool HasMini(string id) => FileAccess.FileExists($"res://data/arenas/{id}/mini/arena.json");
    public static string NameOf(string id) => All.FirstOrDefault(a => a.Id == id).Name ?? id;

    public static Task<ArenaData> Load(string id, bool mini) => Task.Run(() =>
    {
        mini &= HasMini(id);
        var dir = $"res://data/arenas/{id}/{(mini ? "mini/" : "")}";
        var a = new ArenaData { Id = id, Mini = mini, Info = J.File(dir + "arena.json"), _dir = dir };
        a.Fill();
        Stages.Tell("arena", "shapes unpacked");
        var images = a.Info["images"].ToList();
        a.Images = new ImageTexture?[images.Count];
        // Not all at once: each holds its whole picture until it is pressed.
        Parallel.For(0, images.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
        {
            using var m = new Image();
            if (m.LoadWebpFromBuffer(FileAccess.GetFileAsBytes(dir + images[i]["file"].Str)) != Error.Ok) return;
            m.GenerateMipmaps();
            a.Images[i] = Pressed.Texture(m);
        });
        a.Meshes = a.Info["meshes"].Select(m => new MeshData(a, m)).ToArray();
        return a;
    });

    /// <summary>Reads the shapes, if they were let go. Off the main thread.</summary>
    public void Fill()
    {
        if (Bin.Length > 0) return;
        var packed = FileAccess.GetFileAsBytes(_dir + "scene.bin.gz");
        // The last four bytes tell how much it is unpacked, so it is unpacked into its place.
        var to = new byte[BitConverter.ToInt32(packed, packed.Length - 4)];
        using var z = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
        z.ReadExactly(to);
        Bin = to;
    }

    /// <summary>The scenery is built and has its own copy: a dozen megabytes nobody needs until the quality changes.</summary>
    public void LetGo()
    {
        Bin = [];
        foreach (var m in Meshes) m.LetGo();
    }

    public ReadOnlySpan<T> Read<T>(int at, int n) where T : struct => MemoryMarshal.Cast<byte, T>(Bin.AsSpan(at))[..n];
}

/// <summary>One shape, unpacked: arena axes, wound the way Godot wants it.</summary>
public sealed class MeshData
{
    readonly ArenaData _a;
    readonly J _m;
    public readonly int Count, Indices;
    Vector3[]? _at, _way;
    public MeshData(ArenaData a, J m) { _a = a; _m = m; Count = m["vertices"].Int; Indices = m["index"][1].Int; }

    public void LetGo() => _at = _way = null;

    public Vector3[] At
    {
        get
        {
            if (_at is not null) return _at;
            var r = new Vector3[Count];
            if (_m["short"] is { None: false } s)
            {
                var v = _a.Read<ushort>(s["at"].Int, Count * 4);
                float[] lo = s["low"].Floats, d = s["size"].Floats;
                for (var i = 0; i < Count; i++) r[i] = new(lo[0] + d[0] * v[i * 4] / 65535f, lo[1] + d[1] * v[i * 4 + 1] / 65535f, lo[2] + d[2] * v[i * 4 + 2] / 65535f);
            }
            else _a.Read<Vector3>(_m["position"].Int, Count).CopyTo(r);
            return _at = r;
        }
    }

    public Vector3[] Way
    {
        get
        {
            if (_way is not null) return _way;
            var r = new Vector3[Count];
            if (_m.Has("normal"))
            {
                var v = _a.Read<sbyte>(_m["normal"].Int, Count * 4);
                for (var i = 0; i < Count; i++) r[i] = new(v[i * 4] / 127f, v[i * 4 + 1] / 127f, v[i * 4 + 2] / 127f);
            }
            else Array.Fill(r, new Vector3(0, 0, 1));
            return _way = r;
        }
    }

    public Vector2[]? On { get { if (!_m.Has("uv")) return null; return _a.Read<Vector2>(_m["uv"].Int, Count).ToArray(); } }

    /// <summary>The root of each vertex' colour.</summary>
    public Color[]? Tint
    {
        get
        {
            if (!_m.Has("color")) return null;
            var v = _a.Read<byte>(_m["color"].Int, Count * 4);
            var r = new Color[Count];
            for (var i = 0; i < Count; i++) r[i] = new(v[i * 4] / 255f, v[i * 4 + 1] / 255f, v[i * 4 + 2] / 255f);
            return r;
        }
    }

    public int[] Index
    {
        get
        {
            var at = _m["index"][0].Int;
            if (Count >= 65536) return _a.Read<int>(at, Indices).ToArray();
            var v = _a.Read<ushort>(at, Indices);
            var r = new int[Indices];
            for (var i = 0; i < Indices; i++) r[i] = v[i];
            return r;
        }
    }
}
