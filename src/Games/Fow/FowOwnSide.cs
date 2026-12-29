using Godot;
using Omnigrave.Screens;
using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>How the player arranges the own side of the field: stacks, tidying, a layout to come back to, and showing it to the other player.</summary>
public sealed partial class FowRules
{
    static string _tidyBy = "position";
    static bool _isolate;
    Dictionary<string, Vector2>? _kept;

    // ---- stacks ----
    /// <summary>What the menu of a card offers for its stack: "Stack" when a part of it lies apart, "Separate" when not.</summary>
    string Together(string key) => Duel.Watching || D.Pay is not null || _mat is null ? "" : _mat.Apart(key) switch { true => "Stack", false => "Separate", _ => "" };
    IEnumerable<Control> StackRow(string key)
    {
        if (Together(key) is not { Length: > 0 } word) return [];
        return [Ui.Item(Ui.Text(word, null, 13, 600), () => { Stack(key, word == "Stack"); Duel.CloseFocus(); }, false, 34)];
    }
    void Stack(string key, bool join) { _mat!.Stack(key, join); Sound.Play(join ? "stack" : "separate"); Moved(); }

    /// <summary>A dragged card was let go.</summary>
    void Laid_(FowMat.Landing how)
    {
        if (how == FowMat.Landing.Joined) Sound.Play("stack"); else if (how != FowMat.Landing.Back) Sound.Play("drop");
        if (how == FowMat.Landing.Back) Duel.Mark(); else Moved();
    }
    void Moved() { _mat!.Settle(); Duel.Mark(); Share(); }

    /// <summary>After each board: what left the field is forgotten, and the chase alone stays bright when the player wants that.</summary>
    void Arrange()
    {
        _mat!.Tend(_items);
        if (Share_ != (_told is not null)) Share();
        else if (_told is { } t && t != Now_) { _told = null; _mat.Theirs([]); Share(); }
        if (!_isolate || D.Board!.Chase.Count == 0) return;
        var aimed = _items.SelectMany(p => p.Links).ToHashSet();
        for (var i = 0; i < _items.Count; i++)
            if (_items[i] is { Zone: "field" or "stone", Picked: false, Hint: false, Attacking: false, Defending: false, Steps.Count: 0 } p && !aimed.Contains(p.Key)) _items[i] = p with { Dim = true };
    }

    public override IEnumerable<Control> ArenaRows()
    {
        if (_mat is null) yield break;
        if (!Duel.Watching)
        {
            yield return Ui.Row(6, Ui.Button("Tidy My Side", () => { _mat.Tidy(_tidyBy, k => _shown.GetValueOrDefault(k) is { } c ? D.Cards.Get(c.Id)?.Type ?? "" : ""); Moved(); }).Grow(),
                Ui.Select([("position", "Position"), ("type", "Card Type"), ("ready", "Ready First")], _tidyBy, by => _tidyBy = by).Do(s => { s.TooltipText = App.Touch ? "" : "Tidy By"; s.CustomMinimumSize = new(124, 30); s.SizeFlagsHorizontal = Control.SizeFlags.Fill; }));
            Button recall = null!;
            yield return Ui.Row(6, Ui.Button("Save Layout", () => { _kept = _mat.Capture(); recall.Disabled = false; }).Grow(),
                (recall = Ui.Button("Recall Layout", () => { _mat.Recall(_kept!); Moved(); })).Grow().Do(b => b.Disabled = _kept is null));
        }
        yield return Line_("Isolate Chase", Ui.Switch(_isolate, v => { _isolate = v; Duel.Mark(); }));
        if (!Duel.Watching) yield return Line_("Share Layout", Ui.Switch(Share_, v => { Flag("share", () => { }, v); Share(); }));
        static Control Line_(string name, Control c) { c.CustomMinimumSize = new(38, 30); c.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; return Ui.Row(12, Ui.Text(name, null, 12).Do(l => l.Grow()), c); }
    }

    // ---- sharing: both players see where the other one put the own cards, once both want that ----
    static bool Share_ => Flag("share", false);
    /// <summary>The game and the undos the places belong to. Older ones are never shown.</summary>
    (int Game, int Rewinds) Now_ => (Duel.View["game"].Int, Duel.View["rewinds"].Int);
    (int Game, int Rewinds)? _told;
    bool _waits;

    async void Share()
    {
        if (Duel.Watching || !Share_ && _told is null || _waits) return;
        if (Share_ && _told is null) { Play.Got -= Told; Play.Got += Told; }
        _waits = true;
        // Not more often than the server wants them.
        await Task.Delay(160);
        _waits = false;
        if (!GodotObject.IsInstanceValid(Duel) || !Duel.IsInsideTree() || Duel.Over is not null) return;
        var on = Share_;
        _told = on ? Now_ : null;
        if (!on) { Play.Got -= Told; _mat!.Theirs([]); Duel.Mark(); }
        try
        {
            await Play.Ask("duel.layout.set", new Body
            {
                ["roomId"] = Duel.Room, ["game"] = Now_.Game, ["rewinds"] = Now_.Rewinds, ["enabled"] = on,
                ["positions"] = on ? _mat!.Shared().Select(p => new Body { ["key"] = p.Key, ["x"] = p.At.X, ["y"] = p.At.Y }).ToList() : new List<Body>()
            });
        }
        catch (ApiError) { }
    }

    void Told(string type, J body)
    {
        if (!GodotObject.IsInstanceValid(Duel) || !Duel.IsInsideTree()) { Play.Got -= Told; return; }
        if (type != "duel.layout" || _told != Now_ || body["roomId"].Str != Duel.Room || (body["game"].Int, body["rewinds"].Int) != Now_ || body["seat"].Int == Me) return;
        _mat!.Theirs([.. body["positions"].Select(p => (p["key"].Str, new Vector2(p["x"].F, p["y"].F)))]);
        Duel.Mark();
    }
}
