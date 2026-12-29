using Godot;

namespace Omnigrave.Tables;

/// <summary>
/// Looking up from the cards: with the right button held and dragged past the seat's own view or to the side, with V held down, for a moment
/// when a duel begins and when it has ended. Let go, press or touch a key and the head goes back to the table.
/// </summary>
public partial class TableView
{
    enum Moment { None, Hand, Key, Open, Rise, Back }
    const float OpenTime = 3.8f, RiseTime = 4.8f, RiseWait = .9f, BackTime = .55f;
    Moment _moment;
    float _age, _on, _up, _haste, _yaw, _gaze, _toYaw, _toGaze, _wide = .6f, _down = -.13f;
    (float On, float Haste) _left;
    Vector2 _keyFrom;

    /// <summary>How far the player has looked up from the cards, 0 to 1.</summary>
    public float Aside => Eye.Room;
    // A table seen from above on a phone has no room round it, a miniature none that could be entered.
    bool CanLook => Eye.Box is null && !Arena.Data.Mini && _seated;

    void Reach()
    {
        var view = Arena.Data.Info["view"];
        _wide = view["yaw"].FOr(.6f); _down = view["gaze"].FOr(-.13f);
        Eye.RoomEye = view["eye"] is { None: false } e ? new(e[0].F, e[1].F, e[2].F) : new(0, -13.5f, 6.6f);
    }
    void Turn(float yaw, float pitch) { _toYaw = Math.Clamp(yaw, -_wide, _wide); _toGaze = Math.Clamp(_down + pitch, -.62f, .75f); }

    /// <summary>The right button was dragged this far.</summary>
    void HeadBy(Vector2 way)
    {
        // Over 1: lower than the seat.
        float n = _tiltFrom + way.Y / 260, aside = Math.Max(0, Math.Abs(way.X) - 70);
        if (!CanLook) { Tilt = n; return; }
        Reach();
        _moment = Moment.Hand;
        _up = Math.Min(1, Math.Max(Math.Max(0, n - 1) * 2.2f, aside / 110));
        Turn(Math.Sign(way.X) * aside * .0052f, (n - 1) * .55f);
        if (aside == 0) Tilt = n;
    }
    void HeadBack() { if (_moment is Moment.Hand or Moment.Key) _moment = Moment.None; }

    /// <summary>A duel begins, so hardly a card is in play: the room first, from one side to the middle and down to the cards.</summary>
    public void Opening()
    {
        if (!Settings.Motion || Eye.Box is not null || Arena.Data.Mini || _cards.Values.Count(c => !c.Hand && Layout.Zones.GetValueOrDefault(c.Piece.Zone)?.Pile != true) > 4) return;
        Reach(); _moment = Moment.Open; _age = 0; Head(0);
    }
    /// <summary>Up from the cards once the last blow has been seen, a slow look round, and back.</summary>
    void Rise()
    {
        if (!Settings.Motion || !CanLook) return;
        Reach(); _moment = Moment.Rise; _age = -RiseWait;
    }
    /// <summary>Ends what plays, on a short way back. True when something did.</summary>
    bool Skip()
    {
        if (_moment is not (Moment.Open or Moment.Rise)) return false;
        if (_age < 0) { _moment = Moment.None; return false; }
        _left = (_on, _haste); _moment = Moment.Back; _age = 0;
        return true;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey k || k.Echo) return;
        if (k.Keycode != Key.V || k.CtrlPressed || k.AltPressed || k.MetaPressed || k.ShiftPressed) { if (k.Pressed) Skip(); return; }
        if (!k.Pressed) { HeadBack(); return; }
        if (!CanLook || GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
        Reach(); _moment = Moment.Key; _keyFrom = GetViewport().GetMousePosition(); _up = 1; Turn(0, .04f);
    }

    static float Glide(float x) { x = Math.Clamp(x, 0, 1); return x * x * x * (x * (6 * x - 15) + 10); }

    void Head(float delta)
    {
        if (_moment == Moment.None && _on == 0) return;
        if (_moment is Moment.Open or Moment.Rise or Moment.Back)
        {
            // The coin that says who begins lies over the table: the ride down waits for it.
            if (_moment == Moment.Open && Screens.CoinFlip.Open) _age = 0; else _age += Math.Min(delta, .1f);
            var end = _moment switch { Moment.Open => OpenTime, Moment.Rise => RiseTime, _ => BackTime };
            if (_age >= end) { _moment = Moment.None; _on = _haste = _up = 0; }
            else if (_age >= 0)
            {
                var was = _on;
                float t = _age, s = t / BackTime;
                if (_moment == Moment.Open) { _on = 1 - Glide((t - .35f) / (OpenTime - .35f)); Turn(-.5f * (1 - Glide((t + .6f) / (OpenTime + .6f))), .1f); }
                else if (_moment == Moment.Rise) { _on = Glide(t / 1.9f) * (1 - Glide((t - RiseTime + 2.1f) / 2.1f)); Turn(-.35f + .7f * Glide(t / RiseTime), .08f); }
                else _on = Math.Clamp(_left.On * (1 - Glide(s)) + _left.Haste * BackTime * s * (1 + s * s * (-6 + s * (8 - 3 * s))), 0, 1);
                if (_moment != Moment.Back) (_yaw, _gaze) = (_toYaw, _toGaze);
                _haste = delta > 0 && _moment != Moment.Back ? (_on - was) / delta : 0;
            }
        }
        else
        {
            if (_moment == Moment.Key) { var view = GetViewport().GetVisibleRect().Size; var by = _keyFrom - GetViewport().GetMousePosition(); Turn(by.X / view.X * 3.2f, by.Y / view.Y * 1.1f + .04f); }
            if (_moment == Moment.None) _up = 0;
            // Like a spring that never swings over.
            float pull = _moment == Moment.Hand ? 16 : 7.5f, k = 1 - MathF.Exp(-delta * 7), off = _on - _up, go = (_haste + pull * off) * delta, fade = MathF.Exp(-pull * delta);
            _haste = (_haste - pull * go) * fade;
            _on = Math.Clamp(_up + (off + go) * fade, 0, 1);
            if (_up == 0 && _on < .002f) _on = _haste = 0;
            _yaw += (_toYaw - _yaw) * k; _gaze += (_toGaze - _gaze) * k;
        }
        if (_on == 0) _yaw = 0;
        (Eye.Room, Eye.Yaw, Eye.Gaze) = (_on, _yaw, _gaze);
    }
}
