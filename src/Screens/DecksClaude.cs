using Godot;

namespace Omnigrave.Screens;

/// <summary>Decks made by Claude, where the server has it switched on, and the player's own rules for them.</summary>
public static class AiDecks
{
    static readonly Dictionary<string, J> Status = [];
    static readonly HashSet<string> Asked = [];
    static readonly (string Id, string Name)[] Kinds = [("atMost", "At Most"), ("exactly", "Exactly"), ("atLeast", "At Least"), ("never", "Never")];
    static string At(string game) => "/me/ai/" + Api.Part(game);

    /// <summary>Whether to offer it. The first call asks the server and the answer counts from the next screen on.</summary>
    public static bool On(string game) { if (Asked.Add(game)) _ = Ask(game); return Status.TryGetValue(game, out var s) && s["on"].Bool; }
    public static async Task Ask(string game)
    {
        try { Status[game] = await Api.Get(At(game)); } catch (ApiError) { Asked.Remove(game); }
    }

    /// <summary>Opens the window. `opened`: the player wants the saved deck in the builder.</summary>
    public static async void Open(string game, string format, Action<J> opened)
    {
        await Ask(game);
        var status = Status.GetValueOrDefault(game);
        if (!status["on"].Bool || status["paused"].Bool) { App.Say(status["paused"].Bool ? "Claude Decks are paused" : "Claude Decks are off"); return; }
        var info = Session.Game(game);
        var formats = info["formats"].Select(f => (f["id"].Str, f["name"].Str)).ToList();
        if (format == "") format = info["formats"].FirstOrDefault(f => f["isDefault"].Bool)["id"].Or(formats[0].Item1);
        var models = status["models"].Select(m => (m["id"].Str, m["name"].Str)).ToList();
        var model = models.FirstOrDefault().Item1 ?? "";
        // Parts a deck may leave empty, such as a Side Deck: one Yes or No for all of them.
        var sides = info["zones"].Where(z => z["min"].Int == 0 && DeckBook.IsSide(z["id"].Str + z["name"].Str)).Select(z => z["id"].Str).ToList();
        var side = true;
        string? surprised = null;
        J deck = default;
        var working = false;
        Action close = () => { };
        var gone = false;

        var words = new TextEdit { WrapMode = TextEdit.LineWrappingMode.Boundary, CustomMinimumSize = new(0, 96) };
        var used = Ui.Muted("");
        var result = Ui.Col(8);
        var wrong = Ui.Lines("", Look.Red2);
        Container foot = App.It.Size.X < 860 ? Ui.Flow(8) : Ui.Row(8);
        void Used() => used.Text = $"Today {status["today"]["used"].Int} / {status["today"]["limit"].Int}";
        bool Spent() => status["today"]["used"].Int >= status["today"]["limit"].Int;

        async void Build(bool surprise)
        {
            if (working || !surprise && words.Text.Trim() == "") return;
            (working, surprised) = (true, surprise ? words.Text : null);
            wrong.Visible = false;
            Foot();
            try
            {
                var job = await Api.Post(At(game) + "/deck", new Body { ["prompt"] = words.Text.Trim(), ["format"] = format, ["model"] = model, ["skip"] = side ? new List<string>() : sides, ["surprise"] = surprise });
                for (var wait = .8; !gone; wait = Math.Min(wait + .2, 2))
                {
                    await App.It.ToSignal(App.It.GetTree().CreateTimer(wait), SceneTreeTimer.SignalName.Timeout);
                    if (gone) return;
                    var now = await Api.Get($"{At(game)}/deck/{job["id"].Str}");
                    if (now["state"].Str == "failed") throw new ApiError(now["code"].Str, now["text"].Or("The deck was not built"), 0);
                    if (now["state"].Str != "done") continue;
                    deck = now["deck"];
                    break;
                }
            }
            catch (ApiError e) { if (!gone) { wrong.Text = e.Message; wrong.Visible = true; } }
            await Ask(game);
            status = Status[game];
            if (gone) return;
            working = false;
            Used(); Result(); Foot();
        }

        async void Save(bool open)
        {
            working = true; Foot();
            try
            {
                var cover = deck["cards"].FirstOrDefault(c => !c["image"].None)["image"].Str;
                var saved = await DeckBook.Create(new Deck { Game = game, Name = DeckBook.FreeName(game, deck["name"].Str), Format = format, Zones = Zones.From(deck["zones"]), Cover = cover == "" ? null : cover });
                App.Say($"{saved["name"].Str} saved");
                close();
                if (open) { opened(saved); Route.Go($"/{game}/deck/{saved["id"].Str}"); }
            }
            catch (ApiError e) { App.Say($"Deck not saved: {e.Message}", true); if (!gone) { working = false; Foot(); } }
        }

        void Foot()
        {
            foot.Clear();
            if (models.Count > 1) foot.AddChild(Ui.Choice(models, model, m => model = m));
            if (foot is HBoxContainer) foot.AddChild(Ui.Space());
            Button B(string text, Action press, bool primary = false, bool off = false, string? icon = null) => Ui.Button(text, press, icon, primary).Do(b => b.Disabled = working || off);
            if (deck.None) foot.With(B("Surprise Me", () => Build(true), off: Spent()), B(working ? "Building" : "Build", () => Build(false), true, words.Text.Trim() == "" || Spent(), "sparkle"));
            else foot.With(B(working ? "Building" : "Again", () => Build(surprised == words.Text), off: Spent(), icon: "undo"), B("Open in Builder", () => Save(true)), B("Save Deck", () => Save(false), true));
        }

        void Result()
        {
            result.Clear();
            if (deck.None) return;
            var chips = Ui.Flow(6, deck["problems"].Count > 0 ? Ui.Chip(deck["problems"].Count == 1 ? "1 Problem" : $"{deck["problems"].Count} Problems", Ui.Tone.Bad).Do(c => c.TooltipText = string.Join('\n', deck["problems"].Select(p => p["text"].Str))) : Ui.Chip("Legal", Ui.Tone.Good, "check"));
            foreach (var z in info["zones"]) if (deck["zones"][z["id"].Str].Count is > 0 and var n) chips.AddChild(Ui.Chip($"{n} {z["name"].Str}"));
            if (deck["rules"].Count is > 0 and var all) { var met = deck["rules"].Count(r => r["met"].Bool); chips.AddChild(Ui.Chip($"{met} of {all} Rules Met", met == all ? Ui.Tone.Good : Ui.Tone.Bad).Do(c => c.TooltipText = string.Join('\n', deck["rules"].Where(r => !r["met"].Bool).Select(r => r["text"].Str)))); }
            var strip = Ui.Flow(6);
            foreach (var c in deck["cards"].Take(10))
            {
                var face = CardUi.Picture(game, c["image"].Str);
                face.CustomMinimumSize = new(58, 58 * CardShape.Of(game).Tall);
                face.TooltipText = $"{c["count"].Int} × {c["name"].Str}"; face.MouseFilter = Control.MouseFilterEnum.Pass;
                strip.AddChild(face);
            }
            var types = deck["cards"].GroupBy(c => c["type"].Str).Select(g => (g.Key, N: g.Sum(c => c["count"].Int))).OrderByDescending(g => g.N).Take(4).Select(g => $"{g.N} {g.Key}");
            result.With(Ui.Line(), chips, Ui.Lines(deck["name"].Str, null, 15, 700), deck["idea"].Str == "" ? null : Ui.Lines(deck["idea"].Str, Look.Muted), strip, Ui.Lines(string.Join(" · ", types), Look.Muted, 12));
        }

        words.TextChanged += () => { if (words.Text.Length > 600) words.Text = words.Text[..600]; Foot(); };
        wrong.Visible = false;
        var options = Ui.Flow(14, formats.Count > 1 ? Ui.Field("Format", formats.Count > 3 ? Ui.Select(formats, format, f => format = f).Wide(170) : Ui.Choice(formats, format, f => format = f)) : null,
            sides.Count > 0 ? Ui.Field("Side Deck", Ui.Choice([(true, "Yes"), (false, "No")], side, v => side = v)) : null);
        var small = App.It.Size.X < 860;
        var left = Ui.Col(12, Ui.Field("Prompt", words), options, result, wrong, foot).Grow();
        var rules = Rules(game, () => status, s => status = s);
        Control body = small ? Ui.Col(16, left, rules) : Ui.Row(18, left, rules.Wide(320));
        var inside = Ui.Pad(body, 16, 12, 16, 16);
        var scroll = Ui.Scroll(inside);
        void High() { if (GodotObject.IsInstanceValid(scroll)) scroll.CustomMinimumSize = new(0, Math.Min(inside.GetCombinedMinimumSize().Y, App.Clear.Size.Y - 80)); }
        inside.MinimumSizeChanged += High;
        Used(); Foot(); High();
        close = App.Dialog("Claude Deck", Ui.Col(0, Ui.Pad(used, 16, 8, 16, 0), scroll), 1040, () => gone = true);
        if (!App.Touch) words.GrabFocus();
    }

    static VBoxContainer Rules(string game, Func<J> status, Action<J> changed)
    {
        var col = Ui.Col(8);
        void Save(IEnumerable<Body> list) => App.Try(async () => { await Api.Put(At(game) + "/rules", new Body { ["list"] = list.ToList() }); await Ask(game); changed(Status[game]); if (GodotObject.IsInstanceValid(col)) Build(); });
        static Body As(J r, bool? on = null) => new() { ["kind"] = r["kind"].Str, ["count"] = r["count"].Int, ["target"] = r["target"].Str, ["on"] = on ?? r["on"].Bool };
        void Build()
        {
            var rules = status()["rules"].ToList();
            col.Clear().AddChild(Ui.Row(Ui.Caps("My Rules"), Ui.Space(), Ui.Muted($"{rules.Count} / 10", 12)));
            for (var i = 0; i < rules.Count; i++)
            {
                var (at, r) = (i, rules[i]);
                col.AddChild(Ui.Row(8, Ui.Chip(Kinds.First(k => k.Id == r["kind"].Str).Name), r["kind"].Str == "never" ? null : Ui.Text(r["count"].Str, Look.Gold2, 13, 700), Ui.Text(status()["names"][r["target"].Str].Or(r["target"].Str), null, 13, 600, true),
                    Ui.Switch(r["on"].Bool, on => Save(rules.Select((x, j) => As(x, j == at ? on : null)))), Ui.IconButton("x", "Remove", () => Save(rules.Where((_, j) => j != at).Select(x => As(x))), Step.Small, "Ghost")));
            }
            if (rules.Count >= 10) return;
            var (kind, count, target) = ("atMost", 2, "");
            var number = CardUi.Number("0", 2, n => count = n ?? 0, 48);
            var add = Ui.Button("Add Rule", () => Save([.. rules.Select(x => As(x)), new Body { ["kind"] = kind, ["count"] = kind == "never" ? 0 : count, ["target"] = target, ["on"] = true }]), "plus");
            add.Disabled = true;
            var found = Ui.Col(0);
            var run = 0;
            LineEdit find = null!;
            find = Ui.Input("Card or Group", "", async text =>
            {
                (target, add.Disabled) = ("", true);
                var mine = ++run;
                await App.It.ToSignal(App.It.GetTree().CreateTimer(.2), SceneTreeTimer.SignalName.Timeout);
                if (mine != run || !GodotObject.IsInstanceValid(found)) return;
                found.Clear();
                if (text.Trim() == "") return;
                try
                {
                    var got = await Api.Get($"{At(game)}/targets?text={Uri.EscapeDataString(text.Trim())}");
                    if (mine != run || !GodotObject.IsInstanceValid(found)) return;
                    foreach (var t in got.Take(8)) found.AddChild(Ui.Item(Ui.Text(t["name"].Str, null, 13, 600, true), () => { run++; target = t["target"].Str; find.Text = t["name"].Str; found.Clear(); add.Disabled = rules.Any(x => x["target"].Str == target && x["kind"].Str == kind); }, false, 34));
                }
                catch (ApiError) { }
            });
            col.With(Ui.Row(6, Ui.Select(Kinds, kind, k => { kind = k; number.Visible = k != "never"; if (target != "") add.Disabled = rules.Any(x => x["target"].Str == target && x["kind"].Str == k); }).Wide(110).Do(s => s.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin), number, find), found, add);
        }
        Build();
        return col;
    }
}
