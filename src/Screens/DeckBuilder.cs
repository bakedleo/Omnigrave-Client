using Godot;

namespace Omnigrave.Screens;

/// <summary>Card, library and deck side by side. Parts[0] is the deck's id; without one a new deck starts, which is saved with its first change.</summary>
public partial class DeckBuilder : Screen
{
    /// <summary>An open deck with the game's part: it outlives the screen, so that the player finds it as they left it.</summary>
    sealed class Desk(DeckEditor editor, IBuilderPart part) { public DeckEditor Editor => editor; public IBuilderPart Part => part; public double Place; public bool Ready; public string Of = ""; }
    static readonly Dictionary<string, Desk> Desks = [];
    Desk? _desk;
    bool _built;

    /// <summary>The deck to come back to when the player returns to Decks from elsewhere. Empty: the list.</summary>
    public static string Resting(string game) => Desks.TryGetValue(game, out var d) ? d.Editor.Deck.Id : "";
    /// <summary>The player went back to the list of decks.</summary>
    public static void Close(string game) => Desks.Remove(game);
    /// <summary>Lets go of a deck that was deleted, or changed by another window.</summary>
    internal static void Forget(string deck) { foreach (var (g, d) in Desks.ToList()) if (d.Editor.Deck.Id == deck) Desks.Remove(g); }

    public override void Build()
    {
        if (Parts.Length > 0 && Games.For(Game).DeckPage(Parts[0], () => { Close(Game); Route.Go($"/{Game}/decks"); }) is { } page) { this.Clear().AddChild(page); return; }
        if (!_built)
        {
            _built = true;
            Live.Updated += News;
            TreeExiting += () => Live.Updated -= News;
            var id = Parts.Length > 0 && Parts[0] != "new" ? Parts[0] : "";
            if (Desks.TryGetValue(Game, out var had) && id != "" && had.Editor.Deck.Id == id && had.Ready && (had.Editor.Waits || had.Editor.Knows(DeckBook.Get(id)["rev"].Long))) _desk = had;
            else { Desks.Remove(Game); Load(id); return; }
            if (_desk.Of != CardLoad.Of(Game)) { Renew(); return; }
        }
        if (_desk is { Ready: true }) Show(_desk); else Say("Loading Cards");
    }

    void Say(string text, Action? again = null) => this.Clear().AddChild(CardLoad.Panel("Deck", text, again));

    async void Load(string id)
    {
        Say("Loading Cards");
        try
        {
            await Task.WhenAll(DeckBook.Load(), CardShape.Load(Game));
            // Still on its way to the server from the last time: go on with that one.
            var editor = Drafts.Of(id) ?? new DeckEditor(Game);
            if (Games.For(Game).Builder(editor) is not { } part) { Say("No Deck Builder"); return; }
            var of = CardLoad.Of(Game);
            await part.Load();
            if (!IsInstanceValid(this)) return;
            editor.Face = part.Face; editor.Opening = part.Open;
            if (id != "" && editor.Deck.Id != id && !editor.Open(id)) { App.Say("This deck is gone", true); Route.Go($"/{Game}/decks"); return; }
            if (editor.Check.None) editor.Ask();
            part.Opened();
            _desk = Desks[Game] = new(editor, part) { Ready = true, Of = of };
            Show(_desk);
        }
        catch (ApiError e) { if (IsInstanceValid(this)) Say(e.Message, () => Load(id)); }
    }

    /// <summary>New cards or pictures came while the deck was open: it stays as it is, with its changes.</summary>
    void News(string game, bool data, bool art) { if (game == Game && _desk is not null) Renew(); }
    async void Renew()
    {
        var (desk, of) = (_desk!, CardLoad.Of(Game));
        try { await desk.Part.Load(); desk.Of = of; }
        catch (ApiError e) { if (IsInstanceValid(this) && GetChildCount() == 0) Say(e.Message, Renew); return; }
        if (IsInstanceValid(this) && IsInsideTree() && _desk == desk) Show(desk);
    }

    void Show(Desk desk)
    {
        var frame = new DeckFrame(desk.Editor, desk.Part);
        this.Clear().AddChild(frame);
        frame.Grid.Place = desk.Place;
        frame.TreeExiting += () => desk.Place = frame.Grid.Place;
        desk.Part.Fill(frame);
    }

    public override bool Leave() { _desk?.Editor.Flush(); return true; }
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest || what == NotificationApplicationPaused) _desk?.Editor.Flush(); }
}

/// <summary>What a card screen shows while its data is on the way, or when it could not be had.</summary>
static class CardLoad
{
    /// <summary>Which data of the game is the newest.</summary>
    public static string Of(string game) => $"{Session.Game(game)["version"].Str} {Session.Game(game)["dataVersion"].Str}";

    public static Control Panel(string title, string text, Action? again) => Ui.Pad(Ui.Panel(title, new CenterContainer().With(Ui.Col(12, Ui.Muted(text, 14), again is null ? null : Ui.Button("Try Again", again).Do(b => b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter)))),
        App.Upright ? 0 : 16, 6, App.Upright ? 0 : 16, App.Upright ? 0 : 16).Fill();
}
