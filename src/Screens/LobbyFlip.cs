using Godot;

namespace Omnigrave.Screens;

/// <summary>The coin flip before the first game. The server flips and tells everyone once; it lies over whatever screen is open, so it goes on while the lobby makes room for the table.</summary>
public partial class CoinFlip : ColorRect
{
    /// <summary>Seconds the coin is in the air, and the result can be read.</summary>
    const double Air = 1.5, Read = 1.7;
    static CoinFlip? _now;
    readonly J _flip;
    readonly bool _asks;
    double _time;
    bool _landed, _answered;
    Label _said = null!;
    Label[] _names = [];
    Control _pick = null!;
    Coin _coin = null!;

    public static void Start() { Play.Got += (type, body) => { if (type == "room.flip") Show(body); }; Rooms.Changed += Saw; Rooms.Changed += _ => Near(); Settings.Changed += Near; }

    /// <summary>In a lobby the arena is made ready, so that it stands when the coin lands.</summary>
    static void Near()
    {
        if (!Rooms.Sitting.None) { if (Route.Now is not Duel.DuelScreen) Arenas.ArenaView.Prepare(Settings.Arena, Settings.Mini, Settings.Quality); }
        else App.It.GetTree().CreateTimer(3).Timeout += () => { if (Rooms.Sitting.None && Route.Now is not Duel.DuelScreen) Arenas.ArenaView.Forget(); };
    }

    /// <summary>`body`: roomId, winner, names, picks and you, as room.flip has them.</summary>
    static void Show(J body) { Close(); _until = long.MaxValue; App.It.AddChild(_now = new(body, body["picks"].Bool && !body["you"].None && body["you"].Int == body["winner"].Int)); }
    /// <summary>The coin lies over the duel: the table waits with its news.</summary>
    public static bool Open => _now is not null && IsInstanceValid(_now) && !_now.IsQueuedForDeletion();
    /// <summary>A coin is up or came down in the last seconds.</summary>
    public static bool Flying => Environment.TickCount64 < _until;
    static long _until;
    static void Close() { _until = Environment.TickCount64 + 6000; if (IsInstanceValid(_now)) _now!.QueueFree(); _now = null; }

    /// <summary>The choice is open until the server has it: it comes back with the lobby, and goes when someone else took it or left.</summary>
    static void Saw(J room)
    {
        var waits = room["phase"].Str == "waiting" && !room["chooser"].None;
        var mine = waits && room["seats"].Any(s => s["seat"].Int == room["chooser"].Int && s["playerId"].Str == Rooms.Me);
        if (_now is { } now && IsInstanceValid(now) && now._flip["roomId"].Str == room["roomId"].Str) { if (now._asks && now._landed && !waits) Close(); }
        else if (mine) Show(J.Of(new Body { ["roomId"] = room["roomId"].Str, ["winner"] = room["chooser"].Int, ["you"] = room["chooser"].Int, ["picks"] = true, ["names"] = room["seats"].Select(s => s["name"].Str).ToList(), ["done"] = true }));
    }

    public CoinFlip() { }
    CoinFlip(J flip, bool asks) { (_flip, _asks) = (flip, asks); this.Fill(); Color = new(.02f, .027f, .04f, .72f); MouseFilter = MouseFilterEnum.Stop; }

    public override void _Ready()
    {
        var names = _flip["names"].Strings;
        _names = [.. names.Take(2).Select(n => Ui.Lines(n, null, 15, 600).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; }))];
        while (_names.Length < 2) _names = [.. _names, Ui.Text("")];
        _coin = new(names.ElementAtOrDefault(0) ?? "", names.ElementAtOrDefault(1) ?? "", _flip["winner"].Int);
        _said = Ui.Text("", null, 17, 600).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center).High(26);
        _pick = Ui.Row(8, Ui.Button("Go Second", () => Answer(false), size: Step.Large).Grow(), Ui.Button("Go First", () => Answer(true), primary: true, size: Step.Large).Grow().Named("First"));
        _pick.Modulate = Colors.Transparent;
        _pick.Visible = _asks;
        var body = Ui.Pad(Ui.Col(12, Ui.Row(12, _names[0].Grow(), _coin, _names[1].Grow()).High(150), _said, _pick), 20, 8, 20, 18);
        AddChild(App.Within(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.With(Ui.Panel("Coin Flip", body).Wide(Math.Min(400, App.Clear.Size.X - 16)).Middle())));
        if (_flip["done"].Bool || !Settings.Motion || Settings.Calm) _time = Air;
        Turn();
    }

    public override void _Process(double delta)
    {
        // A slow frame holds the coin up; it doesn't skip its flight.
        _time += Math.Min(delta, .05);
        Turn();
        if (_landed && !_asks && _time > Air + Read) Close();
    }

    void Turn()
    {
        _coin.At = (float)Math.Min(1, _time / Air);
        _coin.QueueRedraw();
        if (_landed || _time < Air) return;
        _landed = true;
        var (winner, you, picks) = (_flip["winner"].Int, !_flip["you"].None && _flip["you"].Int == _flip["winner"].Int, _flip["picks"].Bool);
        var name = _flip["names"][winner].Str;
        _said.Text = picks ? $"{(you ? "You" : name)} won the coin flip" : you ? "You go first" : $"{name} goes first";
        _names[winner].AddThemeColorOverride("font_color", Look.Gold);
        _names[1 - winner].Modulate = new(1, 1, 1, .45f);
        _pick.Modulate = Colors.White;
        if (_asks && !App.Touch) (_pick.FindChild("First", true, false) as Button)?.GrabFocus();
    }

    async void Answer(bool first)
    {
        if (!_landed || _answered) return;
        _answered = true;
        try { await Play.Ask("room.first", new Body { ["roomId"] = _flip["roomId"].Str, ["goFirst"] = first }); if (_now == this) Close(); }
        catch (ApiError e) { _answered = false; App.Say(e.Message, true); }
    }

    /// <summary>The result is read: a press goes on at once.</summary>
    public override void _GuiInput(InputEvent e) { if (_landed && !_asks && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) Close(); }

    /// <summary>A coin that spins as it flies: the first player's letter in gold, the other's in silver.</summary>
    partial class Coin : Control
    {
        public float At;
        readonly string _a, _b;
        readonly int _winner;
        public Coin() : this("", "", 0) { }
        public Coin(string a, string b, int winner) { (_a, _b, _winner) = (a, b, winner); CustomMinimumSize = new(96, 96); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; }

        public override void _Draw()
        {
            var ease = 1 - Mathf.Pow(1 - At, 2.4f);
            var turn = ease * (Mathf.Tau * 5 + _winner * Mathf.Pi);
            var up = Mathf.Sin(Mathf.Pi * At);
            var wide = Mathf.Cos(turn);
            var front = wide >= 0;
            var size = 1 + .14f * up;
            var mid = Size / 2 - new Vector2(0, 36 * up);
            DrawSetTransform(Size / 2 + new Vector2(0, 50), 0, new(1 - .35f * up, .16f));
            DrawCircle(Vector2.Zero, 40, Colors.Black.A(.32f * (1 - .5f * up)), true, -1, true);
            var edge = front ? Look.Gold.Darkened(.42f) : new Color("5c6a7c");
            var thick = Mathf.Sqrt(1 - wide * wide) * 5 * size;
            DrawSetTransform(mid + new Vector2(front ? thick : -thick, 0), 0, new(Math.Max(.02f, Math.Abs(wide)) * size, size));
            DrawCircle(Vector2.Zero, 48, edge, true, -1, true);
            DrawSetTransform(mid, 0, new(Math.Max(.02f, Math.Abs(wide)) * size, size));
            var (rim, line, face, light) = front ? (Look.Gold.Darkened(.22f), Look.Gold.Lightened(.3f), Look.Gold, Look.Gold.Lightened(.45f)) : (new Color("7e8c9e"), new Color("dfe6ee"), new Color("a9b6c6"), Colors.White);
            DrawCircle(Vector2.Zero, 48, rim, true, -1, true);
            DrawCircle(Vector2.Zero, 43, line, true, -1, true);
            for (var i = 0; i <= 14; i++) { var k = i / 14f; DrawCircle(new Vector2(-12, -18) * k * .8f, 41 * (1 - k * .8f), face.Lerp(light, k * k), true, -1, true); }
            var name = front ? _a : _b;
            if (name == "" || Math.Abs(wide) < .08f) return;
            var font = Look.Display(700);
            var text = name[..1].ToUpperInvariant();
            var box = font.GetStringSize(text, HorizontalAlignment.Left, -1, 40);
            DrawString(font, new(-box.X / 2, font.GetAscent(40) / 2 - font.GetDescent(40) / 2 + 1), text, HorizontalAlignment.Left, -1, 40, front ? Look.OnGold : new Color("10151d"));
        }
    }
}
