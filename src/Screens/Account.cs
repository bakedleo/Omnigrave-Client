using Godot;

namespace Omnigrave.Screens;

/// <summary>Settings: this device and the account. Parts[0] names the section, such as /account/privacy.</summary>
public partial class Account : Screen
{
    sealed record Section(string Id, string Name, string Icon, Func<Control> Make);

    string _at = "";
    Control _hold = null!;
    readonly Dictionary<string, Control> _made = [];
    readonly Dictionary<string, Button> _lines = [];

    List<(string Group, Section[] Items)> Groups()
    {
        List<Section> account =
        [
            new("profile", "Profile", "user", AccountSections.Profile), new("privacy", "Privacy", "hide", AccountSections.Privacy), new("email", "Email", "mail", AccountSections.Email),
            new("password", "Password", "key", AccountSections.Password), new("two-step", "Two-Step Sign-In", "lock", () => new TwoStep()), new("devices", "Signed-In Devices", "lan", AccountSections.Devices),
            new("data", "My Data", "down", AccountSections.Data)
        ];
        if (Session.Me["discord"].IsObject || Session.Info["discord"].Bool) account.Add(new("discord", "Discord Link", "link", AccountSections.Discord));
        return
        [
            ("Look", [new("theme", "Theme", "eye", AccountSections.Themes)]),
            ("This Device", [new("device", "General", "gear", AccountSections.General), new("graphics", "Graphics", "sparkle", AccountSections.Graphics)]),
            ("Account", [.. account])
        ];
    }

    public override void Build()
    {
        PageParts.Refit(this, () => (PageParts.Narrow, PageParts.Low, PageParts.Side));
        _made.Clear(); _lines.Clear();
        var groups = Groups();
        var all = groups.SelectMany(g => g.Items).ToList();
        if (_at == "" && Parts.Length > 0) _at = Parts[0];
        if (all.All(s => s.Id != _at)) _at = "theme";

        _hold = Ui.Col(0);
        var narrow = PageParts.Narrow;
        var side = PageParts.Side;
        Control body;
        if (narrow)
        {
            var pick = Ui.Select(groups.SelectMany(g => g.Items.Select(s => (s.Id, $"{g.Group} / {s.Name}"))), _at, Open).High(40);
            body = PageParts.Page(Ui.Pad(Ui.Col(10, PageParts.Heading("Settings"), pick, _hold), side, 8, side, 16));
        }
        else
        {
            var menu = Ui.Col(0);
            foreach (var (group, items) in groups)
            {
                menu.AddChild(Ui.Pad(Ui.Caps(group), 17, 16, 17, 6));
                foreach (var s in items) menu.AddChild(Line(s));
            }
            menu.AddChild(new Control { CustomMinimumSize = new(0, 10) });
            var plate = new PanelContainer { CustomMinimumSize = new(230, 0) }.With(menu);
            // The menu scrolls by itself when the window is too low for it.
            var left = PageParts.Page(plate);
            left.SizeFlagsHorizontal = SizeFlags.Fill;
            left.CustomMinimumSize = new(PageParts.Low ? 236 : 230, 0);
            var row = Ui.Row(16, left, PageParts.Page(Ui.Pad(_hold.Grow(), 0, 0, 0, 16))).GrowDown();
            body = new PageColumn(1240 - 2 * side, Ui.Col(PageParts.Low ? 6 : 14, PageParts.Heading("Settings"), row).Grow(true));
            body = Ui.Pad(body.Grow(true), side, PageParts.Low ? 0 : 8, side, 0);
        }
        AddChild(body.Fill());
        Open(_at);
    }

    Button Line(Section s)
    {
        var icon = Ui.Icon(s.Icon, 16, Look.Muted);
        var name = Ui.Text(s.Name, Look.Muted, 14, 600);
        var b = Ui.Item(Ui.Row(10, icon, name), () => Open(s.Id), height: App.Touch ? 46 : 42);
        b.ToggleMode = true;
        b.Toggled += on =>
        {
            icon.Modulate = on ? Look.Gold : Look.Muted;
            name.AddThemeColorOverride("font_color", on ? Look.Gold2 : Look.Muted);
        };
        return _lines[s.Id] = b;
    }

    /// <summary>Shows a section. One that was open keeps what was typed in it.</summary>
    void Open(string id)
    {
        _at = id;
        if (!_made.ContainsKey(id)) _hold.AddChild(_made[id] = Groups().SelectMany(g => g.Items).First(s => s.Id == id).Make());
        foreach (var (name, c) in _made) c.Visible = name == id;
        foreach (var (name, b) in _lines) b.ButtonPressed = name == id;
    }
}
