using Godot;

namespace Omnigrave.Screens;

/// <summary>Choosing a deck for a balance test: one's own, a synced one or a friend's.</summary>
public static class BalancePick
{
    static readonly Dictionary<string, string> Answers = [];

    /// <summary>Opens the window. `chosen` gets the deck as the server has it; a friend's has "owner".</summary>
    public static void Open(string game, Action<J> chosen)
    {
        Action close = () => { };
        var gone = false;
        var (whose, words) = ("", "");
        List<string> friends = [];
        Dictionary<string, List<J>> theirs = [];
        HashSet<string> asked = [];
        string? wrong = null;
        var list = new RowsInSight { CustomMinimumSize = new(0, Math.Min(App.Clear.Size.Y - 190, 520)) };
        var from = Ui.Row(0).Do(r => r.Visible = false);

        static string Key(J d) => $"{d["id"].Str} {d["rev"].Str} {d["format"].Str}";

        // Why a deck can't be played, from the game's rules. Asked for each format the decks are in.
        async void Check(List<J> decks)
        {
            decks = [.. decks.Where(d => !d["zones"].None && asked.Add(Key(d)) && !Answers.ContainsKey(Key(d)))];
            if (decks.Count == 0) return;
            foreach (var g in decks.GroupBy(d => d["format"].Str))
                foreach (var part in g.Chunk(100))
                    try
                    {
                        var got = await Api.Post($"/games/{Api.Part(game)}/table-decks", new Body { ["format"] = g.Key, ["decks"] = part.Select(d => new Body { ["format"] = g.Key, ["zones"] = d["zones"] }).ToList() });
                        for (var i = 0; i < part.Length; i++) Answers[Key(part[i])] = got[i].Str;
                    }
                    catch (ApiError) { return; }
            if (!gone) List();
        }

        async void Friend(string name)
        {
            (whose, wrong) = (name, null);
            List();
            if (name == "" || theirs.ContainsKey(name)) return;
            try { theirs[name] = [.. (await Api.Post("/me/profile", new Body { ["name"] = name }))["decks"].Where(d => d["game"].Str == game)]; }
            catch (ApiError e) { if (whose == name) wrong = e.Message; }
            if (!gone) List();
        }

        async void Take(J d)
        {
            if (whose == "") { close(); chosen(d); return; }
            try
            {
                var owner = whose;
                var got = await Api.Post("/me/profile/deck", new Body { ["name"] = owner, ["deck"] = d["id"].Str });
                if (gone) return;
                close();
                chosen(J.Of(new Body { ["id"] = d["id"], ["game"] = game, ["name"] = got["name"].Or(d["name"].Str), ["format"] = got["format"].Or(d["format"].Str), ["zones"] = got["zones"], ["cover"] = got["cover"].None ? d["cover"] : got["cover"], ["owner"] = owner }));
            }
            catch (ApiError e) { App.Say(e.Message, true); }
        }

        Control Row(J d)
        {
            var no = Answers.GetValueOrDefault(Key(d), "");
            var tall = CardShape.Of(game).Tall;
            var under = no != "" ? no : string.Join(" · ", new[] { d["syncedFrom"].Str is { Length: > 0 } s ? "Synced · " + s : "", Games.For(game).DeckLine(d), Session.Game(game)["formats"].FirstOrDefault(f => f["id"].Str == d["format"].Str)["name"].Str }.Where(s => s != "").Distinct());
            Control face = (d["cover"].Str == "" && !Games.For(game).DrawsDecks ? Ui.Icon("deck", 18, Look.Dim) : (Control)new DeckArt(game, d)).Do(f => { f.CustomMinimumSize = new(30, MathF.Round(30 * tall)); f.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; });
            var b = Ui.Item(Ui.Row(12, face, Ui.Col(2, Ui.Text(d["name"].Str, null, 13, 700, true), under == "" ? null : Ui.Text(under, no != "" ? Look.Red2 : Look.Muted, 12, 500, true)).Grow().Middle()), () => Take(d));
            b.Disabled = no != "";
            b.TooltipText = no;
            b.Draw += () => b.DrawRect(new(0, b.Size.Y - 1, b.Size.X, 1), Look.Line.A(.6f));
            return b;
        }

        void List()
        {
            var decks = whose == "" ? DeckBook.Of(game) : theirs.GetValueOrDefault(whose);
            var word = CardText.Plain(words.Trim());
            var shown = decks?.Where(d => word == "" || CardText.Plain($"{d["name"].Str} {Games.For(game).DeckLine(d)}").Contains(word)).ToList();
            if (shown is not { Count: > 0 }) { list.Show([(44f, () => Ui.Pad(Ui.Text(wrong ?? (shown is null || whose == "" && !DeckBook.Known ? "Loading" : "No Decks"), wrong is null ? Look.Muted : Look.Red2), 16, 12))]); return; }
            list.Show(shown.OrderBy(d => Answers.GetValueOrDefault(Key(d), "") != "").Select(d => (56f, (Func<Control>)(() => Row(d)))));
            Check(shown);
        }

        async void Ask()
        {
            try { await Task.WhenAll(DeckBook.Load(), CardShape.Load(game)); } catch (ApiError e) { wrong = e.Message; }
            if (!gone) List();
            try { friends = [.. (await Api.Get("/me/friends"))["friends"].Select(f => f["name"].Str).Order(StringComparer.OrdinalIgnoreCase)]; } catch (ApiError) { return; }
            if (gone || friends.Count == 0) return;
            from.Visible = true;
            from.AddChild(Ui.Select(friends.Select(f => (f, f)).Prepend(("", "My Decks")), "", Friend).Wide(150));
        }

        var find = Ui.Search("Deck Name", s => { words = s; List(); });
        close = App.Dialog("Choose Deck", Ui.Col(0, Ui.Pad(Ui.Row(8, from, find), 16, 12, 16, 10), Ui.Line(), list), 460, () => gone = true);
        List();
        Ask();
        if (!App.Touch) find.GrabFocus();
    }
}
