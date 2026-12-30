using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// One open deck. It checks the deck a moment after each change, saves it by itself, keeps the steps for undo and never loses a change: one
/// made while a save is on its way is saved right after, a refused save is tried again, also after the player went elsewhere, and what the
/// server doesn't have yet lies on the disk, for the next start of the app.
/// </summary>
public sealed class DeckEditor
{
    public enum Kept { Saved, Saving, Unsaved, Failed }
    sealed record State(string Name, string Format, Zones Zones);

    readonly List<State> _back = [], _ahead = [];
    State _now = new("", "", []);
    string _field = "";
    ulong _when;
    int _run;
    long _rev;
    bool _dirty, _saving;
    string _draft = "";

    public string Game { get; }
    public Deck Deck { get; private set; }
    /// <summary>What the game's rules say: problems [{code, text, zoneId, cardId}] and unscripted [ids]. Empty until they answered.</summary>
    public J Check { get; private set; }
    /// <summary>The same in words. Cards the game doesn't have are counted instead of listed by their numbers.</summary>
    public IEnumerable<string> Wrongs
    {
        get
        {
            var all = Check["problems"].Select(p => p["text"].Str).ToList();
            if (all.Count(DeckBook.Missing) is > 0 and var n) yield return n == 1 ? "1 Card Not Found" : $"{n} Cards Not Found";
            foreach (var text in all.Where(t => !DeckBook.Missing(t))) yield return text;
        }
    }
    public Kept Status { get; private set; } = Kept.Saved;
    /// <summary>Why the last save was refused.</summary>
    public string Failure { get; private set; } = "";
    public bool CanUndo => _back.Count > 0;
    public bool CanRedo => _ahead.Count > 0;
    /// <summary>Set by the frame: the game's picture and line for the deck, and its change to a deck that is opened.</summary>
    public Func<Zones, (string? Cover, string? Line)> Face = _ => (null, null);
    public Func<Zones, Zones> Opening = z => z;

    /// <summary>The cards, the name or the format changed.</summary>
    public event Action? Changed;
    /// <summary>The check, the save or what undo can do changed.</summary>
    public event Action? Noted;
    /// <summary>The deck got its first id, or another one.</summary>
    public event Action<string>? Renamed;

    public DeckEditor(string game)
    {
        Game = game;
        var formats = Session.Game(game)["formats"];
        var first = formats.FirstOrDefault(f => f["isDefault"].Bool);
        Deck = new() { Game = game, Format = (first.None ? formats[0] : first)["id"].Str };
        Start();
    }

    /// <summary>The parts of a deck as the game has them: id, name, min, max, fixed.</summary>
    public J Parts => Session.Game(Game)["zones"];
    public J Formats => Session.Game(Game)["formats"];
    public List<string> Part(string zone) => Deck.Zones.TryGetValue(zone, out var had) ? had : [];
    public string PartName(string zone) => Parts.FirstOrDefault(z => z["id"].Str == zone)["name"].Or(zone);

    /// <summary>Opens a saved deck. False when it is gone.</summary>
    public bool Open(string id)
    {
        var d = DeckBook.Get(id);
        if (d.None || d["game"].Str != Game) return false;
        Deck = Deck.From(d);
        Deck.Zones = Opening(Deck.Zones);
        _rev = d["rev"].Long;
        Start();
        _ = Rules(++_run);
        Changed?.Invoke();
        return true;
    }

    /// <summary>What is wrong with a new deck, too: it shows from the start.</summary>
    public void Ask() => _ = Rules(_run);

    void Start() { _back.Clear(); _ahead.Clear(); _now = Now(); _field = ""; _dirty = false; Status = Kept.Saved; }
    State Now() => new(Deck.Name, Deck.Format, new(Deck.Zones));

    // ---- changes ----
    public void Add(string zone, string id, int copies = 1) { for (var i = 0; i < copies; i++) Deck.Zones.Part(zone).Add(id); Touch(); }
    /// <summary>Takes the last copy out of a part.</summary>
    public void Remove(string zone, string id) { if (Take(zone, id)) Touch(); }
    public void Move(string from, string to, string id) { if (!Take(from, id)) return; Deck.Zones.Part(to).Add(id); Touch(); }
    /// <summary>Other cards, all parts at once.</summary>
    public void Set(Zones zones) { Deck.Zones = new(zones); Touch(); }
    public void SetFormat(string id) { if (id == Deck.Format) return; Deck.Format = id; Touch(); }
    public void SetName(string name) { Deck.Name = name; Touch("name"); }

    /// <summary>Puts in the cards of a deck that was read. Asks first when there are cards already; false when the answer is no.</summary>
    public async Task<bool> Replace(Zones zones, string name = "")
    {
        if (Deck.Zones.Cards > 0 && !await CardAsk.Yes("Replace the cards in this deck?", "Replace")) return false;
        if (name != "") Deck.Name = DeckBook.Cut(name, 60);
        Set(zones);
        return true;
    }

    bool Take(string zone, string id)
    {
        if (!Deck.Zones.TryGetValue(zone, out var ids)) return false;
        var at = ids.LastIndexOf(id);
        if (at < 0) return false;
        ids.RemoveAt(at);
        return true;
    }

    /// <summary>Call after changing `Deck` directly. Changes of the same field close together are one step for undo.</summary>
    public void Touch(string field = "")
    {
        var t = Time.GetTicksMsec();
        if (field == "" || field != _field || t - _when > 1500) { _back.Add(_now); if (_back.Count > 400) _back.RemoveAt(0); }
        _field = field; _when = t;
        _ahead.Clear();
        _now = Now();
        Went();
    }

    /// <summary>Whether the deck is still the one the server has at `rev`.</summary>
    internal bool Knows(long rev) => _rev == rev;

    public void Undo() => Step(_back, _ahead);
    public void Redo() => Step(_ahead, _back);
    void Step(List<State> from, List<State> to)
    {
        if (from.Count == 0) return;
        to.Add(_now);
        _now = from[^1];
        from.RemoveAt(from.Count - 1);
        _field = "";
        (Deck.Name, Deck.Format, Deck.Zones) = (_now.Name, _now.Format, new(_now.Zones));
        Went();
    }

    void Went()
    {
        _dirty = true;
        Status = Kept.Unsaved;
        Changed?.Invoke();
        Noted?.Invoke();
        _ = Soon(++_run);
    }

    static async Task Wait(double seconds) => await App.It.ToSignal(App.It.GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    async Task Soon(int run)
    {
        await Wait(.25);
        if (run != _run) return;
        _ = Rules(run);
        await Wait(.1);
        if (run == _run) await Save();
    }

    async Task Rules(int run)
    {
        try
        {
            var said = await Api.Post($"/games/{Game}/check", new Body { ["name"] = Deck.Name, ["format"] = Deck.Format, ["zones"] = Lean(Deck.Zones) });
            if (run != _run) return;
            Check = said;
            Noted?.Invoke();
        }
        catch (ApiError) { }
    }

    // ---- saving ----
    static Zones Lean(Zones z) => new(z.Where(p => p.Value.Count > 0));

    /// <summary>Saves what is there now, and goes on until the server has it. Needs no screen.</summary>
    public async Task Save()
    {
        if (_saving || !_dirty) return;
        _saving = true;
        Drafts.Open.Add(this);
        var pause = 2.0;
        while (_dirty)
        {
            _dirty = false;
            Status = Kept.Saving;
            Noted?.Invoke();
            var now = Deck.Copy();
            if (now.Name.Trim() == "") now.Name = "Deck";
            now.Zones = Lean(now.Zones);
            var (cover, line) = Face(now.Zones);
            now.Cover = cover;
            if (line is not null) now.Line = line;
            _draft = Drafts.Keep(_draft, now, _rev);
            try
            {
                var saved = now.Id == "" ? await DeckBook.Create(now) : await DeckBook.Save(now, _rev);
                _rev = saved["rev"].Long;
                var id = saved["id"].Str;
                if (now.Id != "" && id != now.Id && Deck.Name == now.Name) Deck.Name = saved["name"].Str;
                var other = Deck.Id != id;
                (Deck.Id, Deck.Cover, Deck.Line) = (id, now.Cover, now.Line);
                if (!_dirty) { Status = Kept.Saved; Drafts.Drop(_draft); _draft = ""; }
                if (other) Renamed?.Invoke(id);
            }
            catch (ApiError e)
            {
                _dirty = true;
                if (Status != Kept.Failed && e.Message != Failure) App.Say($"Deck not saved: {e.Message}", true);
                Failure = e.Message; Status = Kept.Failed;
                Noted?.Invoke();
                // Signed out: the draft waits on the disk for the next start.
                if (!Session.In) break;
                await Wait(pause);
                pause = Math.Min(pause * 2, 60);
                continue;
            }
            Failure = "";
        }
        _saving = false;
        Drafts.Open.Remove(this);
        Noted?.Invoke();
    }

    /// <summary>A change that has not been sent yet goes to the disk at once: the app may be closed.</summary>
    internal void Flush() { if (!_dirty) return; var now = Deck.Copy(); now.Zones = Lean(now.Zones); _draft = Drafts.Keep(_draft, now, _rev); }
    /// <summary>For a deck that is open: whether something of it is still on its way.</summary>
    public bool Waits => _dirty || _saving;
}

/// <summary>Decks whose last change the server doesn't have yet, as files.</summary>
static class Drafts
{
    const string Folder = "user://drafts";
    /// <summary>Decks that are being saved, also after their screen closed.</summary>
    internal static readonly HashSet<DeckEditor> Open = [];
    static bool _sent;

    internal static string Keep(string name, Deck d, long rev)
    {
        if (name == "") name = Guid.NewGuid().ToString("N");
        DirAccess.MakeDirRecursiveAbsolute(Folder);
        using var f = FileAccess.Open($"{Folder}/{name}.json", FileAccess.ModeFlags.Write);
        f?.StoreString(J.Text(new Body { ["who"] = Session.Me["id"].Str, ["server"] = Api.Server, ["rev"] = rev, ["deck"] = d.ToJ() }));
        return name;
    }
    internal static void Drop(string name) { if (name != "") DirAccess.RemoveAbsolute($"{Folder}/{name}.json"); }
    internal static DeckEditor? Of(string id) => Open.FirstOrDefault(e => e.Deck.Id == id);

    /// <summary>Sends what an earlier run of the app could not. Once.</summary>
    internal static async Task Send()
    {
        if (_sent) return;
        _sent = true;
        if (!DirAccess.DirExistsAbsolute(Folder)) return;
        foreach (var file in DirAccess.GetFilesAt(Folder))
        {
            J had;
            try { had = J.File($"{Folder}/{file}"); } catch (System.Text.Json.JsonException) { had = default; }
            if (had.None) { DirAccess.RemoveAbsolute($"{Folder}/{file}"); continue; }
            if (had["who"].Str != Session.Me["id"].Str || had["server"].Str != Api.Server) continue;
            var deck = Deck.From(had["deck"]);
            try
            {
                var there = DeckBook.Get(deck.Id);
                // Deleted meanwhile: it stays deleted. Saved after all, though the answer was lost: nothing to do.
                if (deck.Id != "" && there.None || !there.None && there["name"].Str == deck.Name && there["format"].Str == deck.Format && Zones.From(there["zones"]).Same(deck.Zones)) { DirAccess.RemoveAbsolute($"{Folder}/{file}"); continue; }
                if (deck.Id == "") { deck.Name = DeckBook.FreeName(deck.Game, deck.Name); await DeckBook.Create(deck); } else await DeckBook.Save(deck, had["rev"].Long);
                DirAccess.RemoveAbsolute($"{Folder}/{file}");
            }
            catch (ApiError) { _sent = false; }
        }
    }
}

public static class CardAsk
{
    /// <summary>App.Ask as something to wait for.</summary>
    public static Task<bool> Yes(string question, string yes)
    {
        var said = new TaskCompletionSource<bool>();
        Action close = () => { };
        close = App.Dialog(null, Ui.Pad(Ui.Col(16, Ui.Lines(question, null, 14, 600), Ui.Row(Ui.Space(), Ui.Button("Cancel", () => close()), Ui.Button(yes, () => { said.TrySetResult(true); close(); }, primary: true))), 16, 16), 380, () => said.TrySetResult(false));
        return said.Task;
    }
}
