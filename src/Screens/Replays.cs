using System.IO.Compression;
using System.Text;
using Godot;

namespace Omnigrave.Screens;

/// <summary>Every kept duel, all games: watch, mark, note, share, save and delete.</summary>
public partial class Replays : Screen
{
    /// <summary>In place of a replay's id: the file that was opened last, <see cref="FromFile"/>.</summary>
    public const string Opened = "~file";
    /// <summary>The replay of the file that was opened last, as GET /me/replays/ID gives one.</summary>
    public static J FromFile { get; private set; }

    bool _busy;

    public override void Build()
    {
        PageParts.Refit(this, () => (PageParts.Room.X < 600, PageParts.Room.X <= 640, PageParts.Low, PageParts.Side));
        var side = PageParts.Side;
        var head = PageParts.Heading("Replays", Ui.Button("Open File", () => Act(Open), "up"));
        AddChild(PageParts.Page(Ui.Pad(Ui.Col(PageParts.Narrow ? 10 : 16, head,
            new Finder("/me/replays/find", "replays", "Opponent, Deck, Tag or Note", "No replays yet", r => new Line_(this, r), favorites: true)), side, PageParts.Low ? 0 : 8, side, 20)).Fill());
    }

    /// <summary>One thing at a time.</summary>
    void Act(Func<Task> work)
    {
        if (_busy) return;
        _busy = true;
        App.Try(async () => { try { await work(); } finally { _busy = false; } });
    }

    async Task Open()
    {
        if (await AccountFiles.Open(["*.replay;Replays"], 40 << 20) is not { } bytes) return;
        var r = await Task.Run(() => ReplayFile.Read(bytes));
        if (Session.Game(r["game"].Str).None) throw new ApiError("file", "This replay is of a game that is not here.", 0);
        FromFile = r;
        Route.Go($"/{r["game"].Str}/replay/{Opened}");
    }

    /// <summary>One replay. Changes draw it again.</summary>
    partial class Line_ : VBoxContainer
    {
        readonly Replays _of = null!;
        Dictionary<string, J> _r = [];
        bool _editing;
        J this[string name] => _r.GetValueOrDefault(name);
        string Id => this["id"].Str;

        public Line_() { }
        public Line_(Replays of, J r) { _of = of; _r = r.Pairs.ToDictionary(p => p.Name, p => p.Value); AddThemeConstantOverride("separation", 0); Draw_(); }

        void Set(params (string Name, object? Value)[] to)
        {
            foreach (var (name, value) in to) _r[name] = J.Of(value);
            if (IsInstanceValid(this)) Draw_();
        }

        void Draw_()
        {
            this.Clear();
            var r = J.Of(_r.ToDictionary(p => p.Key, p => (object?)p.Value));
            var kept = r["favorite"].Bool;
            var star = Ui.IconButton("star", "Favorite", () => _of.Act(async () => { await Api.Post("/me/replays/edit", new Body { ["id"] = Id, ["favorite"] = !kept }); Set(("favorite", !kept)); }), Step.Small);
            if (kept)
            {
                star.Icon = Star();
                foreach (var c in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color" }) star.AddThemeColorOverride(c, Look.Gold);
            }
            var what = Ui.Col(3).Grow();
            what.Alignment = BoxContainer.AlignmentMode.Center;
            var phone = PageParts.Room.X <= 640;
            // Large letters on a phone: the deck gets a line of its own.
            if (phone && Look.Type > 1.1f) { what.AddChild(Ui.Text(DuelText.Opponent(r), null, 13, 700, cut: true)); what.AddChild(Ui.Text(r["deck"].Str, Look.Muted, cut: true)); }
            else what.AddChild(Ui.Row(6, Ui.Text(DuelText.Opponent(r), null, 13, 700), Ui.Text(r["deck"].Str, Look.Muted, cut: true)));
            what.AddChild(Ui.Text($"{DuelText.Game(r["game"].Str)} · {DuelText.ShortDay(r["at"])} · {DuelText.Minutes(r["seconds"].Int)}", Look.Muted, cut: true));
            if (!_editing && r["note"].Str != "") what.AddChild(Ui.Lines(r["note"].Str));
            if (!_editing && (r["tags"].Count > 0 || !r["link"].None))
            {
                var tags = Ui.Flow(6);
                if (!r["link"].None) tags.AddChild(Ui.Chip("Shared", icon: "link"));
                foreach (var t in r["tags"].Strings) tags.AddChild(Ui.Chip(t));
                what.AddChild(tags);
            }
            void Go() => Route.Go($"/{r["game"].Str}/replay/{Api.Part(Id)}");
            var watch = phone ? Ui.IconButton("play", "Watch", Go, Step.Small) : Ui.Button("Watch", Go, "play", size: Step.Small);
            Button more = null!;
            more = Ui.IconButton("menu", "More", () => App.Menu(more, Menu(r), true, 200), Step.Small);
            AddChild(Ui.Pad(Ui.Row(phone ? 8 : 12, star, DuelText.Result(r), what, watch, more), 12, 10));
            if (_editing) AddChild(Ui.Pad(Edit(r), 12, 4, 12, 14));
            AddChild(Ui.Line());
        }

        /// <summary>The star, filled.</summary>
        static Texture2D Star()
        {
            var shape = J.File("res://data/icons.json")["star"].Str;
            var image = new Image();
            image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"#fff\" stroke=\"#fff\" stroke-width=\"2\">{shape}</svg>", 14 * App.Scale / 24f);
            var t = ImageTexture.CreateFromImage(image);
            t.SetSizeOverride(new(14, 14));
            return t;
        }

        Control Menu(J r)
        {
            var list = Ui.Col(0, App.MenuItem("Tags and Note", () => { _editing = !_editing; Draw_(); }, "list"),
                App.MenuItem("Copy Link", () => _of.Act(async () =>
                {
                    var link = r["link"].Str;
                    if (link == "") { link = (await Api.Post("/me/replays/share", new Body { ["id"] = Id }))["link"].Str; Set(("link", link)); }
                    DisplayServer.ClipboardSet($"{Session.Info["address"].Or(Api.Server).TrimEnd('/')}/#/{Api.Part(r["game"].Str)}/replay?replay={Api.Part("~" + link)}");
                    App.Say("Replay Link Copied");
                }), "link"),
                App.MenuItem("Save File", () => _of.Act(async () =>
                {
                    var view = await Api.Get("/me/replays/" + Api.Part(Id));
                    var bytes = await Task.Run(() => ReplayFile.Write(view));
                    await AccountFiles.Save($"{r["game"].Str}-{r["at"].Str[..Math.Min(10, r["at"].Str.Length)]}.replay", bytes);
                }), "down"));
            if (!r["link"].None) list.AddChild(App.MenuItem("Stop Sharing", () => _of.Act(async () => { await Api.Post("/me/replays/unshare", new Body { ["id"] = Id }); Set(("link", null)); App.Say("Sharing Stopped"); }), "x"));
            list.AddChild(App.MenuItem("Delete", () => App.Ask($"Delete the Replay Against {r["opponent"].Str}?", "Delete", () => _of.Act(async () =>
            {
                await Api.Post("/me/replays/remove", new Body { ["id"] = Id });
                if (IsInstanceValid(this)) { var list = GetParent(); list.RemoveChild(this); QueueFree(); if (list.GetChildCount() == 0) Route.Again(); }
            })), "out"));
            return list;
        }

        Control Edit(J r)
        {
            string tags = string.Join(", ", r["tags"].Strings), note = r["note"].Str;
            var line = Ui.Input("Final, Combo", tags, t => tags = t);
            line.MaxLength = 220;
            void Save() => _of.Act(async () =>
            {
                var list = tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).DistinctBy(t => t.ToLowerInvariant()).ToList();
                await Api.Post("/me/replays/edit", new Body { ["id"] = Id, ["tags"] = list, ["note"] = note });
                _editing = false;
                Set(("tags", list), ("note", note.Trim()));
            });
            line.TextSubmitted += _ => Save();
            return Ui.Col(12, Ui.Field("Tags", line), Ui.Field("Note", PageParts.Area(note, 3, 1000, t => note = t)), Ui.Row(8, Ui.Space(), Ui.Button("Cancel", () => { _editing = false; Draw_(); }), Ui.Button("Save", Save, primary: true)));
        }
    }
}

/// <summary>A replay as a file, the same as today's app writes and reads: the duel as its owner saw it, without the names.</summary>
static class ReplayFile
{
    const string Kind = "omnigrave-replay";
    const int Most = 250 << 20;

    public static byte[] Write(J view)
    {
        var replay = new Body();
        foreach (var (name, v) in view.Pairs) replay[name] = v;
        replay["id"] = "";
        replay["players"] = view["players"].Select((_, i) => $"Player {i + 1}").ToList();
        replay["startedAt"] = view["startedAt"].Str[..Math.Min(10, view["startedAt"].Str.Length)] + "T00:00:00Z";
        using var file = new MemoryStream();
        using (var zip = new GZipStream(file, CompressionLevel.Optimal, true)) zip.Write(Encoding.UTF8.GetBytes(J.Text(new Body { ["kind"] = Kind, ["version"] = 1, ["replay"] = replay })));
        return file.ToArray();
    }

    /// <summary>Says what is wrong with a file that is no replay.</summary>
    public static J Read(byte[] file)
    {
        var bad = new ApiError("file", "This is not an Omnigrave replay. Choose a .replay file.", 0);
        J all;
        try
        {
            using var zip = new GZipStream(new MemoryStream(file), CompressionMode.Decompress);
            using var text = new MemoryStream();
            var part = new byte[81920];
            // A small file can unpack to an endless one.
            for (int n; (n = zip.Read(part)) > 0;) { text.Write(part, 0, n); if (text.Length > Most) throw bad; }
            all = J.Parse(text.ToArray());
        }
        catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or EndOfStreamException) { throw bad; }
        var r = all["replay"];
        if (all["kind"].Str != Kind || !r.IsObject) throw bad;
        if (all["version"].Int != 1) throw new ApiError("file", "It was saved by a newer Omnigrave. Update the app.", 0);
        static bool Whole(J n) => n.IsNumber && n.Num == Math.Floor(n.Num);
        if (!r["game"].IsText || !r["players"].IsList || !r["players"].All(p => p.IsText) || !Whole(r["seat"]) || r["seat"].Int < 0 || r["seat"].Int >= r["players"].Count || !r["startedAt"].IsText
            || !r["events"].IsList || !r["events"].All(e => Whole(e["seq"]) && e["kind"].IsText)
            || !(r["frames"].None || r["frames"].IsList && r["frames"].All(f => Whole(f["lastSeq"]) && Whole(f["turn"]) && f["board"].IsObject))) throw bad;
        return r;
    }
}
