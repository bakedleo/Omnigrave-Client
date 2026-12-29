using Godot;

namespace Omnigrave.Screens;

/// <summary>Library Sync: a friend's decks of a game beside one's own. On Decks and on profiles.</summary>
public static class LibrarySync
{
    /// <summary>The button that opens it. `player` on a friend's page, `game` the one chosen at first, `changed` once decks came or went. `allowed`: the friend lets their decks be copied.</summary>
    public static Button Button(string player = "", string game = "", bool allowed = true, Action? changed = null, bool small = false)
    {
        var b = Ui.Button(small ? "" : player == "" ? "Library Sync" : "Sync Library", () => Open(player, game, allowed, changed), "swap");
        b.TooltipText = b.AccessibilityName = player == "" ? "Library Sync" : "Sync Library";
        if (small) { b.CustomMinimumSize = new(40, 40); b.IconAlignment = HorizontalAlignment.Center; }
        if (player == "") return b;
        b.Visible = allowed;
        Look_();
        return b;
        async void Look_()
        {
            try
            {
                var linked = (await Api.Get("/me/library")).Any(s => s["name"].Str == player);
                if (!GodotObject.IsInstanceValid(b)) return;
                b.Visible = allowed || linked;
                if (!linked) return;
                b.TooltipText = b.AccessibilityName = "Manage Sync";
                if (!small) b.Text = "Manage Sync";
            }
            catch (ApiError) { }
        }
    }

    static bool Playable(J g) => g["formats"].Count > 0;

    public static void Open(string player = "", string start = "", bool allowed = true, Action? changed = null)
    {
        List<J> sources = [];
        List<string> friends = [];
        string game = "", chosen = "", bad = "";
        var busy = false;
        var hold = Ui.Col(12);

        IEnumerable<J> Related() => sources.Where(s => player == "" || s["name"].Str == player);
        List<string> Games() => [.. Session.Games.Where(Playable).Select(g => g["id"].Str).Concat(Related().Select(s => s["game"].Str)).Distinct()];

        async void Update(string? name = null, bool on = false)
        {
            if (busy) return;
            busy = true; bad = "";
            Draw();
            try
            {
                if (name is not null) await Api.Post("/me/library", new Body { ["name"] = name, ["enabled"] = on, ["game"] = game });
                sources = [.. await Api.Get("/me/library")];
                if (player == "") friends = [.. (await Api.Get("/me/friends"))["friends"].Select(f => f["name"].Str)];
                chosen = "";
                if (name is not null)
                {
                    changed?.Invoke();
                    if (player != "") App.Say($"{(on ? "Syncing" : "Stopped Syncing")} {DuelText.Game(game)} Decks From {name}");
                }
            }
            catch (ApiError e) { bad = e.Message; }
            busy = false;
            if (GodotObject.IsInstanceValid(hold)) Draw();
        }

        void Draw()
        {
            hold.Clear();
            void Part(Control c) { hold.AddChild(Ui.Line()); hold.AddChild(c); }
            string Named(string id)
            {
                var n = Related().Count(s => s["game"].Str == id);
                return DuelText.Game(id) + (n == 0 ? "" : player != "" ? " · Following" : $" · {n} Linked");
            }
            var games = Ui.Select(Games().Select(g => (g, Named(g))).Prepend(("", "Choose a Game")), game, g => { game = g; chosen = ""; Callable.From(Draw).CallDeferred(); });
            games.Disabled = busy;
            hold.AddChild(Ui.Field("Game", games));
            var active = Related().Where(s => s["game"].Str == game).ToList();
            if (game != "" && player == "")
            {
                var free = friends.Where(f => active.All(s => s["name"].Str != f)).ToList();
                var go = Ui.Button("Start Sync", () => Update(chosen, true), primary: true);
                go.Disabled = busy || chosen == "";
                var pick = Ui.Select(free.Select(f => (f, f)).Prepend(("", free.Count > 0 ? "Choose a Friend" : "No Other Friends to Add")), chosen, f => { chosen = f; go.Disabled = busy || f == ""; });
                pick.Disabled = busy || free.Count == 0;
                Part(Ui.Row(12, pick, go));
            }
            else if (game != "" && active.Count == 0 && allowed)
                Part(Ui.Row(12, Ui.Lines(player, null, 13, 700), Ui.Button("Start Sync", () => Update(player, true), primary: true).Do(b => b.Disabled = busy)));
            foreach (var s in active)
            {
                var name = s["name"].Str;
                Part(Ui.Row(12, Ui.Col(2, Ui.Lines(name, null, 13, 700), Ui.Muted(s["active"].Bool ? $"{s["count"].Int} Synced" : "Paused · Copies Disabled")).Grow(), Ui.Button("Stop Sync", () => Update(name)).Do(b => b.Disabled = busy)));
            }
            if (bad != "") hold.AddChild(Ui.Lines(bad, Look.Red2));
            Part(Ui.Row(Ui.Space(), Ui.Button(busy ? "Refreshing" : "Sync Now", () => { Update(); changed?.Invoke(); }).Do(b => b.Disabled = busy)));
        }

        game = Games().Contains(start) ? start : Games() is [var only] ? only : "";
        App.Dialog("Library Sync", Ui.Pad(hold, 16, 14, 16, 16), 490);
        Update();
    }
}
