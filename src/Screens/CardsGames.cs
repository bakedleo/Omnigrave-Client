using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// What a game brings to Decks, the deck builder and Cards. One object for each game, made once. Everything the games share (the frame, the
/// grid, saving, undo, import and export windows) is in Cards*.cs and DeckBuilder*.cs beside this file.
/// </summary>
public class CardGame(string id)
{
    public string Id => id;

    /// <summary>The card library: the filters and what the card panel shows. Null while the game has none.</summary>
    public virtual ILibraryPart? Library() => null;
    /// <summary>The builder's parts for one open deck. Null while the game has none.</summary>
    public virtual IBuilderPart? Builder(DeckEditor editor) => null;

    /// <summary>The page of a deck in a game whose decks are fixed. Null: the deck builder.</summary>
    public virtual Control? DeckPage(string deck, Action back) => null;

    /// <summary>True for a game that draws its own picture of a deck instead of showing a cover card.</summary>
    public virtual bool DrawsDecks => false;
    /// <summary>That picture, in the shape of a card. Keep what was drawn: it is asked for again on each screen.</summary>
    public virtual Task<Texture2D?> DeckPicture(J deck) => Task.FromResult<Texture2D?>(null);
    /// <summary>The line under a deck's name, for a game that writes it anew.</summary>
    public virtual string DeckLine(J deck) => deck["line"].Str;
    /// <summary>The line under a card's name in the lobby.</summary>
    public virtual string CardLine(J card) => string.Join(" · ", new[] { card["type"].Str, card["id"].Str }.Where(x => x != ""));
    /// <summary>A card's text there, for a game with symbols of its own. Null: as every game writes it.</summary>
    public virtual Control? CardWords(string text) => null;

    /// <summary>What the player's style of card adds to the path of a card's picture (see <see cref="Art.Dressed"/>).</summary>
    public virtual string Dress => "";

    /// <summary>The game's import window over the list of decks. Null: only Omnigrave's own deck files.</summary>
    public virtual Action? Import(Action done) => null;
    /// <summary>Another program on the computer whose decks come in by themselves.</summary>
    public virtual IDeckSource? Source => null;
    /// <summary>One deck as a file other programs read: its ending, such as ".ydk", and its text.</summary>
    public virtual (string Ending, Func<Deck, string> Write)? DeckFile => null;
    /// <summary>The game's card back, a file of its pack, and others to pick from by name.</summary>
    public virtual string? CardBack => null;
    public virtual IReadOnlyDictionary<string, string> MoreBacks => new Dictionary<string, string>();
}

/// <summary>A game's part of the card library. It lives as long as the player's search does; Fill is called for every new frame (a turned phone, another theme, coming back).</summary>
public interface ILibraryPart
{
    /// <summary>Reads the card data. Called again when the game has new cards, before the next Fill.</summary>
    Task Load();
    void Fill(CardLibrary frame);
}

/// <summary>A game's part of the deck builder. The same rules as <see cref="ILibraryPart"/>.</summary>
public interface IBuilderPart
{
    /// <summary>Reads the card data. Called before the deck is opened, and again when the game has new cards, before the next Fill.</summary>
    Task Load();
    /// <summary>The deck is there. Called once.</summary>
    void Opened() { }
    /// <summary>The picture key and the line a deck is saved with. A null line leaves the saved one.</summary>
    (string? Cover, string? Line) Face(Zones zones);
    /// <summary>Changes the parts of a deck that is opened, such as one saved before the game had all of them.</summary>
    Zones Open(Zones zones) => zones;
    void Fill(DeckFrame frame);
    /// <summary>The first widths of the three panels, as shares.</summary>
    (float Card, float Cards, float Deck) Widths => (1, 2, 2);
    /// <summary>One thing the rules say against the deck, for a game whose texts hold symbols.</summary>
    Control Problem(string text) => Ui.Lines(text, Look.Red2, 12, 600);
    /// <summary>What the import window says it takes, and the endings of the files it opens.</summary>
    string Placeholder => "Deck List";
    string[] Endings => [".txt"];
    /// <summary>Reads pasted text into the deck. Returns what named no card, or null when nothing was read (say why with App.Say).</summary>
    Task<List<string>?> Read(string text) => Task.FromResult<List<string>?>(null);
    /// <summary>The same for opened files. A game that takes several decks at once goes on by itself and returns null.</summary>
    Task<List<string>?> Read(List<CardFile> files) => Read(files[0].Text);
    /// <summary>The deck as text, in each form it can be exported in.</summary>
    List<DeckForm> Write() => [];
}

/// <summary>One way to write a deck as text. `Ending` is that of the file it is saved as; empty: it is only copied.</summary>
public sealed record DeckForm(string Name, string Text, string Ending = "");

public static class Games
{
    // One line for each game.
    static readonly Dictionary<string, Func<CardGame>> Lines = new()
    {
        ["keyforge"] = () => new Omnigrave.Games.KeyForge.KeyForgeGame(),
        ["ygo"] = () => new Omnigrave.Games.Ygo.YgoGame(),
        ["fow"] = () => new Omnigrave.Games.Fow.FowGame(),
    };
    static readonly Dictionary<string, CardGame> Made = [];
    public static CardGame For(string id) => Made.TryGetValue(id, out var had) ? had : Made[id] = Lines.TryGetValue(id, out var make) ? make() : new CardGame(id);
}
