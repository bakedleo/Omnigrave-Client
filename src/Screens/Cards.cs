using Godot;

namespace Omnigrave.Screens;

/// <summary>The card library of a game. It stays as the player left it until Cards is pressed again on it.</summary>
public partial class Cards : Screen
{
    sealed class Shelf(ILibraryPart part) { public ILibraryPart Part => part; public double Place; }
    static readonly Dictionary<string, Shelf> Shelves = [];
    readonly string _from = Route.Now is Cards c ? c.Game : "";
    bool _built;
    Shelf? _shelf;

    public override void Build()
    {
        if (!_built)
        {
            _built = true;
            if (_from == Game) Shelves.Remove(Game);
            if (!Shelves.TryGetValue(Game, out _shelf)) { Load(); return; }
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
            await Task.WhenAll(part.Load(), CardShape.Load(Game));
            if (!IsInstanceValid(this)) return;
            Show(_shelf = Shelves[Game] = new(part));
        }
        catch (ApiError e) { if (IsInstanceValid(this)) Say(e.Message, Load); }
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
