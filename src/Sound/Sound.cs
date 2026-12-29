using Godot;

namespace Omnigrave;

/// <summary>
/// Every sound of the app. <c>Sound.Play("drop", x)</c> plays one, <c>Sound.Enter("corsair")</c> starts an arena's ambience and music,
/// <c>Sound.Leave()</c> ends them. Which files a name plays, how loud and how often is data: data/sound/sound.json; the list is in README.md.
/// All calls are for the main thread, cost little and never fail: an unknown name, a muted app or a file still loading is silence.
/// </summary>
public partial class Sound : Node
{
    const string Folder = "res://data/sound/", Table = "Table", Cards = "Cards", Ambience = "Ambience", Music = "Music", Hand = "Hand";
    /// <summary>Voices for short sounds. When all are taken the oldest gives way.</summary>
    const int Voices = 24;
    /// <summary>The five places a short sound can come from, left to right.</summary>
    static readonly float[] Sides = [-.8f, -.42f, 0, .42f, .8f];
    const double Fade = .45;

    sealed class Kind
    {
        public string As = "", From = "";
        public string[] Files = [], Wood = [];
        public float Gain = 1, Pitch;
        public double Gap, Duck, Next;
        public int Last = -1;
    }
    sealed class Detail { public required Kind Kind; public double From, To, Next; }
    sealed class ArenaSound
    {
        public string Id = "", Bed = "";
        public float BedGain = 1, MusicGain = 1;
        public bool Wood;
        public float[] Room = [];
        public string[] Tunes = [];
        public List<Detail> Details = [];
        public Dictionary<string, Kind> Cues = [];
    }
    sealed class Voice { public required AudioStreamPlayer Player; public double Since; public bool Table, Ends; public float Level; }
    /// <summary>A long stream that comes and goes slowly.</summary>
    sealed class Tape { public required AudioStreamPlayer Player; public float Gain = 1; public double Level, Want; }

    static Sound? _it;
    static readonly Dictionary<string, Kind> Kinds = [];
    static readonly Dictionary<string, ArenaSound> Arenas = [];
    /// <summary>Filled by a worker while the app starts, so the lock.</summary>
    static readonly Dictionary<string, AudioStream> Streams = [];
    static readonly System.Threading.Lock Held = new();

    readonly List<Voice> _voices = [];
    readonly List<Tape> _tapes = [];
    readonly List<(double At, string Name, float X, float Gain, float Pitch, bool Cue)> _later = [];
    ArenaSound? _arena;
    Tape? _bed, _tune;
    AudioStreamPlayer _drag = null!;
    AudioEffectPanner _dragSide = null!;
    AudioEffectReverb _room = null!;
    double _now, _tuneAt, _duckUntil, _dragUntil, _dragLevel, _dragWant, _tableLevel = 1, _ambienceLevel, _musicLevel;
    int _tuneNumber;
    bool _front = true, _asleep, _roomOn, _flat;
    Control? _pressed;
    readonly Random _dice = new();

    // ---------------------------------------------------------------- what others call

    /// <summary>
    /// Plays a sound now. <paramref name="x"/>: where on the table it happens, in table units from the middle; <paramref name="gain"/> 1 is as
    /// loud as meant; <paramref name="pitch"/> 1.1 a little higher; <paramref name="after"/> seconds later.
    /// </summary>
    public static void Play(string name, float x = 0, float gain = 1, float pitch = 1, double after = 0) => It?.Order(name, x, gain, pitch, after, false);

    /// <summary>A sound of the arena in use, such as "burst" in the Cinder Sanctum, at the volume of its ambience. Silent in arenas that don't have it.</summary>
    public static void Cue(string name, float x = 0, float gain = 1, double after = 0) => It?.Order(name, x, gain, 1, after, true);

    /// <summary>The table is on screen: this arena's ambience and music start or take over. <paramref name="flat"/>: the table without a place around it has the music only.</summary>
    public static void Enter(string arena, bool flat = false) => It?.Go(arena, flat);
    /// <summary>The table is gone: its ambience, music and card sounds fade.</summary>
    public static void Leave() { if (_it is { } s) { s.Go(null, false); s.LetGo(); } }

    /// <summary>A card is pushed over the cloth: call on every move with its place. It rubs as fast as it moves.</summary>
    public static void Drag(float x, float y) => It?.Rub(x, y);
    /// <summary>The card was let go.</summary>
    public static void Release() => _it?.LetGo();

    public static bool Has(string name) { ReadList(); return Kinds.ContainsKey(name); }
    /// <summary>Every name <see cref="Play"/> knows.</summary>
    public static IReadOnlyCollection<string> Names { get { ReadList(); return Kinds.Keys; } }
    /// <summary>Loads the sounds ahead. Play does it too, but then the first one comes late.</summary>
    public static void Start() => _ = It;

    // ---------------------------------------------------------------- start

    static Sound? It
    {
        get
        {
            if (_it is not null) return _it;
            if (App.It is not { } app || !app.IsInsideTree()) return null;
            app.AddChild(_it = new Sound { Name = "Sound", ProcessMode = ProcessModeEnum.Always });
            return _it;
        }
    }

    static void ReadList()
    {
        if (Kinds.Count > 0) return;
        var all = J.File(Folder + "sound.json");
        foreach (var (name, v) in all["sounds"].Pairs)
            Kinds[name] = Read(v, "", v["as"].Str);
        foreach (var (id, v) in all["arenas"].Pairs)
        {
            var home = $"places/{id}/";
            var a = Arenas[id] = new ArenaSound { Id = id, Bed = home + v["bed"].Str, BedGain = v["gain"].FOr(1), MusicGain = v["musicGain"].FOr(1), Wood = v["wood"].Bool, Room = v["room"].Floats, Tunes = v["music"].Strings.Select(m => "music/" + m).ToArray() };
            foreach (var d in v["details"]) a.Details.Add(new() { Kind = Read(d, home, "ambience"), From = d["every"][0].Num, To = d["every"][1].Num });
            foreach (var (name, c) in v["cues"].Pairs) a.Cues[name] = Read(c, home, "ambience");
        }
    }

    static Kind Read(J v, string home, string channel) => new()
    {
        As = channel, From = home, Files = Takes(v["files"].Strings, home), Wood = Takes(v["wood"].IsText ? [v["wood"].Str] : [], home),
        Gain = v["gain"].FOr(1), Pitch = v["pitch"].FOr(.03f), Gap = v["gap"].FOr(35) / 1000, Duck = v["duck"].Num
    };

    /// <summary>"cards/lift*4" stands for cards/lift1 to cards/lift4.</summary>
    static string[] Takes(List<string> names, string home) =>
        names.SelectMany(n => n.IndexOf('*') is var at and > 0 ? Enumerable.Range(1, int.Parse(n[(at + 1)..])).Select(i => home + n[..at] + i) : [home + n]).ToArray();

    static AudioStream? Stream(string file)
    {
        lock (Held) if (Streams.TryGetValue(file, out var had)) return had;
        return null;
    }

    /// <summary>Loads files on a worker; short ones stay in memory unpacked, so they start at once.</summary>
    static void Fetch(IEnumerable<string> files, Action? done = null)
    {
        var want = files.Where(f => Stream(f) is null).Distinct().ToList();
        if (want.Count == 0) { done?.Invoke(); return; }
        Task.Run(() =>
        {
            foreach (var f in want)
            {
                var path = Folder + f + (ResourceLoader.Exists(Folder + f + ".wav") ? ".wav" : ".ogg");
                if (!ResourceLoader.Exists(path) || ResourceLoader.Load<AudioStream>(path) is not { } s) { GD.PushWarning("no sound ", f); continue; }
                lock (Held) Streams[f] = s;
            }
            if (done is not null) Callable.From(done).CallDeferred();
        });
    }

    public override void _Ready()
    {
        ReadList();
        Buses();
        for (var i = 0; i < Voices; i++)
        {
            var p = new AudioStreamPlayer { MixTarget = AudioStreamPlayer.MixTargetEnum.Stereo };
            AddChild(p);
            _voices.Add(new() { Player = p });
        }
        AddChild(_drag = new AudioStreamPlayer { Bus = Hand });
        Fetch(Kinds.Values.SelectMany(k => k.Files.Concat(k.Wood)).Append("cards/friction"));
        Settings.Changed += Levels;
        Levels();
        (_ambienceLevel, _musicLevel) = (WantAmbience, WantMusic);
        Set(Ambience, _ambienceLevel); Set(Music, _musicLevel);
    }

    public override void _ExitTree() { Settings.Changed -= Levels; if (_it == this) _it = null; }

    // ---------------------------------------------------------------- buses

    /// <summary>Master (the player's volume, a limiter) takes Table (fades when the window is in the back) and the calls; Table takes Ambience, Music and Cards, which has the room's echo.</summary>
    void Buses()
    {
        if (AudioServer.GetBusIndex(Table) >= 0) { _room = (AudioEffectReverb)AudioServer.GetBusEffect(AudioServer.GetBusIndex(Cards), 0); _dragSide = (AudioEffectPanner)AudioServer.GetBusEffect(AudioServer.GetBusIndex(Hand), 0); return; }
        static int Add(string name, string to) { AudioServer.AddBus(); var i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, name); AudioServer.SetBusSend(i, to); return i; }
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -.8f, Release = .12f });
        Add(Table, "Master"); Add(Ambience, Table); Add(Music, Table);
        AudioServer.AddBusEffect(Add(Cards, Table), _room = new AudioEffectReverb { Dry = 1, Wet = 0, Hipass = .25f, PredelayMsec = 12, PredelayFeedback = 0 });
        AudioServer.SetBusEffectEnabled(AudioServer.GetBusIndex(Cards), 0, false);
        AudioServer.AddBusEffect(Add(Hand, Cards), _dragSide = new AudioEffectPanner());
        for (var i = 0; i < Sides.Length; i++) if (Sides[i] != 0) AudioServer.AddBusEffect(Add(Side(i), Cards), new AudioEffectPanner { Pan = Sides[i] });
    }

    static string Side(int i) => Sides[i] == 0 ? Cards : "Side" + i;
    static void Set(string bus, double level) => AudioServer.SetBusVolumeLinear(AudioServer.GetBusIndex(bus), (float)level);

    static double WantAmbience => Settings.Ambience * (Settings.Calm ? .16 : 1);
    double WantMusic => Settings.Music * (Settings.Calm ? .22 : 1) * (_now < _duckUntil ? .3 : 1);
    static bool Off => Settings.Mute || Settings.Volume <= 0;

    static double Channel(string name) => name switch
    {
        "interface" => Settings.Interface, "effects" => Settings.Effects, "combat" => Settings.Combat, "abilities" => Settings.Abilities, "ambience" => Settings.Ambience, _ => 1
    };

    /// <summary>The player's settings, at once.</summary>
    void Levels()
    {
        AudioServer.SetBusVolumeLinear(0, (float)Math.Clamp(Settings.Volume, 0, 1));
        AudioServer.SetBusMute(0, Off || _asleep);
        if (Off) { foreach (var v in _voices) v.Player.Stop(); _later.Clear(); LetGo(); }
        // Phones on their two lower levels do without the echo.
        var echo = _arena is { Room.Length: 3 } && Settings.Quality >= (App.Touch ? 2 : 1);
        if (echo) { _room.RoomSize = _arena!.Room[0]; _room.Damping = _arena.Room[1]; _room.Wet = _arena.Room[2]; }
        if (echo != _roomOn) AudioServer.SetBusEffectEnabled(AudioServer.GetBusIndex(Cards), 0, _roomOn = echo);
    }

    // ---------------------------------------------------------------- short sounds

    void Order(string name, float x, float gain, float pitch, double after, bool cue)
    {
        if (after > 0) { if (_later.Count < 200) _later.Add((_now + after, name, x, gain, pitch, cue)); return; }
        Kind? kind = null;
        if (cue) { if (_arena?.Cues.TryGetValue(name, out kind) != true || Settings.Calm || _flat) return; }
        else if (!Kinds.TryGetValue(name, out kind)) { if (OS.IsDebugBuild()) GD.PushWarning("no sound called ", name); return; }
        Sing(kind!, x, gain, pitch);
    }

    void Sing(Kind k, float x, float gain, float pitch)
    {
        var call = k.As == "call";
        if (Off || _asleep || !call && !_front) return;
        if (_now < k.Next) return;
        var level = k.Gain * gain * Channel(k.As);
        if (level <= .0005) return;
        var takes = _arena?.Wood == true && k.Wood.Length > 0 ? k.Wood : k.Files;
        // Never the same take twice in a row.
        var n = takes.Length < 2 ? 0 : (k.Last + 1 + _dice.Next(takes.Length - 1)) % takes.Length;
        if (Stream(takes[n]) is not { } stream) return;
        k.Last = n; k.Next = _now + k.Gap;
        if (k.Duck > 0) _duckUntil = _now + k.Duck;
        var voice = _voices.Find(v => !v.Player.Playing) ?? _voices.MinBy(v => v.Since)!;
        (voice.Since, voice.Table, voice.Ends, voice.Level) = (_now, !call && k.As != "interface", false, (float)level);
        var p = voice.Player;
        p.Stop();
        p.Stream = stream;
        p.Bus = call ? "Master" : k.As == "interface" ? Table : Side(Math.Clamp((int)Math.Round((Math.Clamp(x / 6, -.83f, .83f) + .83f) / .415f), 0, 4));
        p.VolumeLinear = (float)level;
        p.PitchScale = Math.Clamp(pitch * (1 + k.Pitch * (2 * _dice.NextSingle() - 1)), .25f, 4);
        p.Play();
    }

    // ---------------------------------------------------------------- a card pushed over the cloth

    Vector2 _dragAt;
    double _dragTime;
    void Rub(float x, float y)
    {
        if (Off || _asleep || !_front) return;
        var at = new Vector2(x, y);
        var t = Time.GetTicksUsec() / 1e6;
        if (!_drag.Playing)
        {
            if (Stream("cards/friction") is not { } s) return;
            if (s is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Disabled } w) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = (int)(w.GetLength() * w.MixRate) - 1; }
            _drag.Stream = s; _dragLevel = 0; _drag.VolumeLinear = 0;
            _drag.Play((float)(_dice.NextDouble() * 1.5));
            (_dragAt, _dragTime) = (at, t - .1);
        }
        var speed = Math.Clamp(at.DistanceTo(_dragAt) / Math.Max(.012, t - _dragTime) / 18, 0, 1);
        (_dragAt, _dragTime) = (at, t);
        _dragSide.Pan = Math.Clamp(x / 6, -.83f, .83f);
        _drag.PitchScale = (float)(.82 + .7 * speed);
        _dragWant = Math.Sqrt(speed) * .30 * Settings.Effects;
        _dragUntil = _now + .06;
    }
    void LetGo() { _dragWant = 0; _dragUntil = 0; }

    // ---------------------------------------------------------------- arenas

    void Go(string? id, bool flat)
    {
        if (id == _arena?.Id && flat == _flat) return;
        // What still rings belongs to the table that goes.
        if (_arena is not null) foreach (var v in _voices) v.Ends |= v.Table && v.Player.Playing;
        _later.Clear();
        _flat = flat;
        _arena = id is null ? null : Arenas.GetValueOrDefault(id);
        Drop(ref _bed); Drop(ref _tune);
        Levels();
        if (_arena is not { } a) return;
        foreach (var d in a.Details) d.Next = _now + 2 + _dice.NextDouble() * d.To;
        _tuneNumber = _dice.Next(Math.Max(1, a.Tunes.Length));
        _tuneAt = _now + 2.5;
        Fetch([a.Bed, .. a.Tunes, .. a.Details.SelectMany(d => d.Kind.Files), .. a.Cues.Values.SelectMany(c => c.Files)], () => Forget(a));
    }

    /// <summary>Long streams of arenas nobody is in are let go: they are a few megabytes each.</summary>
    void Forget(ArenaSound now)
    {
        if (!IsInstanceValid(this) || _arena != now) return;
        HashSet<string> keep = [now.Bed, .. now.Tunes, .. now.Details.SelectMany(d => d.Kind.Files), .. now.Cues.Values.SelectMany(c => c.Files)];
        lock (Held) foreach (var f in Streams.Keys.Where(f => (f.StartsWith("places/") || f.StartsWith("music/")) && !keep.Contains(f)).ToList()) Streams.Remove(f);
    }

    Tape? Reel(string file, string bus, float gain, bool round, double from = 0)
    {
        if (Stream(file) is not { } s) return null;
        if (s is AudioStreamOggVorbis o) o.Loop = round;
        var t = new Tape { Player = new AudioStreamPlayer { Stream = s, Bus = bus, VolumeLinear = 0 }, Gain = gain, Want = 1 };
        AddChild(t.Player);
        t.Player.Play((float)from);
        _tapes.Add(t);
        return t;
    }
    static void Drop(ref Tape? t) { if (t is not null) t.Want = 0; t = null; }

    void Around()
    {
        if (_arena is not { } a) return;
        var hears = !Off && _front && !_asleep;
        // The bed runs only while somebody could hear it.
        if (hears && Settings.Ambience > 0 && !_flat) _bed ??= Reel(a.Bed, Ambience, a.BedGain, true, _dice.NextDouble() * 40);
        else if (Settings.Ambience <= 0 || Off) Drop(ref _bed);
        if (hears && Settings.Ambience > 0 && !Settings.Calm && !_flat)
            foreach (var d in a.Details)
            {
                if (_now < d.Next) continue;
                d.Next = _now + d.From + _dice.NextDouble() * (d.To - d.From);
                Sing(d.Kind, (2 * _dice.NextSingle() - 1) * 5, .7f + .3f * _dice.NextSingle(), 1);
            }
        if (_tune is { } t && !t.Player.Playing && !t.Player.StreamPaused) { _tapes.Remove(t); t.Player.QueueFree(); _tune = null; _tuneAt = _now + 9 + 12 * _dice.NextDouble(); }
        if (Settings.Music <= 0 || Off) { if (_tune is not null) { Drop(ref _tune); _tuneAt = _now + 1; } }
        else if (hears && _tune is null && _now >= _tuneAt && a.Tunes.Length > 0 && (_tune = Reel(a.Tunes[_tuneNumber % a.Tunes.Length], Music, a.MusicGain, false)) is not null) _tuneNumber++;
    }

    // ---------------------------------------------------------------- each frame

    static double Toward(double from, double to, double delta, double seconds) => Math.Abs(to - from) < .002 ? to : to + (from - to) * Math.Exp(-delta / seconds);

    public override void _Process(double delta)
    {
        delta = Math.Min(delta, .25);
        _now += delta;
        for (var i = _later.Count - 1; i >= 0; i--)
            if (_later[i].At <= _now) { var o = _later[i]; _later.RemoveAt(i); Order(o.Name, o.X, o.Gain, o.Pitch, 0, o.Cue); }
        Around();
        foreach (var v in _voices)
        {
            if (!v.Ends) continue;
            v.Player.VolumeLinear = v.Level *= (float)Math.Exp(-delta / .12);
            if (v.Level < .001f) { v.Player.Stop(); v.Ends = false; }
        }
        for (var i = _tapes.Count - 1; i >= 0; i--)
        {
            var t = _tapes[i];
            if (t.Level == t.Want && t.Want > 0) continue;
            t.Level = Toward(t.Level, t.Want, delta, Fade);
            t.Player.VolumeLinear = (float)(t.Level * t.Gain);
            if (t.Want == 0 && t.Level == 0) { t.Player.QueueFree(); _tapes.RemoveAt(i); }
        }
        if (_ambienceLevel != WantAmbience) Set(Ambience, _ambienceLevel = Toward(_ambienceLevel, WantAmbience, delta, .2));
        if (_musicLevel != WantMusic) Set(Music, _musicLevel = Toward(_musicLevel, WantMusic, delta, .25));
        var table = _front ? 1 : 0;
        if (_tableLevel != table)
        {
            Set(Table, _tableLevel = Toward(_tableLevel, table, delta, .08));
            if (_tableLevel == 0) Hold(true);
        }
        if (_drag.Playing)
        {
            if (_now > _dragUntil) _dragWant = 0;
            _drag.VolumeLinear = (float)(_dragLevel = Toward(_dragLevel, _dragWant, delta, .03));
            if (_dragLevel == 0 && _dragWant == 0 && _now > _dragUntil + .4) _drag.Stop();
        }
    }

    /// <summary>Buttons over the table answer with a soft press, like today's. The menus stay quiet.</summary>
    public override void _Input(InputEvent e)
    {
        if (_arena is null || e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } m) return;
        var on = GetViewport().GuiGetHoveredControl();
        if (m.Pressed) _pressed = on;
        else if (on is BaseButton { Disabled: false } && on == _pressed) Play("press");
    }

    // ---------------------------------------------------------------- the window goes to the back, the phone to another app

    void Hold(bool on) { foreach (var t in _tapes) t.Player.StreamPaused = on; }

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationApplicationFocusOut: _front = false; LetGo(); break;
            case NotificationApplicationFocusIn: _front = true; if (!_asleep) Hold(false); break;
            // No frame may follow, so all at once.
            case NotificationApplicationPaused:
                _asleep = true;
                AudioServer.SetBusMute(0, true);
                foreach (var v in _voices) v.Player.Stop();
                _drag?.Stop();
                _later.Clear();
                Hold(true);
                break;
            case NotificationApplicationResumed: _asleep = false; _front = true; Hold(false); Levels(); break;
        }
    }
}
