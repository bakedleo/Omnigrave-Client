using Godot;
using Omnigrave.Tables;

namespace Omnigrave.Duel;

/// <summary>An answer the player can give: what it does, its words, and the card or place it points at.</summary>
public sealed record Option(int Id, string Kind, string Label, string Target);

/// <summary>An open question.</summary>
public sealed class Prompt(J body)
{
    public readonly J Body = body;
    public readonly int Id = body["promptId"].Int;
    public readonly string Kind = body["kind"].Str;
    public readonly int Min = body["min"].Int, Max = body["max"].Int;
    public readonly List<Option> Options = [.. body["options"].Select(o => new Option(o["id"].Int, o["kind"].Str, o["label"].Str, o["target"].Str))];
    public bool Many => Max != 1;
    public Option? Of(string kind) => Options.Find(o => o.Kind == kind);
}

/// <summary>A step of the phase tracker. `Go` leads there; null when it can't now.</summary>
public sealed record Phase(string Name, string Icon, bool On, Action? Go = null);
/// <summary>A line of the duel log. `Seq` is the event it tells of.</summary>
public sealed record LogLine(long Seq, string Text, bool Turn = false);
/// <summary>A card in a choice window: its option, picture (or a control of the game's own), name, and where it is.</summary>
public sealed record Choice(Option Option, string Image, string Name, string Place, Func<Control>? Face = null, string? Look = null, IReadOnlyList<Option>? Copies = null);
/// <summary>A pile that is open in a window.</summary>
public sealed record OpenPile(int Seat, string Pile);

/// <summary>
/// What a game brings to the duel screen: how its boards are read and laid, its words and its extra panels. One object for each open duel.
/// The screen keeps the connection, the question, the pace, the plates, the rail, undo, chat, the log and the end.
/// Whatever changes something that shows calls <see cref="DuelScreen.Change"/>.
/// </summary>
public abstract class DuelGame
{
    public DuelScreen Duel { get; internal set; } = null!;
    public int Me => Duel.Me;
    public Prompt? Prompt => Duel.Prompt;

    /// <summary>Reads what the game needs: cards, skin. Called once, before anything else.</summary>
    public abstract Task Load();
    /// <summary>The path of the card back.</summary>
    public virtual string Back => "";

    // ---- boards ----
    /// <summary>A board from the server, in the game's own form. It is never changed afterwards.</summary>
    public virtual object Read(J board) => board;
    /// <summary>The events this seat got, tidied: each once.</summary>
    public virtual List<J> Events(List<J> got) => got;
    /// <summary>One view may hold several things that should be seen one after another. The last step is `after`.</summary>
    public virtual List<(object Board, List<J> News)> Steps(object before, List<J> news, object after) => [(after, news)];
    /// <summary>
    /// Everything on the table for this board, with what the player can do now. `before` and `news` are set when the board is new: then the
    /// ways of the cards, blows and effects belong in it too. Without them only marks have changed.
    /// </summary>
    public abstract Laid Lay(object board, object? before, List<J> news);
    /// <summary>How long the table needs to show it, in milliseconds at speed 1.</summary>
    public virtual float Takes(List<J> news, Laid laid) => TableView.TravelTime(laid.Moves.Count(m => !m.Quiet)) + (laid.Blows.Count > 0 ? TableView.StrikeTime : 0);
    /// <summary>The kind of table this board needs. A new word builds the table anew.</summary>
    public virtual string Kind(object board) => "";
    /// <summary>`form` is "tall", "low" or "wide" on a phone or tablet, else empty.</summary>
    public abstract TableLayout Layout(object board, string form);
    /// <summary>A new board is on the table. `news` led to it.</summary>
    public virtual void Shown(object board, object? before, List<J> news) { }
    /// <summary>Events are played out now, with the board they lead to coming next: for sounds.</summary>
    public virtual void News(List<J> news) { }

    // ---- questions ----
    /// <summary>A question is open. True: the game has answered it already.</summary>
    public virtual bool Asked(Prompt prompt) => false;
    public virtual void Sent() { }
    /// <summary>Something that shows has changed, such as a menu that closed or an undo that was asked: called before all is drawn anew.</summary>
    public virtual void Changed() { }
    /// <summary>The connection is gone, or another duel begins: forget plans.</summary>
    public virtual void Lost() { }

    // ---- the table ----
    /// <summary>A card, pile or back was clicked.</summary>
    public virtual void Pick(string key, Vector2 at) { }
    /// <summary>An open place was clicked.</summary>
    public virtual void Place(Spot spot) { }
    /// <summary>Where each card of the own hand may go now.</summary>
    public virtual Dictionary<string, List<Spot>>? Drops() => null;
    /// <summary>The player has just chosen this answer.</summary>
    public virtual void Chosen(Option o) { }
    /// <summary>How high the questions of this game usually are on a phone held upright.</summary>
    public virtual float AskRoom => 88;
    /// <summary>A hand card was let go on one of them. True: it lies there until the game follows.</summary>
    public virtual bool Drop(string key, Spot on, Vector2 at) => false;
    /// <summary>What the preview shows for a card of the table, or null when it tells nothing (a hidden card).</summary>
    public virtual object? LookAt(string key) => null;

    // ---- panels ----
    public virtual int Life(int seat) => 0;
    public virtual int FullLife => 8000;
    public virtual string LifeName => "LP";
    /// <summary>How the duel stands, in a replay's title: the viewer's side first.</summary>
    public virtual string Score => $"{Life(Me):N0} · {Life(1 - Me):N0} {LifeName}";
    /// <summary>Below the life in a player's plate. Return true when the game fills the whole plate itself, life included.</summary>
    public virtual bool Plate(int seat, VBoxContainer box) => false;
    /// <summary>A plate that stays between paints, for one with motion of its own: the whole of it, name included. The game keeps it and brings it up to date here. `time`: what is left on the clock, or empty.</summary>
    public virtual Control? OwnPlate(int seat, bool flat, bool away, string time, bool runs) => null;
    /// <summary>Whose turn it is and which one, for a game whose steps go through several.</summary>
    public virtual int TurnSeat => Duel.View["turnSeat"].IntOr(-1);
    public virtual int Turn => Duel.View["turn"].Int;
    /// <summary>No question is open because the player's own answer plays out: nobody is waited for.</summary>
    public virtual bool Busy => false;
    /// <summary>The question panel has nothing to say beyond the cards: it hides.</summary>
    public virtual bool Quiet => false;
    /// <summary>What the question panel holds while a question is open.</summary>
    public virtual void Question(VBoxContainer box) { }
    /// <summary>The game has a side deck: cards change places between two games of a match.</summary>
    public virtual bool Sides => true;
    /// <summary>The rail's width for a window `w` wide.</summary>
    public virtual float RailWide(float w) => Math.Clamp(w * .165f, App.Touch ? 266 : 238, 324);
    /// <summary>The width of a player's plate on the table, `w` wide.</summary>
    public virtual float PlateWide(float w) => Math.Clamp(w * .14f, 154, 195);
    /// <summary>Nothing waits to resolve in this game: the rail shows the duel log instead of the resolution order.</summary>
    public virtual bool LogInRail => false;
    /// <summary>The previewed card: picture, name, line, text. `box` scrolls.</summary>
    public abstract void Preview(VBoxContainer box, object? look);
    /// <summary>The large picture of the previewed card, for Zoom. Empty: no button.</summary>
    public virtual string PreviewImage(object? look) => "";
    /// <summary>More buttons in the preview's title, such as Other Side.</summary>
    public virtual void PreviewHead(HBoxContainer row, object? look) { }
    /// <summary>What waits to resolve: how many, and a line for each (see <see cref="DuelScreen.OrderLine"/>), the next one first.</summary>
    public virtual int Waiting => 0;
    public virtual void Order(VBoxContainer box) { }
    /// <summary>A section between the preview and the resolution order, or null.</summary>
    public virtual Control? Section() => null;
    /// <summary>Pass Until: at the rail's foot, or `small` in a phone's question panel. Null: nothing to pass.</summary>
    public virtual Control? Passing(bool small) => null;
    public virtual List<Phase> Phases() => [];
    /// <summary>Ends the turn; null while it can't end.</summary>
    public virtual Action? EndTurn => null;
    public virtual string EndName => "End Turn";
    public virtual LogLine? Line(J news) => null;
    /// <summary>A layer over the table for the game's own drawing. It gets the pointer only where its controls stop it.</summary>
    public virtual Control? Over() => null;

    // ---- windows ----
    /// <summary>The window that asks for cards off the table (<see cref="DuelScreen.Choose"/>), or null when the table is enough.</summary>
    public virtual Control? Window() => null;
    /// <summary>The window of an open pile (<see cref="DuelScreen.PileWindow"/>), or null when it is empty.</summary>
    public virtual Control? Pile(OpenPile pile) => null;
    /// <summary>The lines of the open card menu (<see cref="DuelScreen.Focus"/>).</summary>
    public virtual IEnumerable<Control> Menu(string key) => [];
    public virtual string MenuName(string key) => "";
    /// <summary>More rows for the View panel and the Arena menu.</summary>
    public virtual IEnumerable<Control> ViewRows() => [];
    /// <summary>Puts what those rows set back to how it was at first.</summary>
    public virtual void ViewReset() { }
    public virtual IEnumerable<Control> ArenaRows() => [];
    /// <summary>Escape: close what only the game has open. True when there was something.</summary>
    public virtual bool Close() => false;
    /// <summary>The right mouse button was clicked, on the table or beside it. True: something was taken back.</summary>
    public virtual bool TakeBack() => false;
    /// <summary>A key the screen has no use for.</summary>
    public virtual bool KeyDown(Key key) => false;
}

public static class DuelGames
{
    // One line for each game.
    static readonly Dictionary<string, Func<DuelGame>> Lines = new()
    {
        ["ygo"] = () => new Games.Ygo.YgoDuel(),
        ["fow"] = () => new Games.Fow.FowRules(),
        ["keyforge"] = () => new Games.KeyForge.KeyForgeDuel(),
    };
    public static IReadOnlyCollection<string> All => Lines.Keys;
    public static DuelGame? For(string game) => Lines.TryGetValue(game, out var make) ? make() : null;
}
