using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Duel;

// The duel log in the rail, for games in which nothing waits to resolve (DuelGame.LogInRail), and its lines, also those of the log's window.
public partial class DuelScreen
{
    VBoxContainer? _logLines;
    ScrollContainer? _logScroll;
    int _logged;
    bool _follows = true;
    J _loggedOver;
    readonly HashSet<long> _whyOpen = [];

    Label? Games() => _state["bestOf"].IntOr(1) > 1 ? Ui.Text($"G{View["game"].Int} · {_state["wins"][Me].Int}-{_state["wins"][1 - Me].Int}", Look.Gold, 12, 600) : null;

    /// <summary>The log's lines from this event on. Once the duel is over a bot says why it made each move.</summary>
    void AddLines(VBoxContainer box, int from)
    {
        var reasons = Over is { } o && o["reasons"].IsList ? o["reasons"].ToList() : [];
        foreach (var e in Log.Skip(from))
            if (Rules.Line(e) is { } l)
            {
                if (l.Turn) { box.AddChild(Ui.Pad(Ui.Caps(l.Text, Look.Gold), 0, 5, 0, 1)); continue; }
                var text = Ui.Lines(l.Text, Look.Muted, 12);
                var at = reasons.FindIndex(r => l.Seq >= r["from"].Long && l.Seq <= r["to"].Long);
                box.AddChild(at < 0 ? text : Reasoned(text, reasons[at], l.Seq));
                if (at >= 0) reasons.RemoveAt(at);
            }
    }

    Control Reasoned(Label text, J reason, long seq)
    {
        var others = reason["others"].IsList ? string.Join(", ", reason["others"].Strings) : "";
        var told = Boxed(LookTheme.Pad(new StyleBoxFlat { BgColor = Look.Wash, BorderColor = Look.Gold, BorderWidthLeft = 2 }, 8, 5), Ui.Col(2, Ui.Lines(reason["text"].Str, null, 12), others == "" ? null : Ui.Lines("Or: " + others, Look.Muted, 12)));
        told.Visible = _whyOpen.Contains(seq);
        var ask = Ui.IconButton("why", "Why?", () => { told.Visible = !told.Visible; if (!_whyOpen.Remove(seq)) _whyOpen.Add(seq); }, Step.Small, "Ghost").Do(b => b.SizeFlagsVertical = SizeFlags.ShrinkBegin);
        return Ui.Col(3, Ui.Row(6, text.Grow(), ask), told);
    }

    void PaintLog()
    {
        if (_logLines is not { } box || _logScroll is not { } scroll || !IsInstanceValid(box)) return;
        var over = Over ?? default;
        if (_logged == Log.Count && _loggedOver.None == over.None) return;
        if (_logged == 0) _follows = true;
        if (Log.Count < _logged || _loggedOver.None != over.None) { box.Clear(); _logged = 0; }
        AddLines(box, _logged);
        (_logged, _loggedOver) = (Log.Count, over);
        if (_follows) scroll.ScrollVertical = 1 << 20;
    }

    /// <summary>The log stays at its end until the player scrolls up. Lines that wrap know their height only later, and more may come meanwhile.</summary>
    ScrollContainer Following(ScrollContainer scroll)
    {
        var bar = scroll.GetVScrollBar();
        bar.Changed += () => { if (_follows && bar.Value < bar.MaxValue - bar.Page) bar.Value = bar.MaxValue; };
        bar.ValueChanged += at => _follows = at >= bar.MaxValue - bar.Page - 12;
        return scroll;
    }
}
