using Godot;
using Omnigrave.Screens;
using Omnigrave.Tables;

namespace Omnigrave.Duel;

public partial class DuelScreen
{
    /// <summary>
    /// A finished duel step by step, on the same table with the same rules object: the boards its seat was sent, the log up to there, and a
    /// timeline marked by turn. Parts[0] is the replay's id, "~file" for an opened file, "~" and a link for a shared one, or a run of the
    /// Balance Test with the number of its duel in Parts[1]. With "test" behind it, the title bar leads back to the Balance Test.
    /// </summary>
    public partial class Replay : DuelScreen
    {
        public override bool Full => false;
        private protected override bool Kept => true;
        private protected override float Hurry => _speed;

        J _replay;
        List<J> _frames = [], _events = [];
        List<LogLine>? _lines;
        readonly Dictionary<long, J> _why = [];
        readonly HashSet<long> _told = [];
        List<(int Turn, int At)> _turns = [];
        int _at = -1;
        float _speed = 1;
        bool _playing;
        double _due;
        string _missing = "";

        VBoxContainer? _log;
        ScrollContainer? _logBox;
        HBoxContainer _title = null!;
        VBoxContainer _controls = null!;
        Label? _empty;
        TimeLine _bar = null!;
        /// <summary>Which lines the log shows as passed: it is only marked anew when that changes.</summary>
        long _marked_ = -2;

        // ---- reading it ----
        private protected override async Task Opened()
        {
            try
            {
                string id = Parts.ElementAtOrDefault(0) ?? "", duel = (Parts.ElementAtOrDefault(1) ?? "").Replace("duel=", "");
                _replay = id == Replays.Opened ? Replays.FromFile
                    : id.StartsWith('~') ? await Api.Post("/me/replays/shared", new Body { ["link"] = id[1..] })
                    : int.TryParse(duel, out _) ? await Api.Get("/me/replays/" + Api.Part((await Api.Post($"/me/balance/{Api.Part(id)}/duels/{duel}/replay"))["id"].Str))
                    : await Api.Get("/me/replays/" + Api.Part(id));
            }
            catch (ApiError e) { _missing = (e.Status is 404 or 405 or 400) && e.Code != "no_replay" ? "That replay is not kept, or not yours." : e.Message; }
            if (!IsInstanceValid(this)) return;
            if (_replay.None) { if (_missing == "") _missing = "No Replay"; Change(); return; }
            var seat = Math.Max(0, _replay["seat"].Int);
            _state = J.Of(new Body { ["seats"] = _replay["players"].Strings.Select((n, i) => new Body { ["seat"] = i, ["name"] = n }).ToList() });
            // What an undo took back is not part of the duel any more.
            foreach (var f in _replay["frames"].IsList ? _replay["frames"] : J.Empty)
            {
                while (_frames.Count > 0 && _frames[^1]["rewinds"].Int < f["rewinds"].Int && _frames[^1]["lastSeq"].Long >= f["lastSeq"].Long) _frames.RemoveAt(_frames.Count - 1);
                _frames.Add(J.Of(f.Pairs.Where(p => p.Name != "seat").Select(p => (p.Name, (object?)p.Value)).Append(("seat", seat)).ToDictionary(p => p.Name, p => p.Item2)));
            }
            _events = Rules.Events([.. _replay["events"]]);
            for (var i = 0; i < _frames.Count; i++) if (i == 0 || _frames[i]["turn"].Int != _frames[i - 1]["turn"].Int) _turns.Add((_frames[i]["turn"].Int, i));
            if (_frames.Count == 0) { _missing = "Log Only"; Change(); }
            else Go(0);
        }

        // ---- steps ----
        void Go(int to)
        {
            if (_frames.Count == 0) return;
            to = Math.Clamp(to, 0, _frames.Count - 1);
            if (to == _at) return;
            var follows = to == _at + 1 && _at >= 0 && !Filming;
            var (before, now) = (_at < 0 ? -1 : _frames[_at]["lastSeq"].Long, _frames[to]);
            _at = to;
            // A step that comes before the last one is done shows that one at once.
            _held = 0;
            if (!follows || _queue.Count > 0) { _queue.Clear(); _coming.Clear(); _arrived.Clear(); _latest = default; View = default; }
            else _arrived.AddRange(_events.Where(e => e["seq"].Long > before && e["seq"].Long <= now["lastSeq"].Long));
            Arrive(now);
            _due = Time.GetTicksMsec() + 1000 / _speed;
            Change();
        }
        void Jump(int to) { if (Filming) return; _playing = false; Go(to); Change(); }
        void Turn(int way)
        {
            if (_at < 0) return;
            var turn = _frames[_at]["turn"].Int;
            var i = way > 0 ? _turns.FindIndex(t => t.Turn > turn) : _turns.FindLastIndex(t => t.Turn < turn);
            Jump(i >= 0 ? _turns[i].At : way > 0 ? _frames.Count - 1 : 0);
        }
        void Toggle()
        {
            if (Filming) return;
            _playing = !_playing && _frames.Count > 0;
            if (_playing && _at >= _frames.Count - 1) Go(0);
            _due = Time.GetTicksMsec() + 300 / _speed;
            Change();
        }
        void ToLine(long seq) { var i = _frames.FindIndex(f => f["lastSeq"].Long >= seq); Jump(i < 0 ? _frames.Count - 1 : i); }

        public override void _Process(double delta)
        {
            base._Process(delta);
            if (!_playing || App.Covered) return;
            var now = Time.GetTicksMsec();
            // The table finishes what it shows, then a moment to look at it.
            if (_queue.Count > 0 || now < _held) { _due = Math.Max(_due, now + 350 / _speed); return; }
            if (now < _due) return;
            if (_at >= _frames.Count - 1) { _playing = false; Change(); } else Go(_at + 1);
        }

        public override void _UnhandledKeyInput(InputEvent e)
        {
            if (e is not InputEventKey { Pressed: true } k || k.CtrlPressed || k.AltPressed || k.MetaPressed || App.Covered) return;
            switch (k.Keycode)
            {
                case Key.Space when !k.Echo: Toggle(); break;
                case Key.Right: Jump(_at + 1); break;
                case Key.Left: Jump(_at - 1); break;
                case Key.Pagedown: Turn(1); break;
                case Key.Pageup: Turn(-1); break;
                case Key.Home: Jump(0); break;
                case Key.End: Jump(_frames.Count - 1); break;
                case Key.Escape: if (!Rules.Close()) Pile = null; Focus = null; Change(); break;
                default: return;
            }
            AcceptEvent();
        }

        // ---- its frames ----
        private protected override float RailUsual(float w) => App.Touch ? base.RailUsual(w) : Math.Max(320, base.RailUsual(w));
        private protected override void Wide()
        {
            base.Wide();
            _question!.QueueFree(); _question = null; _asking = null;
            _title = Ui.Row(10);
            var top = Head(_title);
            top.OffsetBottom = 36;
            _controls = Ui.Col(8);
            var foot = Boxed(LookTheme.Pad(Side(0, 1, 0, 0), 10, 8), _controls);
            foot.AnchorTop = foot.AnchorBottom = 1; foot.GrowVertical = GrowDirection.Begin;
            foot.Resized += () => _field.OffsetBottom = -foot.Size.Y;
            _field.OffsetTop = 36; _field.OffsetBottom = -92;
            AddChild(top); AddChild(foot);
            _besideRail.Add(top); _besideRail.Add(foot);

            // The rail holds the card and the log.
            _rail!.Clear();
            _orderHead = null; _order = null; _section = null; _foot = null; _logLines = null; _logScroll = null;
            _cardHead = Ui.Row(4); _card = Ui.Col(5);
            _log = Ui.Col(0);
            _logBox = Ui.Scroll(_log);
            var (a, b) = (Ui.Scroll(Ui.Pad(_card, 12, 10)).Grow(true), _logBox.Grow(true));
            a.SizeFlagsStretchRatio = 1.2f;
            _rail.AddChild(Ui.Col(0, Head(_cardHead), a, Boxed(Side(0, 1, 0, 0), Head(Ui.Row(0, Ui.Title("Duel Log", 13)))), b));
            Controls(false);
        }

        private protected override void Tall()
        {
            _title = Ui.Row(8);
            _controls = Ui.Col(8);
            AddChild(Ui.Col(0, Head(_title).High(40), _field.Grow(true), Boxed(LookTheme.Pad(Side(0, 1, 0, 0), 8, 8), _controls)).Fill());
            Controls(true);
        }

        VBoxContainer? _about;
        private protected override void Low()
        {
            const float wide = 212;
            _field.AnchorRight = _field.AnchorBottom = 1; _field.OffsetRight = -wide;
            AddChild(_field);
            _rail = Boxed(Side(1, 0, 0, 0));
            _rail.MouseFilter = MouseFilterEnum.Stop;
            _rail.AnchorLeft = _rail.AnchorRight = _rail.AnchorBottom = 1; _rail.OffsetLeft = -wide;
            _title = Ui.Row(8);
            _controls = Ui.Col(6);
            AddChild(_rail.With(Ui.Col(0, Boxed(LookTheme.Pad(Side(0, 0, 0, 1, Look.Head), 10, 6), _about = Ui.Col(4)), Ui.Space(), Ui.Pad(_controls, 8, 6))));
            Controls(true);
        }

        Button _play = null!;
        Label _count = null!;
        VBoxContainer? _said;
        /// <summary>Holds "Why?" on an upright phone, so that the table keeps its size while it plays.</summary>
        HBoxContainer? _ask;
        void Controls(bool phone)
        {
            _log = phone ? null : _log;
            if (_form != "low") _about = null;
            _lines = null; _marked_ = -2; _ask = null;
            var low = _form == "low";
            var high = App.Touch ? 44 : 32;
            _bar = new TimeLine { CustomMinimumSize = new(0, App.Touch ? 36 : 26), Go = Jump };
            Button Icon(string icon, string tip, Action act, bool main = false) => Ui.IconButton(icon, tip, act, kind: main ? "Primary" : null).Do(b => { b.CustomMinimumSize = new(high, high); if (phone) b.Grow(); });
            Button Word(bool next) => Ui.Button("Turn", () => Turn(next ? 1 : -1), next ? "next" : "prev").Do(b => { b.CustomMinimumSize = new(0, high); if (next) b.IconAlignment = HorizontalAlignment.Right; if (phone) b.Grow(); });
            _play = Icon("play", "Play", Toggle, true);
            _count = Ui.Text("", Look.Muted, 12, 600);
            _said = phone ? Ui.Col(0) : null;
            _controls.With(_said, _bar);
            if (low)
            {
                _count.HorizontalAlignment = HorizontalAlignment.Center;
                _controls.With(Ui.Row(4, Icon("prev", "Back", () => Jump(_at - 1)), _play, Icon("next", "Forward", () => Jump(_at + 1))), Ui.Row(4, Word(false), Word(true)), Ui.Row(4, _count.Grow(), GifButton()));
                return;
            }
            var steps = Ui.Row(2, Word(false), Icon("prev", "Back", () => Jump(_at - 1)), _play, Icon("next", "Forward", () => Jump(_at + 1)), Word(true));
            var speed = Ui.Choice([(1f, "1x"), (2f, "2x"), (4f, "4x")], _speed, s => _speed = s);
            speed.SizeFlagsHorizontal = SizeFlags.Fill;
            if (phone) _controls.With(steps, Ui.Row(8, speed, _ask = Ui.Row(0), Ui.Space(), _count, GifButton())); else _controls.With(Ui.Row(8, steps, speed, Ui.Space(), GifButton(), _count));
        }

        string Result => _replay["winner"].IsNumber ? _replay["winner"].Int == _replay["seat"].Int ? "Won" : "Lost" : "Draw";
        string Step => View.None ? "" : $"T{View["turn"].Int}" + (Rules.Phases().Find(p => p.On)?.Name is { } name ? " · " + name : View["turn"].Int == 0 ? " · Start" : "");

        private protected override void Paint()
        {
            if (_field is null || !IsInstanceValid(_title)) return;
            if (Board is not null) for (var i = 0; i < 2; i++) PaintPlate(i);
            _title.Clear();
            if (_about is not null) _about.Clear();
            if (!_replay.None)
            {
                var names = Ui.Text(string.Join(" vs ", _replay["players"].Strings), Look.Gold2, 13, 700, cut: _form != "wide" && _form != "");
                var chip = Ui.Chip(Result, Result == "Won" ? Ui.Tone.Good : Result == "Lost" ? Ui.Tone.Bad : Ui.Tone.Plain).Do(c => c.SizeFlagsVertical = SizeFlags.ShrinkCenter);
                var step = Ui.Text(Step, Look.Muted, 12, 600);
                var life = Board is null ? null : Ui.Text(Rules.Score, Look.Muted, 12, 600);
                if (_about is not null) _about.With(names, Ui.Row(8, chip, Ui.Space(), step), life);
                else if (_form == "tall") _title.With(names.Grow(), chip, Ui.Col(0, step, life).Do(c => c.Alignment = BoxContainer.AlignmentMode.Center));
                else _title.With(names, chip, Ui.Space(), step, life);
            }
            var word = _missing != "" ? _missing : _at < 0 ? "Loading" : "";
            if (_empty is null || !IsInstanceValid(_empty) || _empty.GetParent() != _hud)
            {
                // It stands on the dark table in every theme.
                _hud.AddChild(_empty = Ui.Title("", 15, new Color("c9c3b4")));
                _empty.HorizontalAlignment = HorizontalAlignment.Center; _empty.VerticalAlignment = VerticalAlignment.Center;
                _empty.MouseFilter = MouseFilterEnum.Ignore;
                _empty.Fill();
            }
            _empty.Text = word;
            _empty.Visible = word != "";
            _bar.Set(_frames.Count, _at, _turns);
            _play.Icon = Look.Icon(_playing ? "pause" : "play", 16);
            _play.TooltipText = _playing ? "Pause" : "Play";
            _count.Text = Filming ? _filmed : $"{_at + 1} / {_frames.Count}";
            Caption();
            Preview();
            Lines();
            PaintWindows();
        }

        // ---- the log ----
        void Lines()
        {
            if (_replay.None || Board is null && _frames.Count > 0) return;
            if (_lines is null)
            {
                Log = [.. _events];
                _lines = [.. _events.Select(Rules.Line).OfType<LogLine>()];
                _why.Clear();
                if (_replay["reasons"].IsList)
                    foreach (var r in _replay["reasons"])
                        if (_lines.Find(l => !l.Turn && l.Seq >= r["from"].Long && l.Seq <= r["to"].Long && !_why.ContainsKey(l.Seq)) is { } l) _why[l.Seq] = r;
                if (_log is not null) FillLog();
            }
            var last = _at < 0 ? long.MaxValue : _frames[_at]["lastSeq"].Long;
            var shown = _lines.FindLast(l => l.Seq <= last)?.Seq ?? -1;
            if (shown == _marked_) return;
            _marked_ = shown;
            if (_log is null)
            {
                // A phone has no log: the reason of the move that is shown.
                var from = _at > 0 ? _frames[_at - 1]["lastSeq"].Long : -1;
                _said?.Clear(); _ask?.Clear();
                if (_lines.Where(l => l.Seq > from && l.Seq <= last && _why.ContainsKey(l.Seq)).Select(l => _why[l.Seq]).FirstOrDefault() is { None: false } r) _said?.AddChild(Why(r, -1, _ask));
                return;
            }
            foreach (var row in _log.GetChildren().OfType<Line_>()) if (row.Mark(row.Seq == shown, row.Seq > shown)) Callable.From(() => { if (IsInstanceValid(row)) _logBox?.EnsureControlVisible(row); }).CallDeferred();
        }

        void FillLog()
        {
            _log!.Clear();
            foreach (var l in _lines!)
            {
                var row = new Line_(l) { Go = () => ToLine(l.Seq) };
                if (_why.TryGetValue(l.Seq, out var why)) row.Ask(at => Why(why, l.Seq, at));
                _log.AddChild(row);
            }
        }

        /// <summary>"Why?" on a bot's move, and the reason under it once it is open.</summary>
        Control Why(J r, long seq, Control? aside = null)
        {
            var col = Ui.Col(3);
            void Fill()
            {
                col.Clear();
                var open = _told.Contains(seq);
                aside?.Clear();
                (aside ?? col).AddChild(Ui.IconButton("why", "Why?", () => { if (!_told.Remove(seq)) _told.Add(seq); Callable.From(Fill).CallDeferred(); }, Omnigrave.Step.Small, "Ghost").Do(b => { b.SizeFlagsVertical = SizeFlags.ShrinkBegin; if (aside == _ask) b.CustomMinimumSize = new(44, 44); if (open) b.AddThemeColorOverride("icon_normal_color", Look.Gold2); }));
                if (!open) return;
                var others = r["others"].IsList ? string.Join(", ", r["others"].Strings) : "";
                col.AddChild(Boxed(LookTheme.Pad(new StyleBoxFlat { BgColor = Look.Wash, BorderColor = Look.Gold, BorderWidthLeft = 2 }, 8, 5), Ui.Col(2, Ui.Lines(r["text"].Str, null, 12), others == "" ? null : Ui.Lines("Or: " + others, Look.Muted, 12))));
            }
            Fill();
            return col;
        }

        /// <summary>A line of the log: a press goes to its step.</summary>
        partial class Line_ : PanelContainer
        {
            public readonly long Seq;
            public readonly VBoxContainer Words = Ui.Col(3);
            public Action Go = () => { };
            bool _on, _later;
            Vector2 _down;
            public Line_() { }
            public Line_(LogLine l)
            {
                Seq = l.Seq;
                MouseDefaultCursorShape = CursorShape.PointingHand;
                MouseFilter = MouseFilterEnum.Pass;
                var text = l.Turn ? Ui.Caps(l.Text, Look.Muted) : Ui.Lines(l.Text, null, 12);
                Ui.Quiet(text);
                Words.AddChild(text);
                Words.MouseFilter = MouseFilterEnum.Pass;
                AddThemeStyleboxOverride("panel", Box(false));
                AddChild(l.Turn ? Ui.Pad(Words, 0, 5, 0, 0).Do(p => p.MouseFilter = MouseFilterEnum.Pass) : Words);
            }
            /// <summary>Puts a button at the end of its words, and what it opens under them.</summary>
            public void Ask(Func<HBoxContainer, Control> make)
            {
                var text = (Control)Words.GetChild(0);
                Words.RemoveChild(text);
                var end = Ui.Row(0);
                Words.With(Ui.Row(4, text.Grow(), end).Do(r => r.MouseFilter = MouseFilterEnum.Pass), make(end));
            }
            static StyleBox Box(bool on) => LookTheme.Pad(new StyleBoxFlat { BgColor = on ? Look.Wash : Colors.Transparent, BorderColor = on ? Look.Gold : Colors.Transparent, BorderWidthLeft = 2 }, 10, 3);
            /// <summary>True when this has just become the line of the shown step.</summary>
            public bool Mark(bool on, bool later)
            {
                if (later != _later) { _later = later; Modulate = new(1, 1, 1, later ? .4f : 1); }
                if (on == _on) return false;
                _on = on;
                AddThemeStyleboxOverride("panel", Box(on));
                return on;
            }
            public override void _GuiInput(InputEvent e)
            {
                if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
                if (b.Pressed) _down = b.GlobalPosition; else if ((b.GlobalPosition - _down).Length() < 9) Go();
            }
        }

        /// <summary>The steps of the duel, with a mark where each turn begins. A press or a drag goes there.</summary>
        partial class TimeLine : Control
        {
            int _count, _at;
            List<(int Turn, int At)> _turns = [];
            public Action<int> Go = _ => { };
            public TimeLine() => MouseDefaultCursorShape = CursorShape.PointingHand;
            public void Set(int count, int at, List<(int, int)> turns) { (_count, _at, _turns) = (count, at, turns); QueueRedraw(); }
            float X(int i) => _count > 1 ? i / (_count - 1f) * Size.X : 0;
            public override void _Draw()
            {
                DrawRect(new(Vector2.Zero, Size), Look.Bg1);
                DrawRect(new(0, 0, X(_at), Size.Y), Look.Gold.A(.25f));
                var font = Look.Sans(600);
                var size = Look.Px(11);
                for (var n = 0; n < _turns.Count; n++)
                {
                    float x = X(_turns[n].At), next = n + 1 < _turns.Count ? X(_turns[n + 1].At) : Size.X;
                    DrawRect(new(x, 0, 1, Size.Y), Look.Line2);
                    var text = "T" + _turns[n].Turn;
                    if (next - x > font.GetStringSize(text, fontSize: size).X + 7) DrawString(font, new(x + 5, Size.Y / 2 + size * .36f), text, fontSize: size, modulate: Look.Muted);
                }
                if (_at >= 0) DrawRect(new(Math.Clamp(X(_at) - 1, 0, Size.X - 2), 0, 2, Size.Y), Look.Gold);
                DrawRect(new(Vector2.Zero, Size), Look.Line2, false, 1);
            }
            public override void _GuiInput(InputEvent e)
            {
                if (_count == 0 || e is not (InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } or InputEventMouseMotion { ButtonMask: MouseButtonMask.Left })) return;
                Go(Mathf.RoundToInt(Math.Clamp(((InputEventMouse)e).Position.X / Size.X, 0, 1) * (_count - 1)));
                AcceptEvent();
            }
        }
    }
}
