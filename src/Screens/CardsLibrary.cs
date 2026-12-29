using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// What the card library and the deck builder share: a list of cards with its filters, and the picked card. A game fills it with
/// <see cref="Use"/>, <see cref="SetFilters"/>, <see cref="Grid"/> and <see cref="Pane"/>. A new frame is made whenever the window changes
/// its shape, so a game keeps its state in its own part, not here.
/// </summary>
public abstract partial class CardFrame : MarginContainer
{
    public string Game { get; } = "";
    /// <summary>The list. Call its Show with every new search.</summary>
    public CardGrid Grid { get; } = null!;
    /// <summary>The picked card.</summary>
    public CardPane Pane { get; } = null!;
    /// <summary>True while the picked card has a panel of its own. Otherwise a tap opens it over the screen.</summary>
    public bool Aside { get; }
    /// <summary>What <see cref="Use"/> was given.</summary>
    public CardLook View { get; private set; } = null!;

    protected readonly Control CardPanel = null!, ListPanel = null!;
    protected readonly VBoxContainer List = Ui.Col(0);
    protected readonly Label Count =  Ui.Text("", null, 13, 700);
    protected readonly HBoxContainer Tools = Ui.Row(6);
    readonly MarginContainer _filters = Ui.Pad(new Control(), 12, 10, 12, 10);
    readonly Label _title = Ui.Title("Card");
    CardLarge? _large;

    protected CardFrame() { }
    /// <param name="bare">Without the title line of the list: its count and tools go elsewhere.</param>
    protected CardFrame(string game, bool bare = false)
    {
        Game = game;
        var w = App.It.Size.X;
        Aside = !App.Phone && w >= (App.Touch ? 1100 : 720);
        this.Fill();
        var (x, y, below) = Margins(Aside);
        AddThemeConstantOverride("margin_left", x); AddThemeConstantOverride("margin_right", x); AddThemeConstantOverride("margin_top", y); AddThemeConstantOverride("margin_bottom", below);
        Grid = new CardGrid(game);
        Pane = new CardPane(game);
        _filters.SizeFlagsVertical = SizeFlags.Fill;
        List.With(_filters, Ui.Pad(Grid, 10, 0, 2, 0));
        Tools.Alignment = BoxContainer.AlignmentMode.End;
        ListPanel = bare ? Ui.Panel(null, List) : CardUi.Panel("Cards", List, [Count], Tools);
        CardPanel = Ui.Panel("Card", Ui.Pad(Pane.Grow(true), 14, 12, 14, 14), Pane.ZoomButton, Aside ? null : Ui.IconButton("x", "Close", CloseCard, Step.Small, "Ghost"));
        if (Aside) return;
        _large = new CardLarge(CardPanel);
        TreeEntered += () => { if (_large!.GetParent() is not null) return; App.It.AddChild(_large); App.It.MoveChild(_large, App.It.Shell.GetIndex() + 1); };
        TreeExiting += () => _large?.QueueFree();
    }

    /// <summary>What stays free at the sides, over and under the panels of a page with cards.</summary>
    public static (int X, int Y, int Below) Margins(bool aside)
    {
        // An upright tablet gives the panels the whole width.
        var whole = App.Touch && !App.Phone && !aside;
        return App.Upright ? (0, 6, 0) : App.Phone ? (8, 6, 8) : whole ? (0, 0, 0) : App.Touch ? (16, 6, 16) : (32, 12, 32);
    }

    /// <summary>Names, size and order of the list. `changed` runs when the player changes one.</summary>
    public void Use(CardLook look, Action changed) { View = look; look.Changed = changed; }
    public void SetFilters(CardFilters filters) { _filters.Clear().AddChild(filters); }
    /// <summary>How many cards there are, beside the title.</summary>
    public string Tally { set => Count.Text = value; }
    /// <summary>Controls at the right of the list's title.</summary>
    public void SetTools(params Control?[] tools) => Tools.Clear().With(tools);

    /// <summary>Call after the player picked a card: where it has no panel of its own it opens over the screen.</summary>
    public void OpenCard() => _large?.Open();
    public void CloseCard() => _large?.Close();
}

/// <summary>The picked card over the screen, on phones and small tablets.</summary>
partial class CardLarge : ColorRect
{
    readonly Control _panel = null!;
    public CardLarge() { }
    public CardLarge(Control panel)
    {
        Color = new(.02f, .027f, .04f, .72f);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        this.Fill();
        AddChild(_panel = panel);
        Resized += Place;
    }
    void Place()
    {
        var (l, t, r, b) = App.Safe;
        var room = new Rect2(l + 8, t + 8, Size.X - l - r - 16, Size.Y - t - b - 16);
        var w = Math.Min(room.Size.X, room.Size.Y < 500 ? 760 : 460);
        var h = Math.Min(room.Size.Y, 900);
        _panel.Position = new(room.Position.X + (room.Size.X - w) / 2, room.Position.Y + (room.Size.Y - h) / 2);
        _panel.Size = new(w, h);
    }
    public void Open() { Visible = true; Place(); }
    public void Close() => Visible = false;
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) Close(); }
    public override void _UnhandledKeyInput(InputEvent e) { if (Visible && !App.Covered && e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { Close(); GetViewport().SetInputAsHandled(); } }
}

/// <summary>The frame of the card library: the cards and the picked one.</summary>
public partial class CardLibrary : CardFrame
{
    public CardLibrary() { }
    public CardLibrary(string game) : base(game) => AddChild(new CardPanels($"{game}.layout.cards", ("cards", ListPanel, 3), ("card", Aside ? CardPanel : null, 1)));
}
