using Godot;

namespace Omnigrave.Screens;

/// <summary>A player's numbers: results, twelve weeks, opponents and decks.</summary>
partial class ProfileStats : VBoxContainer
{
    readonly string _name = "";
    readonly bool _mine;
    string _game = "";
    int _asked;

    public ProfileStats() { }
    public ProfileStats(string name, bool mine) { _name = name; _mine = mine; SizeFlagsHorizontal = SizeFlags.ExpandFill; AddChild(Ui.Panel(null, PageParts.Loading())); Load(); }

    async void Load()
    {
        var mine = ++_asked;
        try
        {
            var got = await Api.Post("/me/profile/stats", new Body { ["name"] = _name, ["game"] = _game == "" ? null : _game });
            if (IsInstanceValid(this) && mine == _asked) Show_(got);
        }
        catch (ApiError e) { if (IsInstanceValid(this) && mine == _asked) this.Clear().AddChild(Ui.Panel(null, PageParts.Failed(e.Message, Load))); }
    }

    static PanelContainer Plate(string title, Control body, params Node?[] head) => Ui.Panel(title, body, head).Do(p => p.SizeFlagsVertical = SizeFlags.ShrinkBegin);

    void Show_(J s)
    {
        this.Clear();
        J players = s["players"], bots = s["bots"];
        int wins = players["wins"].Int + bots["wins"].Int, losses = players["losses"].Int + bots["losses"].Int, draws = players["draws"].Int + bots["draws"].Int;
        var numbers = new PageTiles(150, 24);
        foreach (var (name, value) in new[]
        {
            ("Duels", $"{wins + losses + draws}"), ("Win Rate", DuelText.Rate(wins, losses)), ("Vs Players", DuelText.Score(players)), ("Vs Bots", DuelText.Score(bots)),
            ("Going First", DuelText.Score(s["first"])), ("Going Second", DuelText.Score(s["second"])), ("Average Length", DuelText.Minutes(s["seconds"].Int))
        }) numbers.AddChild(Ui.Row(12, Ui.Muted(name).Do(l => l.Grow()), Ui.Text(value, null, 13, 700)));
        numbers.Rows = 8;

        var pick = s["games"].Count > 1
            ? Ui.Select(s["games"].Strings.Select(g => (g, DuelText.Game(g))).Prepend(("", "All Games")), _game, g => { _game = g; Load(); }).Do(o => { o.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; o.SizeFlagsVertical = SizeFlags.ShrinkCenter; o.CustomMinimumSize = new(138, App.Touch ? 34 : 28); })
            : null;
        Control Key(string name, Color c) => Ui.Row(6, new ColorRect { Color = c.A(.8f), CustomMinimumSize = new(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter }, Ui.Caps(name));
        var results = Plate("Results", Ui.Pad(Ui.Col(14, numbers, Ui.Row(12, Ui.Caps("Last 12 Weeks"), Ui.Space(), Key("Wins", Look.Green), Key("Losses", Look.Red)), new Weeks([.. s["weeks"]])), 16, 14), pick);

        Control Table(IEnumerable<Control> rows)
        {
            var col = Ui.Col(0);
            foreach (var r in rows) { if (col.GetChildCount() > 0) col.AddChild(Ui.Line()); col.AddChild(Ui.Pad(r.High(40), 16, 0)); }
            return col.GetChildCount() > 0 ? col : PageParts.Nothing("No duels yet");
        }
        Label Number(string text, int weight) => Ui.Text(text, null, 13, weight).Do(l => { l.CustomMinimumSize = new(Look.Px(62), 0); l.HorizontalAlignment = HorizontalAlignment.Right; });
        // On someone else's page the line is counted from their side: turned round, it is the viewer's own record.
        var others = Table(s["opponents"].Select(o =>
        {
            int w = o[_mine ? "wins" : "losses"].Int, l = o[_mine ? "losses" : "wins"].Int;
            return (Control)Ui.Row(8, Ui.Lines(_mine ? o["name"].Str : "You vs " + _name, null, 13, 700).Do(Break), o["friend"].Bool ? Ui.Chip("Friend") : o["bot"].Bool ? Ui.Chip("Bot") : null, Number(DuelText.Score(w, l, o["draws"].Int), 500), Number(DuelText.Rate(w, l), 700));
        }));
        var grid = new PageTiles(Math.Min(340, PageParts.Room.X - 2 * PageParts.Side), PageParts.Narrow ? 8 : 16, even: false, fill: true);
        grid.AddChild(results);
        grid.AddChild(Plate(_mine ? "Opponents" : "Your Record", others));
        if (s["decks"].IsList)
            grid.AddChild(Plate("Decks", Table(s["decks"].Select(d => (Control)Ui.Pad(Ui.Row(8, Ui.Col(1, Ui.Lines(d["name"].Str, null, 13, 700).Do(Break), Ui.Muted(DuelText.Game(d["game"].Str), 12)).Grow(), Number(DuelText.Score(d), 500), Number(DuelText.Rate(d), 700)), 0, 5)))));
        AddChild(grid);
    }
    static void Break(Label l) => l.AutowrapMode = TextServer.AutowrapMode.WordSmart;

    /// <summary>A bar for each week, wins below, losses on top.</summary>
    partial class Weeks : Control
    {
        readonly List<J> _weeks = [];
        int _over = -1;
        public Weeks() { }
        public Weeks(List<J> weeks) { _weeks = weeks; CustomMinimumSize = new(0, 130); MouseFilter = MouseFilterEnum.Pass; }
        static DateTime Start(J w) => DateTime.TryParse(w["start"].Str, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : default;
        float Wide => (Size.X + 6) / Math.Max(1, _weeks.Count);
        public override string _GetTooltip(Vector2 at)
        {
            var i = (int)(at.X / Wide);
            return i >= 0 && i < _weeks.Count ? $"Week of {DuelText.ShortDay(Start(_weeks[i]))}: {DuelText.Score(_weeks[i])}" : "";
        }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseMotion m && (int)(m.Position.X / Wide) != _over) { _over = (int)(m.Position.X / Wide); QueueRedraw(); } }
        public override void _Notification(int what) { if (what == NotificationMouseExit) { _over = -1; QueueRedraw(); } }
        public override void _Draw()
        {
            var tall = Math.Max(1, _weeks.Select(w => w["wins"].Int + w["losses"].Int).DefaultIfEmpty().Max());
            var font = Look.Sans();
            var px = Look.Px(10);
            var foot = Size.Y - px - 8;
            for (var i = 0; i < _weeks.Count; i++)
            {
                float x = Mathf.Round(i * Wide), w = Mathf.Round(Wide - 6), won = Mathf.Round(foot * _weeks[i]["wins"].Int / tall), lost = Mathf.Round(foot * _weeks[i]["losses"].Int / tall);
                var strong = _over == i ? 1f : .8f;
                DrawRect(new(x, foot - won, w, won), Look.Green.A(strong));
                DrawRect(new(x, foot - won - lost, w, lost), Look.Red.A(strong));
                DrawRect(new(x, foot, w, 1), Look.Line2);
                if (i % 2 != 0) continue;
                var name = Start(_weeks[i]).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);
                var room = font.GetStringSize(name, HorizontalAlignment.Left, -1, px).X;
                DrawString(font, new(Mathf.Clamp(x + (w - room) / 2, 0, Math.Max(0, Size.X - room)), Size.Y - 2), name, HorizontalAlignment.Left, -1, px, Look.Dim);
            }
        }
    }
}
