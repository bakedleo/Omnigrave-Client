using System.Threading.Channels;
using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Duel;

public partial class DuelScreen
{
    public partial class Replay
    {
        // Steps of a duel as a moving picture: the table stands still, each step is drawn at once and taken from the window.
        CancellationTokenSource? _film;
        bool Filming => _film is not null;
        string _filmed = "";
        Button? _gif;
        PanelContainer? _caption;

        Button GifButton(bool small)
        {
            _gif = small ? Ui.IconButton("camera", "Save GIF", Press) : Ui.Button("Save GIF", Press, "camera");
            if (App.Touch) _gif.CustomMinimumSize = new(44, 44);
            return _gif;
            void Press()
            {
                if (_film is { } on) { on.Cancel(); return; }
                if (_frames.Count == 0 || Table is null) return;
                App.Menu(_gif!, Ui.Col(0, App.MenuItem("This Turn", () => Film(false), "play"), App.MenuItem("Whole Duel", () => Film(true), "next")), true, 170);
            }
        }

        /// <summary>The turn, the phase and the score over the table while it is filmed, in place of the plates with the names.</summary>
        void Caption()
        {
            if (_gif is { } b && IsInstanceValid(b))
            {
                b.Icon = Look.Icon(Filming ? "x" : "camera", 16);
                if (b.Text != "") b.Text = Filming ? "Cancel" : "Save GIF";
                b.Visible = _frames.Count > 0;
                b.TooltipText = b.AccessibilityName = Filming ? "Cancel" : "Save GIF";
            }
            foreach (var p in _plateBoxes) if (p is not null && IsInstanceValid(p)) p.Visible = !Filming;
            if (_caption is not null && IsInstanceValid(_caption)) { _caption.QueueFree(); _caption = null; }
            if (!Filming || Board is null) return;
            var end = _at == _frames.Count - 1;
            _caption = Boxed(LookTheme.Pad(new CutBox(), 14, 8), Ui.Row(12, Ui.Text(Step, null, 15, 700), Ui.Text(Rules.Score, Look.Gold2, 15, 700), end ? Ui.Text(Result, Result == "Won" ? Look.Green : Result == "Lost" ? Look.Red2 : null, 15, 700) : null));
            _caption.Position = new(12, 12);
            _hud.AddChild(_caption);
        }

        async void Film(bool whole)
        {
            if (Filming || Arena is not { } arena) return;
            var (was, turn) = (_at, _frames[_at]["turn"].Int);
            var steps = Enumerable.Range(0, _frames.Count).Where(i => whole || _frames[i]["turn"].Int == turn).ToList();
            var film = _film = new();
            _playing = false;
            arena.Halted = true;
            var size = _field.Size;
            var wide = Math.Min(800, (int)(size.X * App.Scale)) & ~1;
            var high = (int)(wide * size.Y / size.X) & ~1;
            var hundredths = (int)(100 / _speed);
            byte[]? made = null;
            // Pictures wait here for the thread that writes them: never more than a few.
            var way = Channel.CreateBounded<byte[]>(4);
            try
            {
                var some = new List<byte[]>();
                for (var i = 0; i < Math.Min(6, steps.Count); i++) some.Add(await Take_(steps[i * (steps.Count - 1) / Math.Max(1, Math.Min(6, steps.Count) - 1)]));
                var write = Task.Run(async () =>
                {
                    var gif = new Gif(wide, high);
                    gif.Colors(some);
                    var left = steps.Count;
                    await foreach (var p in way.Reader.ReadAllAsync(film.Token)) gif.Add(p, --left == 0 ? hundredths + 200 : hundredths);
                    return gif.End();
                }, film.Token);
                for (var i = 0; i < steps.Count; i++)
                {
                    _filmed = $"Saving {i + 1} / {steps.Count}";
                    await way.Writer.WriteAsync(await Take_(steps[i]), film.Token);
                }
                way.Writer.Complete();
                made = await write;
            }
            catch (OperationCanceledException) { }
            finally { way.Writer.TryComplete(); if (IsInstanceValid(arena)) arena.Halted = false; }
            if (!IsInstanceValid(this)) return;
            Go(was);
            _film = null;
            Change();
            if (made is null) return;
            var day = _replay["startedAt"].Str;
            await AccountFiles.Save($"{Game}-{day[..Math.Min(10, day.Length)]}.gif", made);

            async Task<byte[]> Take_(int step)
            {
                if (step == _at) Change(); else Go(step);
                // The cards' pictures come from the server.
                var until = Time.GetTicksMsec() + 4000;
                for (var calm = 0; calm < 3 && Time.GetTicksMsec() < until;)
                {
                    // Where nothing moves, no picture is drawn unless one is asked for.
                    _hud.QueueRedraw();
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    if (!IsInstanceValid(this) || !IsInsideTree()) film.Cancel();
                    film.Token.ThrowIfCancellationRequested();
                    calm = Art.Idle && _queue.Count == 0 && !_dirty ? calm + 1 : 0;
                }
                var image = GetViewport().GetTexture().GetImage();
                var r = new Rect2(_field.GlobalPosition * App.Scale, _field.Size * App.Scale);
                image = image.GetRegion(new((Vector2I)r.Position.Round(), (Vector2I)r.Size.Round()));
                return await Task.Run(() => { image.Convert(Image.Format.Rgb8); image.Resize(wide, high, Image.Interpolation.Lanczos); return image.GetData(); });
            }
        }
    }
}
