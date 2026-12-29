using Godot;

namespace Omnigrave;

/// <summary>What a phone or tablet does to the app: a keyboard comes up, a notch and a home bar cover edges, another app comes to the front.</summary>
public partial class App
{
    // ---- edges ----
    /// <summary>For trying: "L,T,R,B" in points, as if the device had such edges.</summary>
    public static (float L, float T, float R, float B)? SafeTry { get; set; } = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--safe=")) is { } said
        && said[7..].Split(',') is { Length: 4 } n ? (float.Parse(n[0]), float.Parse(n[1]), float.Parse(n[2]), float.Parse(n[3])) : null;

    /// <summary>What notches and the home bar cover, in points: left, top, right, bottom.</summary>
    public static (float L, float T, float R, float B) Safe
    {
        get
        {
            if (SafeTry is { } tried) return tried;
            if (!OS.HasFeature("mobile")) return default;
            var all = DisplayServer.WindowGetSize();
            var r = DisplayServer.GetDisplaySafeArea();
            // In half of an iPad's screen the window is smaller than the screen that the area is told of.
            return (Math.Max(0, r.Position.X / Scale), Math.Max(0, r.Position.Y / Scale), Math.Max(0, (all.X - r.End.X) / Scale), Math.Max(0, (all.Y - r.End.Y) / Scale));
        }
    }
    /// <summary>The part of the window that nothing covers.</summary>
    public static Rect2 Clear { get { var (l, t, r, b) = Safe; return new(l, t, It.Size.X - l - r, It.Size.Y - t - b); } }

    /// <summary>A box over the whole window that keeps what is in it clear of the edges, also after a turn.</summary>
    public static MarginContainer Within(Control inside)
    {
        var box = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }.Fill();
        void Fit()
        {
            var (l, t, r, b) = Safe;
            foreach (var (side, by) in new[] { ("left", l), ("top", t), ("right", r), ("bottom", b) }) box.AddThemeConstantOverride("margin_" + side, (int)by);
        }
        Fit();
        box.TreeEntered += () => It.Resized += Fit;
        box.TreeExiting += () => It.Resized -= Fit;
        return box.With(inside);
    }

    // ---- the keyboard ----
    /// <summary>For trying: a keyboard this high, in points.</summary>
    public static float? KeyboardTry { get; set; }
    static readonly bool HasKeyboard = DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard);
    /// <summary>How much of the window's foot the keyboard on the screen covers, in points.</summary>
    public static float Keyboard => KeyboardTry ?? (HasKeyboard ? DisplayServer.VirtualKeyboardGetHeight() / Scale : 0);
    /// <summary>How far the whole app stands higher at the moment, so that the field in use shows above the keyboard.</summary>
    public static float Lift { get; private set; }

    /// <summary>The text field that is written in.</summary>
    Control? Typing => GetViewport().GuiGetFocusOwner() is { } c && c is LineEdit or TextEdit ? GetViewport().GuiGetFocusOwner() : null;

    bool _finger;
    Vector2 _fingerAt;
    double _idle;
    Control? _last, _edits;
    double _held;

    void Device(double delta)
    {
        var keys = Keyboard;
        if (_finger && Touch && (_held += delta) > .5 && _held - delta <= .5 && GetViewport().GuiGetHoveredControl() is { } on && (on is LineEdit { Editable: true } or TextEdit { Editable: true })) Edit(on);
        if (keys == 0 && Lift == 0) return;
        var field = Typing is { } f && IsAncestorOf(f) ? f : null;
        // The field is gone with its window, but iOS has not heard of it.
        _idle = keys > 0 && field is null ? _idle + delta : 0;
        if (_idle > .4 && HasKeyboard) { _idle = -2; DisplayServer.VirtualKeyboardHide(); }
        // Nothing moves away under a finger: the button it lies on would miss its press.
        if (_finger) return;
        // A field that got its turn by itself may be scrolled out of sight.
        if (field != _last) { _last = field; for (var c = field?.GetParent(); c is not null && c != this; c = c.GetParent()) if (c is ScrollContainer s) s.EnsureControlVisible(field); }
        var want = keys > 0 && field is not null ? Needed(field, Size.Y - keys) : 0;
        Lift = Math.Abs(want - Lift) < .75f ? want : Mathf.Lerp(Lift, want, 1 - (float)Math.Exp(-delta * 18));
        OffsetTop = OffsetBottom = -Lift;
        // Messages stay where they are.
        _said.OffsetTop = Safe.T + Shell.Bar + 8 + Lift;
    }

    /// <summary>How far up `field` has to go to stand above `line`: with the buttons under it where the whole panel has room, else alone.</summary>
    static float Needed(Control field, float line)
    {
        var top = field.GetGlobalRect().Position.Y + Lift;
        var end = top + field.Size.Y;
        var head = Safe.T + 8;
        var low = end + 12;
        for (var c = field.GetParentControl(); c is not null && c != It; c = c.GetParentControl())
        {
            if (c is not PanelContainer) continue;
            var foot = c.GetGlobalRect().End.Y + Lift + 6;
            if (foot > low && foot - top + 30 <= line - head) low = foot;
        }
        // A field higher than the room that is left shows its beginning.
        return Math.Clamp(low - line, 0, Math.Clamp(top - head, 0, It.Size.Y - line));
    }

    void Finger(InputEvent e)
    {
        // The mouse's own back button.
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Xbutton1, Pressed: true }) { GetViewport().SetInputAsHandled(); if (_over.GetChildCount() == 0) Route.Return(); }
        var (down, at) = e switch
        {
            InputEventScreenTouch { Index: 0 } t => (t.Pressed, t.Position),
            InputEventMouseButton { ButtonIndex: MouseButton.Left } m => (m.Pressed, m.Position),
            _ => (_finger, new Vector2(float.NaN, 0))
        };
        if (e is InputEventScreenDrag { Position: var moved } && (moved - _fingerAt).Length() > 10 || e is InputEventMouseMotion { Position: var by } && (by - _fingerAt).Length() > 10) _held = 9;
        if (float.IsNaN(at.X)) return;
        if (down) { if (!_finger) { _finger = true; _fingerAt = at; _held = 0; } return; }
        if (!_finger) return;
        // What the finger lay on hears of it first.
        Callable.From(() => _finger = false).CallDeferred();
        // A tap beside the field closes the keyboard; a drag scrolls.
        if (Keyboard > 0 && (at - _fingerAt).Length() < 12 && !(_edits is not null && IsInstanceValid(_edits)) && Typing is { } f && !f.GetGlobalRect().HasPoint(at)) f.ReleaseFocus();
    }

    /// <summary>A finger that rests on a text field gets what a right click gets: Godot has no such thing on iOS, and a password is often pasted.</summary>
    void Edit(Control field)
    {
        if (!field.HasFocus()) field.GrabFocus();
        var line = field as LineEdit;
        var area = field as TextEdit;
        var picked = line?.HasSelection() ?? area!.HasSelection();
        var list = Ui.Col(0);
        void Item(string name, LineEdit.MenuItems a, TextEdit.MenuItems b) =>
            list.AddChild(MenuItem(name, () => { if (!IsInstanceValid(field)) return; if (line is not null) line.MenuOption((int)a); else area!.MenuOption((int)b); }).Do(i => i.FocusMode = FocusModeEnum.None));
        if (OperatingSystem.IsIOS() || DisplayServer.ClipboardHas()) // asking iOS what is there would already show its question
            Item("Paste", LineEdit.MenuItems.Paste, TextEdit.MenuItems.Paste);
        if (picked && line is not { Secret: true }) { Item("Copy", LineEdit.MenuItems.Copy, TextEdit.MenuItems.Copy); Item("Cut", LineEdit.MenuItems.Cut, TextEdit.MenuItems.Cut); }
        if ((line?.Text ?? area!.Text) != "") { Item("Select All", LineEdit.MenuItems.SelectAll, TextEdit.MenuItems.SelectAll); Item("Clear", LineEdit.MenuItems.Clear, TextEdit.MenuItems.Clear); }
        if (list.GetChildCount() == 0) return;
        Menu(field, list, width: 160);
        _edits = (Control)_over.GetChild(_over.GetChildCount() - 1);
    }

    // ---- away and back ----
    /// <summary>The app is in front again; `long` when it was away so long that open lines are surely dead.</summary>
    public static event Action<bool>? Back;
    public static bool Away { get; private set; }
    DateTime _went;

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationPaused && !Away)
        {
            Away = true;
            _went = DateTime.UtcNow;
            RenderingServer.RenderLoopEnabled = false;
        }
        else if (what == NotificationApplicationResumed && Away)
        {
            Away = false;
            RenderingServer.RenderLoopEnabled = true;
            _finger = false;
            var longer = DateTime.UtcNow - _went > TimeSpan.FromSeconds(4);
            if (longer) { Api.Fresh(); Play.Wake(); Live.Wake(); }
            Back?.Invoke(longer);
        }
    }
}
