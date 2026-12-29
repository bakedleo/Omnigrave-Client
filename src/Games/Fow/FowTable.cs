using Godot;
using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>
/// Joins a duel to the shared table: lays each board, says how its cards came there, and turns presses and drops into answers.
/// The screen gives it the messages in their order and shows what <see cref="Looked"/>, <see cref="Opened"/> and the panels say.
/// </summary>
public sealed class FowTable
{
    readonly FowDuel _duel;
    readonly TableView _table;
    readonly List<(string Kind, J Payload)> _news = [];
    List<Piece> _items = [];
    Dictionary<string, FowSeen> _shown = [];
    Dictionary<string, (int Seat, string Pile)> _piles = [];
    HashSet<string> _live = [];
    string _form = "-";

    /// <summary>A card to show large.</summary>
    public event Action<FowSeen>? Looked;
    /// <summary>A pile to open.</summary>
    public event Action<int, string>? Opened;
    /// <summary>The choices of one card, to show beside it.</summary>
    public event Action<string, List<FowOption>, Vector2>? Menu;
    /// <summary>Lit up from outside: a row of the resolution order, a pile.</summary>
    public List<string> Hint { get; private set; } = [];

    public FowTable(FowDuel duel, TableView table, J skin)
    {
        (_duel, _table, Skin) = (duel, table, skin);
        table.Picked += Press;
        table.Looked += key => { if (_shown.TryGetValue(key, out var c)) Looked?.Invoke(c); };
        table.Dropped = Drop;
        duel.Changed += () => Lay([], []);
    }
    public J Skin { get; }
    FowMat? Mat => _table.Layout as FowMat;

    /// <summary>Takes the form of the table that fits the window. Call it when the window changes.</summary>
    public void Fit(Vector2 field)
    {
        var form = TableView.Form(field);
        if (form == _form) return;
        _form = form;
        _table.Use(new FowMat(Skin, form));
        Lay([], [], true);
    }

    /// <summary>What happened on the way to the next board.</summary>
    public void News(IEnumerable<(string Kind, J Payload)> events) => _news.AddRange(events);

    public void View(FowBoard board, FowMoment at, bool fresh)
    {
        var (was, before) = (_duel.Board, _items);
        fresh |= was is null;
        _coming = fresh ? null : (now => FowMoves.Plan(before, now, was!, board, FowMoves.Read(_news)), FowMoves.Strikes(_news, was!.Battle));
        _fresh = fresh;
        _duel.View(board, at, fresh);
        _news.Clear();
    }
    (Func<List<Piece>, List<FowMoves.Way>> Ways, List<FowMoves.Strike> Strikes)? _coming;
    bool _fresh;

    void Lay(List<FowMoves.Way> ways, List<FowMoves.Strike> strikes, bool fresh = false)
    {
        if (_duel.Board is not { } b || Mat is not { } mat) return;
        // While an answer is on its way, and while passing goes on by itself, the cards that were lit stay as they are.
        var offers = _duel.Passing ? [] : _duel.Offers();
        if (_duel.Asked) _live = [.. offers.Keys];
        var pay = _duel.Pay;
        mat.Paying = pay is not null;
        (_items, _shown, _piles) = FowPieces.Of(_duel.Cards, b, new(_duel.Me, _duel.Watching) { Live = _live, Picked = _duel.Picked, Hint = Hint, CanCall = _duel.Call is not null, Pay = pay });
        if (_coming is { } c) { _coming = null; ways = c.Ways(_items); strikes = c.Strikes; }
        fresh |= _fresh;
        _fresh = false;
        _table.Drops = _duel.Offers().Keys.Where(k => _duel.Drops(k).Count > 0).ToDictionary(k => k, _ => new List<Spot> { Spot.Table });
        _table.Lay(FowPieces.Laid(_items, ways, strikes, fresh));
    }

    /// <summary>Lights cards up from outside.</summary>
    public void Light(List<string> keys) { if (keys.SequenceEqual(Hint)) return; Hint = keys; Lay([], []); }

    // ---- the player ----
    void Press(string key, Vector2 at)
    {
        var offers = _duel.Offers();
        // While paying, a press on a pile of stones takes the next one of it that can pay.
        if (_duel.Pay is { } pay && !offers.ContainsKey(key) && _items.Find(p => p.Key == key) is { Zone: "stone" } stone)
            key = _items.Find(p => p.Zone == "stone" && p.Side == 1 && p.Name == stone.Name && !pay.Spent.Contains(p.Key) && offers.ContainsKey(p.Key))?.Key ?? key;
        var card = _shown.TryGetValue(key, out var seen) ? seen.Key : key;
        if (offers.TryGetValue(card, out var options)) Card(card, options, at);
        else if (_piles.TryGetValue(key, out var pile)) Opened?.Invoke(pile.Seat, pile.Pile);
        else if (key == _duel.Me + "-Stone deck" && _duel.Call is { } call) _duel.Choose(call);
        else if (seen is not null && App.Touch) Looked?.Invoke(seen);
    }

    /// <summary>A card of the open question is pressed, on the table or in a panel: one answer goes out, several are asked.</summary>
    public void Card(string key, List<FowOption> options, Vector2 at)
    {
        if (options.Count == 1 && options[0].Kind != "standby" && _duel.Kind != "main") _duel.Choose(options[0]);
        else Menu?.Invoke(key, options, at);
    }

    bool Drop(string key, Spot spot, Vector2 at)
    {
        var options = _duel.Drops(key);
        if (options.Count == 0) return false;
        if (options.Count == 1) _duel.Choose(options[0]); else Menu?.Invoke(key, options, at);
        return true;
    }
}
