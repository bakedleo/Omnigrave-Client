using Godot;

namespace Omnigrave.Screens;

/// <summary>Friends, chat and invitations: a drawer at the right that any screen can open, and a panel for Home.</summary>
public static class Friends
{
    /// <summary>Home shows the list beside its panels: no button and no drawer for the same list. Home sets it, and clears it on leaving.</summary>
    public static bool Beside { get => _beside; set { if (_beside == value) return; _beside = value; if (value) Close(); Count(); } }
    static bool _beside;
    static Button? _button, _tab;
    static bool _small;
    static FriendsLayer? _layer;

    static void Start()
    {
        if (_layer is not null) return;
        _layer = new FriendsLayer();
        Rooms.Start();
        CoinFlip.Start();
        FriendsInbox.Start();
        FriendsLine.Changed += Count;
        FriendsInbox.Changed += Count;
        Session.Changed += Signed;
        App.It.AddChild(_layer);
        App.It.MoveChild(_layer, App.It.Shell.GetIndex() + 1);
        Signed();
    }

    static void Signed()
    {
        if (Session.In) { FriendsLine.Start(); return; }
        Close();
        FriendsLine.Stop(); FriendsInbox.Forget(); Rooms.Forget();
    }

    static bool New => FriendsLine.Unread > 0 || FriendsInbox.Pending > 0;

    /// <summary>The title bar's button.</summary>
    public static Button Button(bool small)
    {
        Callable.From(Start).CallDeferred();
        _small = small;
        _button = Ui.Button("", Toggle, "friends", kind: "Glass");
        _button.TooltipText = "Friends and Invites";
        Count();
        return _button;
    }

    /// <summary>The last of a phone's tabs. It takes the place of the title bar's button.</summary>
    public static Button Tab()
    {
        _tab = new Button { ThemeTypeVariation = "Item", ToggleMode = true, CustomMinimumSize = new(0, 54), TooltipText = "Friends and Invites" }.Grow();
        _tab.AddThemeStyleboxOverride("pressed", Look.Sheet.GetStylebox("normal", "Item"));
        _tab.AddThemeStyleboxOverride("hover_pressed", Look.Sheet.GetStylebox("normal", "Item"));
        var tab = _tab;
        tab.Draw += () => { if (tab.ButtonPressed) { tab.DrawRect(new(Vector2.Zero, tab.Size), Look.Wash); Brush.Fold(tab.GetCanvasItem(), new(0, 0, tab.Size.X, 2)); } };
        _tab.Pressed += Toggle;
        Count();
        return _tab;
    }

    static void Count()
    {
        var tab = GodotObject.IsInstanceValid(_tab) && !_tab!.IsQueuedForDeletion() ? _tab : null;
        if (tab is not null)
        {
            var asked = FriendsInbox.Pending;
            var n = asked > 0 ? asked : FriendsLine.Unread > 0 ? FriendsLine.Unread : FriendsLine.Online;
            tab.SetPressedNoSignal(Shown);
            var color = Shown || New ? Look.Gold2 : Look.Muted;
            var inside = Ui.Col(3, Ui.Row(4, Ui.Icon(asked > 0 ? "mail" : "friends", 20, color), n > 0 ? Ui.Text(n.ToString(), color, 12, 700) : null).Do(r => r.Alignment = BoxContainer.AlignmentMode.Center),
                Ui.Text(asked > 0 ? "Invites" : "Friends", color, 11, 600).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
            inside.Alignment = BoxContainer.AlignmentMode.Center;
            Ui.Quiet(inside);
            tab.Clear().AddChild(inside.Fill());
        }
        if (GodotObject.IsInstanceValid(_button) && _button is { } b)
        {
            var asked = FriendsInbox.Pending;
            var n = asked > 0 ? asked : FriendsLine.Online;
            b.Visible = !_beside && tab is null;
            b.Icon = Look.Icon(asked > 0 ? "mail" : "friends", 16);
            b.Text = _small ? n.ToString() : $"{(asked > 0 ? "Invites" : "Friends")}  {n}";
            if (New)
            {
                b.AddThemeStyleboxOverride("normal", LookTheme.Flat(Look.Pn.A(.78f), Look.Gold, 10));
                foreach (var c in new[] { "font_color", "icon_normal_color" }) b.AddThemeColorOverride(c, Look.Gold2);
            }
            else { b.RemoveThemeStyleboxOverride("normal"); b.RemoveThemeColorOverride("font_color"); b.RemoveThemeColorOverride("icon_normal_color"); }
        }
        _layer?.Fresh();
    }

    // On a phone the tabs say what is open.
    static void Lit() { if (App.Upright) App.It.Shell.Refresh(); else Count(); }

    public static bool Shown => _layer is { Drawer: true };
    public static void Toggle() { Start(); _layer!.Show(!_layer.Drawer); Lit(); }
    public static void Close() { if (!Shown) return; _layer!.Show(false); Lit(); }

    /// <summary>The same list as in the drawer, filling the space it gets.</summary>
    public static Control Panel() => new FriendsList(null);
}
