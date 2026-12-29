using Godot;

namespace Omnigrave;

/// <summary>What the player chose on this device. Change a field, then Save(). Add fields here with their name in <see cref="Fields"/>.</summary>
public static class Settings
{
    const string FileName = "user://settings.json";
    public static string Theme = "midnight", Arena = "lanternwick";
    public static bool Mini, Mute, Meter, Calm, FieldArt = true, ZoneLabels = true, Motion = true, ConfirmPhase;
    /// <summary>0 Low, 1 Medium, 2 High, 3 Cinematic.</summary>
    public static int Quality = App.Touch ? 1 : Weak && !Devtools.Pictures ? 0 : 2;
    /// <summary>Frames a second at most; 0 lets the screen decide.</summary>
    public static int Frames;
    public static double Tilt = .62, Speed = 1, Volume = .2, Music = .5, Ambience = .4, Effects = .65, Combat = .6, Abilities = .55, Interface = .25;
    public static string TextSize = "M";
    /// <summary>Anything a screen wants to remember by itself: chosen tabs, sizes, sort orders.</summary>
    public static readonly Dictionary<string, string> More = [];

    static readonly (string Name, Func<object> Get, Action<J> Set)[] Fields =
    [
        ("theme", () => Theme, v => Theme = v.Str), ("arena", () => Arena, v => Arena = v.Str), ("mini", () => Mini, v => Mini = v.Bool), ("mute", () => Mute, v => Mute = v.Bool), ("meter", () => Meter, v => Meter = v.Bool),
        ("calm", () => Calm, v => Calm = v.Bool), ("fieldArt", () => FieldArt, v => FieldArt = v.Bool), ("zoneLabels", () => ZoneLabels, v => ZoneLabels = v.Bool), ("motion", () => Motion, v => Motion = v.Bool), ("confirmPhase", () => ConfirmPhase, v => ConfirmPhase = v.Bool),
        ("quality", () => Quality, v => Quality = Math.Clamp(v.Int, 0, 3)), ("frames", () => Frames, v => Frames = v.Int), ("tilt", () => Tilt, v => Tilt = v.Num), ("speed", () => Speed, v => Speed = v.Num),
        ("volume", () => Volume, v => Volume = v.Num), ("music", () => Music, v => Music = v.Num), ("ambience", () => Ambience, v => Ambience = v.Num), ("effects", () => Effects, v => Effects = v.Num), ("combat", () => Combat, v => Combat = v.Num),
        ("abilities", () => Abilities, v => Abilities = v.Num), ("interface", () => Interface, v => Interface = v.Num), ("textSize", () => TextSize, v => TextSize = v.Str)
    ];

    /// <summary>After a change was saved.</summary>
    public static event Action? Changed;

    public static void Load()
    {
        J had;
        try { had = J.File(FileName); } catch (System.Text.Json.JsonException) { Apply(); return; }
        foreach (var (name, _, set) in Fields) if (had.Has(name)) set(had[name]);
        foreach (var (name, v) in had["more"].Pairs) More[name] = v.Str;
        Apply();
    }

    /// <summary>For trying things: any setting by its name in the file.</summary>
    public static bool Put(string name, string value)
    {
        foreach (var (known, get, set) in Fields)
        {
            if (known != name) continue;
            set(J.Of(get() switch { bool => value is "true" or "1", int => int.Parse(value), double => double.Parse(value, System.Globalization.CultureInfo.InvariantCulture), _ => value }));
            Save();
            return true;
        }
        return false;
    }

    public static void Save()
    {
        var all = new Body();
        foreach (var (name, get, _) in Fields) all[name] = get();
        all["more"] = More;
        using (var f = FileAccess.Open(FileName, FileAccess.ModeFlags.Write)) f?.StoreString(J.Text(all));
        Apply();
        Changed?.Invoke();
    }

    /// <summary>No graphics card: the processor draws, so everything starts at the lightest and slow.</summary>
    public static bool Weak => RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu || RenderingServer.GetVideoAdapterName().Contains("Basic Render", StringComparison.OrdinalIgnoreCase);
    static void Apply() => Engine.MaxFps = Frames == 0 && Weak && !Devtools.Pictures ? 20 : Frames;
}
