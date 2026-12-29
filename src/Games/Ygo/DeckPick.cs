using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>Decks that were read, to choose from: the ticked ones become decks of the player's.</summary>
static class DeckPick
{
    /// <summary>The import over the list of decks.</summary>
    public static void Import(Action done)
    {
        async Task<List<string>?> Go(Func<Catalog, List<ReadDeck>> read)
        {
            var all = await Catalog.Load();
            var got = read(all);
            if (got.Count == 0) { App.Say(Codes.Nothing, true); return null; }
            App.Uncover();
            Show(all, got, done);
            return null;
        }
        Omnigrave.Screens.DeckText.Import(Codes.Placeholder, Codes.Endings, text => Go(all => Codes.Read(all, text) is { } d ? [d] : []), files => Go(all => Codes.Read(all, files)));
        _ = Catalog.Load();
    }

    static string Bare(string name) => System.Text.RegularExpressions.Regex.Replace(DeckBook.Cut(name.Trim(), 60).ToLowerInvariant(), @" \(\d+\)$", "");
    static bool Same(Zones a, Zones b) => new[] { "main", "extra", "side", "skill" }.All(p => (a.GetValueOrDefault(p) ?? []).Order().SequenceEqual((b.GetValueOrDefault(p) ?? []).Order()));

    /// <summary>A deck that was read as one to save.</summary>
    public static Deck Made(Catalog all, ReadDeck d, string line)
    {
        var formats = Session.Game(Catalog.Game)["formats"];
        var first = all.Get(d.Cover) ?? d.Zones.GetValueOrDefault("extra")?.Concat(d.Zones["main"]).Select(all.Get).FirstOrDefault(c => c is not null);
        return new() { Game = Catalog.Game, Name = d.Name, Format = formats.FirstOrDefault(f => f["id"].Str == "casual")["id"].Or(formats[0]["id"].Str), Zones = d.Zones, Line = line, Cover = first?.Image is { Length: > 0 } i ? i : null };
    }

    public static void Show(Catalog all, List<ReadDeck> decks, Action done)
    {
        var mine = DeckBook.Of(Catalog.Game).Select(d => (Name: Bare(d["name"].Str), Zones: Zones.From(d["zones"]))).ToList();
        Action close = () => { };
        var ticks = new List<(ReadDeck Deck, CheckBox Box)>();
        var go = Ui.Button("Import", null, primary: true);
        var flip = Ui.Button("None", null, size: Step.Small);
        void Count() { var n = ticks.Count(t => t.Box.ButtonPressed); go.Text = $"Import {n}"; go.Disabled = n == 0; flip.Text = n > 0 ? "None" : "All"; }
        var list = Ui.Col(0);
        foreach (var d in decks)
        {
            if (d.Name.Trim() == "") d.Name = "New Deck";
            // One that was imported before starts without its tick.
            var had = mine.Any(m => m.Name == Bare(d.Name) && Same(m.Zones, d.Zones));
            var box = new CheckBox { ButtonPressed = !had, MouseFilter = Control.MouseFilterEnum.Ignore, FocusMode = Control.FocusModeEnum.None };
            box.Toggled += _ => Count();
            ticks.Add((d, box));
            int N(string p) => d.Zones.GetValueOrDefault(p)?.Count ?? 0;
            var row = Ui.Row(10, box, Ui.Text(d.Name, null, 13, 600, true), d.Unknown.Count > 0 ? Ui.Text($"{d.Unknown.Count} Not Found", Look.Red2, 12, 600).Do(l => l.TooltipText = string.Join('\n', d.Unknown)) : null,
                had ? Ui.Muted("Imported", 12) : null, Ui.Muted($"{N("main")} / {N("extra")} / {N("side")}", 12));
            list.AddChild(Ui.Item(row, () => box.ButtonPressed = !box.ButtonPressed, false, App.Touch ? 44 : 36));
        }
        flip.Pressed += () => { var on = ticks.All(t => !t.Box.ButtonPressed); foreach (var (_, b) in ticks) b.ButtonPressed = on; };
        go.Pressed += () => App.Try(async () =>
        {
            go.Disabled = true; go.Text = "Importing";
            try
            {
                await DecksFile.Keep(ticks.Where(t => t.Box.ButtonPressed).Select(t => t.Deck).Select(d =>
                {
                    if (d.Saved is { } s) return s;
                    return Made(all, d, d.From);
                }).ToList(), kept => { foreach (var (d, b) in ticks) if (d.Name == kept.Name) b.SetPressedNoSignal(false); });
                close(); done();
            }
            finally { if (GodotObject.IsInstanceValid(go)) Count(); }
        });
        Count();
        var high = Math.Min(decks.Count * (App.Touch ? 44 : 36) + 4, App.Clear.Size.Y - 220);
        close = App.Dialog($"Import Decks", Ui.Pad(Ui.Col(12, Ui.Row(Ui.Muted(decks.Count == 1 ? "1 Deck" : $"{decks.Count} Decks"), Ui.Space(), flip), Ui.Scroll(list).High(high), Ui.Row(Ui.Space(), go)), 16, 12, 16, 16), 560);
    }
}
