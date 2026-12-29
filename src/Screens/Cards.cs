using Godot;

namespace Omnigrave.Screens;

/// <summary>The card library of a game. It stays as the player left it until Cards is pressed again on it.</summary>
public partial class Cards : Screen
{
    sealed class Shelf(ILibraryPart part) { public ILibraryPart Part => part; public double Place; public string Of = ""; }
    static readonly Dictionary<string, Shelf> Shelves = [];
    readonly string _from = Route.Now is Cards c ? c.Game : "";
    bool _built;
    Shelf? _shelf;

    public override void Build()
    {
        if (!_built)
        {
            _built = true;
            Live.Updated += News;
            TreeExiting += () => Live.Updated -= News;
            if (_from == Game) Shelves.Remove(Game);
            if (!Shelves.TryGetValue(Game, out _shelf)) { Load(); return; }
            if (_shelf.Of != CardLoad.Of(Game)) { Renew(); return; }
        }
        if (_shelf is not null) Show(_shelf); else Say("Loading Cards");
    }

    void Say(string text, Action? again = null) => this.Clear().AddChild(CardLoad.Panel("Cards", text, again));

    async void Load()
    {
        Say("Loading Cards");
        try
        {
            if (Games.For(Game).Library() is not { } part) { Say("No Cards"); return; }
            var of = CardLoad.Of(Game);
            await Task.WhenAll(part.Load(), CardShape.Load(Game));
            if (!IsInstanceValid(this)) return;
            Show(_shelf = Shelves[Game] = new(part) { Of = of });
        }
        catch (ApiError e) { if (IsInstanceValid(this)) Say(e.Message, Load); }
    }

    /// <summary>New cards or pictures came while the list was open: it stays where it is.</summary>
    void News(string game, bool data, bool art) { if (game == Game && _shelf is not null) Renew(); }
    async void Renew()
    {
        var (shelf, of) = (_shelf!, CardLoad.Of(Game));
        try { await shelf.Part.Load(); shelf.Of = of; }
        catch (ApiError e) { if (IsInstanceValid(this) && GetChildCount() == 0) Say(e.Message, Renew); return; }
        if (IsInstanceValid(this) && IsInsideTree() && _shelf == shelf) Show(shelf);
    }

    void Show(Shelf shelf)
    {
        var frame = new CardLibrary(Game);
        this.Clear().AddChild(frame);
        frame.Grid.Place = shelf.Place;
        frame.TreeExiting += () => shelf.Place = frame.Grid.Place;
        shelf.Part.Fill(frame);
    }
}
