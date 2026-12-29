using System.Globalization;
using Godot;

namespace Omnigrave.Screens;

/// <summary>Parts that Settings, Profile and Replays share.</summary>
static class PageParts
{
    /// <summary>The room a screen has, without what notches cover.</summary>
    public static Vector2 Room { get { var (l, t, r, b) = App.Safe; return App.It.Size - new Vector2(l + r, t + b); } }
    public static bool Narrow => Room.X <= 740;
    /// <summary>A phone held sideways: little height.</summary>
    public static bool Low => Room.Y < 500;
    public static float Side => Room.X <= 800 ? 12 : 20;

    /// <summary>The name of a page, large, over the picture. Things for its right end follow.</summary>
    public static Control Heading(string text, params Node?[] right)
    {
        var title = Ui.Title(text, Low ? 22 : Narrow ? 28 : 34);
        title.AddThemeColorOverride("font_shadow_color", Look.Bg0.A(.45f));
        title.AddThemeConstantOverride("shadow_offset_x", 0);
        title.AddThemeConstantOverride("shadow_offset_y", 2);
        title.AddThemeConstantOverride("shadow_outline_size", 4);
        return Ui.Flow(8, title.Do(t => t.Grow())).With(right).Do(f => { f.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; });
    }

    /// <summary>A name and its value with a line above, as Settings lists them.</summary>
    public static Control Lined(params Control[] rows)
    {
        var col = Ui.Col(0);
        foreach (var r in rows)
        {
            if (col.GetChildCount() > 0) col.AddChild(Ui.Line());
            col.AddChild(Ui.Pad(r, 0, 11));
        }
        return col;
    }

    /// <summary>What went wrong, and a way to try again.</summary>
    public static Control Failed(string text, Action again) => Ui.Pad(Ui.Row(12, Ui.Lines(text, Look.Red2), Ui.Button("Try Again", again, size: Step.Small)), 16, 14);
    public static Control Loading() => Ui.Pad(Ui.Text("Loading", Look.Dim), 16, 14);
    public static Control Nothing(string text) => Ui.Pad(Ui.Text(text, Look.Dim), 16, 14);

    /// <summary>A text field of several lines. `max` letters fit.</summary>
    public static TextEdit Area(string text, int lines, int max, Action<string>? changed = null)
    {
        var e = new TextEdit { Text = text, WrapMode = TextEdit.LineWrappingMode.Boundary, CustomMinimumSize = new(80, lines * Look.Px(20) + 18), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ContextMenuEnabled = true, ScrollSmooth = true };
        e.TextChanged += () =>
        {
            if (e.Text.Length > max)
            {
                var (line, at) = (e.GetCaretLine(), e.GetCaretColumn());
                var cut = max;
                if (char.IsHighSurrogate(e.Text[cut - 1])) cut--;
                e.Text = e.Text[..cut];
                e.SetCaretLine(Math.Min(line, e.GetLineCount() - 1)); e.SetCaretColumn(at);
            }
            changed?.Invoke(e.Text);
        };
        // Tab goes on to the next field.
        e.GuiInput += k => { if (k is InputEventKey { Pressed: true, Keycode: Key.Tab } t) { (t.ShiftPressed ? e.FindPrevValidFocus() : e.FindNextValidFocus())?.GrabFocus(); e.AcceptEvent(); } };
        return e;
    }

    /// <summary>A password: hidden until the eye is pressed.</summary>
    public static LineEdit Secret(string placeholder = "")
    {
        var e = Ui.Input(placeholder, secret: true);
        e.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Password;
        foreach (var state in new[] { "normal", "focus" }) { var b = (StyleBox)Look.Sheet.GetStylebox(state, "LineEdit").Duplicate(); b.ContentMarginRight = 40; e.AddThemeStyleboxOverride(state, b); }
        Button eye = null!;
        eye = Ui.IconButton("eye", "Show Password", () => { e.Secret = !e.Secret; eye.Icon = Look.Icon(e.Secret ? "eye" : "hide", 16); eye.TooltipText = eye.AccessibilityName = e.Secret ? "Show Password" : "Hide Password"; }, kind: "Ghost");
        eye.FocusMode = Control.FocusModeEnum.None;
        e.AddChild(eye);
        eye.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        eye.OffsetLeft = -36; eye.OffsetRight = -1; eye.OffsetTop = 1; eye.OffsetBottom = -1;
        return e;
    }

    /// <summary>Builds a screen again when its room changes so much that it is laid out in another way.</summary>
    public static void Refit(Screen s, Func<object> shape)
    {
        var was = shape();
        void Look_()
        {
            if (shape().Equals(was)) return;
            was = shape();
            Callable.From(() => { if (GodotObject.IsInstanceValid(s) && s.IsInsideTree() && Route.Now == s) { s.Clear(); s.Build(); } }).CallDeferred();
        }
        s.Resized += Look_;
    }

    /// <summary>Scrolls downwards. When a phone's keyboard comes up, the field in use stays in sight.</summary>
    public static ScrollContainer Page(Control inside)
    {
        var room = new PageKeyboard();
        var s = Ui.Scroll(Ui.Col(0, inside.Grow(), room));
        s.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        s.FollowFocus = true;
        room.Of = s;
        return s;
    }
}

/// <summary>As high as a phone's keyboard covers of the page above it.</summary>
partial class PageKeyboard : Control
{
    public ScrollContainer? Of;
    float _last;
    public PageKeyboard() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Ready() => SetProcess(DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard));
    public override void _Process(double delta)
    {
        if (Of is null || !IsInstanceValid(Of)) return;
        var top = App.It.Size.Y - DisplayServer.VirtualKeyboardGetHeight() / App.Scale;
        var need = Math.Max(0, Of.GetGlobalRect().End.Y - top);
        if (DisplayServer.VirtualKeyboardGetHeight() == 0) need = 0;
        if (Mathf.IsEqualApprox(need, _last)) return;
        _last = need;
        CustomMinimumSize = new(0, need);
        if (need > 0) Callable.From(Show_).CallDeferred();
    }
    void Show_()
    {
        if (GetViewport().GuiGetFocusOwner() is not { } f || Of is null || !Of.IsAncestorOf(f)) return;
        var low = f.GetGlobalRect().End.Y + 16 - (Of.GetGlobalRect().End.Y - _last);
        if (low > 0) Of.ScrollVertical += (int)low;
    }
}

/// <summary>One child, no wider than <see cref="Most"/>, in the middle.</summary>
partial class PageColumn : Container
{
    public float Most = 1200;
    public PageColumn() { }
    public PageColumn(float most, Control inside) { Most = most; SizeFlagsHorizontal = SizeFlags.ExpandFill; SizeFlagsVertical = inside.SizeFlagsVertical; MouseFilter = MouseFilterEnum.Pass; AddChild(inside); }
    public override Vector2 _GetMinimumSize() => GetChildCount() > 0 && GetChild(0) is Control c ? c.GetCombinedMinimumSize() : default;
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren || GetChildCount() == 0 || GetChild(0) is not Control c) return;
        var w = Math.Min(Size.X, Most);
        FitChildInRect(c, new(Mathf.Floor((Size.X - w) / 2), 0, w, Size.Y));
    }
}

/// <summary>As many equal columns as fit when none is narrower than `least`.</summary>
partial class PageTiles : Container
{
    readonly float _least = 160, _gap = 8;
    readonly bool _even, _fill;
    /// <summary>The gap between rows, when it is another than between columns.</summary>
    public float Rows { get; set; } = -1;
    float Down => Rows < 0 ? _gap : Rows;
    public PageTiles() { }
    /// <summary>`even` makes all of a row as high as its highest; `fill` lets few children take the whole width.</summary>
    public PageTiles(float least, float gap, bool even = true, bool fill = false) { _least = least; _gap = gap; _even = even; _fill = fill; MouseFilter = MouseFilterEnum.Pass; SizeFlagsHorizontal = SizeFlags.ExpandFill; Resized += UpdateMinimumSize; }

    List<Control> Shown => GetChildren().OfType<Control>().Where(c => c.Visible).ToList();
    (int Count, float Wide) Columns(int children)
    {
        var n = Math.Max(1, (int)((Size.X + _gap) / (_least + _gap)));
        if (_fill) n = Math.Min(n, Math.Max(1, children));
        return (n, Mathf.Floor((Size.X - (n - 1) * _gap) / n));
    }
    public override Vector2 _GetMinimumSize()
    {
        var all = Shown;
        var (n, _) = Columns(all.Count);
        float high = 0;
        for (var i = 0; i < all.Count; i += n) high += all.Skip(i).Take(n).Max(c => c.GetCombinedMinimumSize().Y) + (i > 0 ? Down : 0);
        return new(0, high);
    }
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        var all = Shown;
        var (n, wide) = Columns(all.Count);
        float y = 0;
        for (var i = 0; i < all.Count; i += n)
        {
            var row = all.Skip(i).Take(n).ToList();
            var high = row.Max(c => c.GetCombinedMinimumSize().Y);
            for (var k = 0; k < row.Count; k++) FitChildInRect(row[k], new(k * (wide + _gap), y, wide, _even ? high : row[k].GetCombinedMinimumSize().Y));
            y += high + Down;
        }
    }
}

/// <summary>How numbers and dates of duels are written everywhere.</summary>
public static class DuelText
{
    static readonly CultureInfo En = CultureInfo.InvariantCulture;
    /// <summary>12/24/2026</summary>
    public static string Day(J time) => time.Time is { } t ? t.ToLocalTime().ToString("M/d/yyyy", En) : "";
    /// <summary>Dec 24, with the year when it is not this one.</summary>
    public static string ShortDay(J time) => time.Time is { } t ? ShortDay(t.ToLocalTime().DateTime) : "";
    public static string ShortDay(DateTime t) => t.ToString(t.Year == DateTime.Now.Year ? "MMM d" : "MMM d, yyyy", En);
    public static string Minutes(int seconds) => seconds > 0 ? $"{Math.Max(1, (int)Math.Round(seconds / 60.0, MidpointRounding.AwayFromZero))} min" : "–";
    public static int Total(J t) => t["wins"].Int + t["losses"].Int + t["draws"].Int;
    public static string Score(J t) => Score(t["wins"].Int, t["losses"].Int, t["draws"].Int);
    public static string Score(int wins, int losses, int draws) => $"{wins}-{losses}" + (draws > 0 ? $"-{draws}" : "");
    public static string Rate(int wins, int losses) => wins + losses > 0 ? $"{(int)Math.Round(100.0 * wins / (wins + losses), MidpointRounding.AwayFromZero)}%" : "–";
    public static string Rate(J t) => Rate(t["wins"].Int, t["losses"].Int);
    public static string Opponent(J duel) => duel["vsBot"].Bool && !duel["opponent"].Str.StartsWith("Bot") ? "Bot · " + duel["opponent"].Str : duel["opponent"].Str;
    public static string Game(string id) => Session.Game(id)["name"].Or(id);
    /// <summary>W, L or D in its colour.</summary>
    public static Label Result(J duel, float wide = 16)
    {
        var (mark, ink) = duel["result"].Str switch { "win" => ("W", Look.Green), "loss" => ("L", Look.Red2), _ => ("D", Look.Muted) };
        return Ui.Text(mark, ink, 13, 800).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.CustomMinimumSize = new(wide, 0); });
    }
}

/// <summary>Fields and their button. What the server refuses stands beside the field it is about.</summary>
public partial class PageForm : VBoxContainer
{
    public sealed record Line(string Name, string Label, bool Secret = false, string Value = "", string Hint = "", bool Email = false, bool Code = false, int Max = 0);

    // By the start of the refusal's code.
    static readonly Dictionary<string, string[]> About = new() { ["name"] = ["name"], ["email"] = ["email"], ["password"] = ["current", "password", "next"], ["code"] = ["code", "value"] };

    readonly List<(Line Line, LineEdit Edit, Label Bad)> _lines = [];
    readonly Label _bad = Ui.Lines("", Look.Red2), _done = Ui.Lines("", Look.Green);
    readonly Button _go = null!;
    readonly Func<Dictionary<string, string>, Task<string?>> _send = null!;
    bool _busy;

    public PageForm() { }
    /// <summary>`send` gets the values by name and returns what to say when it went well, or null.</summary>
    public PageForm(string button, IEnumerable<Line?> lines, Func<Dictionary<string, string>, Task<string?>> send, bool main = false)
    {
        _send = send;
        AddThemeConstantOverride("separation", 12);
        foreach (var l in lines)
        {
            if (l is null) continue;
            var edit = l.Secret ? PageParts.Secret(l.Hint) : Ui.Input(l.Hint, l.Value);
            edit.CustomMinimumSize = new(80, 40);
            edit.MaxLength = l.Max;
            if (l.Email) edit.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.EmailAddress;
            if (l.Code) edit.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Default;
            edit.AccessibilityName = l.Label;
            var bad = Ui.Lines("", Look.Red2).Do(b => b.Visible = false);
            edit.TextSubmitted += _ => Next(edit);
            edit.TextChanged += _ => bad.Visible = false;
            _lines.Add((l, edit, bad));
            AddChild(Ui.Col(6, Ui.Caps(l.Label), edit, bad));
        }
        _bad.Visible = _done.Visible = false;
        AddChild(_go = Ui.Button(button, () => Send(), primary: main, size: Step.Large).Do(b => { b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; b.CustomMinimumSize = new(140, b.CustomMinimumSize.Y); }));
        AddChild(_bad); AddChild(_done);
    }

    /// <summary>The first field, to start typing in.</summary>
    public LineEdit? First => _lines.Count > 0 ? _lines[0].Edit : null;

    void Next(LineEdit from)
    {
        var at = _lines.FindIndex(l => l.Edit == from);
        var empty = _lines.Skip(at + 1).FirstOrDefault(l => l.Edit.Text == "");
        if (empty.Edit is not null) empty.Edit.GrabFocus(); else Send();
    }

    void Wrong(int at, string text) { _lines[at].Bad.Text = text; _lines[at].Bad.Visible = true; _lines[at].Edit.GrabFocus(); }

    async void Send()
    {
        if (_busy) return;
        _bad.Visible = _done.Visible = false;
        foreach (var l in _lines) l.Bad.Visible = false;
        for (var i = 0; i < _lines.Count; i++)
        {
            var text = _lines[i].Edit.Text;
            if (text.Trim() == "") { Wrong(i, _lines[i].Line.Label + " is empty."); return; }
            if (_lines[i].Line.Email && !(text.Trim().IndexOf('@') is > 0 and var a && a < text.Trim().Length - 1)) { Wrong(i, "That is not an email address."); return; }
        }
        _busy = _go.Disabled = true;
        try
        {
            var said = await _send(_lines.ToDictionary(l => l.Line.Name, l => l.Line.Secret ? l.Edit.Text : l.Edit.Text.Trim()));
            if (!IsInstanceValid(this)) return;
            foreach (var l in _lines) if (l.Line.Secret || l.Line.Code) l.Edit.Text = "";
            _done.Text = said ?? "";
            _done.Visible = !string.IsNullOrEmpty(said);
        }
        catch (ApiError e)
        {
            if (!IsInstanceValid(this)) return;
            var names = e.Code.StartsWith("password_short") || e.Code.StartsWith("password_long") ? ["next", "password"] : About.GetValueOrDefault(e.Code.Split('_')[0], []);
            var at = names.Select(n => _lines.FindIndex(l => l.Line.Name == n)).FirstOrDefault(i => i >= 0, -1);
            if (at >= 0) Wrong(at, e.Message); else { _bad.Text = e.Message; _bad.Visible = true; }
        }
        _busy = _go.Disabled = false;
    }
}

/// <summary>Fills in the pictures of a long list only once their rows come near the part that shows.</summary>
partial class PageLazy : Node
{
    readonly ScrollContainer _in = null!;
    readonly List<(Control Row, Action Show)> _left = [];
    public PageLazy() { }
    public PageLazy(ScrollContainer s) { _in = s; s.AddChild(this, false, InternalMode.Back); }
    public void Add(Control row, Action show) { _left.Add((row, show)); SetProcess(true); }
    public override void _Process(double delta)
    {
        if (!_in.IsVisibleInTree()) return;
        var near = _in.GetGlobalRect().Grow(300);
        for (var i = _left.Count - 1; i >= 0; i--)
        {
            var (row, show) = _left[i];
            if (!IsInstanceValid(row)) { _left.RemoveAt(i); continue; }
            if (row.Size.X <= 0 || !near.Intersects(row.GetGlobalRect())) continue;
            _left.RemoveAt(i);
            show();
        }
        if (_left.Count == 0) SetProcess(false);
    }
}
