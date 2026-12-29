using System.Text.RegularExpressions;
using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>Brings a deck in: a Master Vault or Decks of KeyForge link, the deck's ID, or a name to search for. The server asks the website, once for each deck and each search.</summary>
static partial class ImportDialog
{
    [GeneratedRegex("[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", RegexOptions.IgnoreCase)] private static partial Regex Id();

    /// <summary>`kept` runs when a deck was added.</summary>
    public static void Open(Action kept)
    {
        Action close = () => { };
        var busy = false;
        var list = Ui.Col(0);
        var frame = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Pass };
        frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Colors.Transparent, Look.Line, 1, 1));
        frame.AddChild(list);
        var problem = Ui.Lines("", Look.Red2).Do(l => l.Visible = false);
        LineEdit input = null!;
        Button go = null!;
        bool Whole() => Id().IsMatch(input.Text);
        void Show() { go.Disabled = busy || input.Text.Trim() == ""; go.Text = busy ? Whole() ? "Importing" : "Searching" : Whole() ? "Import" : "Search"; foreach (var b in list.GetChildren().OfType<Button>()) b.Disabled = busy; }
        void Say(string text) { problem.Text = text; problem.Visible = text != ""; }

        async void Run(string text, bool whole)
        {
            if (busy || text.Trim() == "") return;
            busy = true; Say(""); Show();
            try
            {
                if (whole)
                {
                    var got = await Api.Post($"/me/import/{Catalog.Game}", new Body { ["input"] = text });
                    if (await Decklist.Keep(got["deck"]) is { } already) Say($"Deck link or ID: that deck is already in your decks as {already}.");
                    else { close(); kept(); return; }
                }
                else
                {
                    var found = await Api.Post($"/me/import/{Catalog.Game}/search", new Body { ["input"] = text });
                    if (!GodotObject.IsInstanceValid(list)) return;
                    list.Clear();
                    foreach (var m in found)
                    {
                        if (list.GetChildCount() > 0) list.AddChild(Ui.Line());
                        var (source, name, line) = (m["source"].Str, m["name"].Str, Names.DeckLine(m["line"].Str));
                        Control inside = App.Upright ? Ui.Col(0, Ui.Text(name, null, 13, 700, true), Ui.Text(line, Look.Muted, 12, 500, true)).Do(c => c.Alignment = BoxContainer.AlignmentMode.Center)
                            : Ui.Row(8, Ui.Text(name, null, 13, 700, true), Ui.Text(line, Look.Muted, 12, 500, true).Do(l => l.HorizontalAlignment = HorizontalAlignment.Right));
                        list.AddChild(Ui.Item(inside, () => Run(source, true), false, App.Upright ? 48 : 36));
                    }
                    frame.Visible = found.Count > 0;
                    if (found.Count == 0) Say("Deck name: no deck has that name. Check the spelling, or paste the link.");
                }
            }
            catch (ApiError e) { if (GodotObject.IsInstanceValid(problem)) Say(e.Message); }
            finally { busy = false; if (GodotObject.IsInstanceValid(go)) Show(); }
        }

        input = Ui.Input("", "", _ => { list.Clear(); frame.Visible = false; Say(""); Show(); });
        input.TextSubmitted += t => Run(t, Whole());
        go = Ui.Button("Search", () => Run(input.Text, Whole()), primary: true).Do(b => b.Disabled = true);
        close = App.Dialog("Import Deck", Ui.Pad(Ui.Col(8, Ui.Field("Deck Link, ID or Name", input), problem, frame, Ui.Caps("My Decks"), Ui.Button(MyDecks.Name, () => { close(); MyDecks.Open(kept); }).Do(b => b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin), Ui.Row(8, DeckPage.Credit("Deck data from Decks of KeyForge"), Ui.Space(), go)), 16, 12, 16, 16), 560);
        input.GrabFocus();
    }
}
