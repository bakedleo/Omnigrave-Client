using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Fow;

/// <summary>One card of a duel in a panel: a pile, a choice, the cards a deck shows. Turned when it rests, always as high as it is long.</summary>
public partial class FowFace : Control
{
    readonly CardArt _art = new("");
    readonly FowSeen? _card;
    readonly Control _over = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly float _long;
    readonly bool _turned, _back;
    bool _hover;
    /// <summary>Copies it stands for, or a word below it.</summary>
    public string Count = "", Tag = "";
    public bool Live, Picked, Hint;
    public Action? Press;
    public Action<FowSeen>? Look;

    public FowFace() { }
    /// <param name="high">Its long side, in points.</param>
    public FowFace(FowCatalog cards, FowSeen? card, float high, bool back = false)
    {
        (_card, _long, _back, _turned) = (card, high, back || card is null, card?.Rested == true);
        var wide = MathF.Round(high * 480 / 670);
        CustomMinimumSize = _turned ? new(high, wide) : new(wide, high);
        SizeFlagsVertical = SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Pass;
        TooltipText = App.Touch ? "" : _back ? "Face Down" : card!.Name;
        _art.StretchMode = TextureRect.StretchModeEnum.Scale;
        _art.Material = CardShape.Of("fow").Cut;
        _art.Size = new(wide, high);
        _art.PivotOffset = _art.Size / 2;
        _art.Position = (CustomMinimumSize - _art.Size) / 2;
        _art.RotationDegrees = _turned ? 90 : 0;
        var image = _back ? "" : cards.Get(card!.Id)?.Image ?? "";
        _art.Show(image == "" ? FowFaces.Back : DeckArt.CardPath("fow", image, high > 170 ? "full" : "small"));
        this.With(_art, _over.Fill());
        _over.Draw += Over;
        // The name goes when the picture comes.
        _art.Draw += _over.QueueRedraw;
        MouseEntered += () => { _hover = true; _over.QueueRedraw(); if (_card is not null && !App.Touch) Look?.Invoke(_card); };
        MouseExited += () => { _hover = false; _over.QueueRedraw(); };
    }

    public override void _Ready() { MouseDefaultCursorShape = Press is null ? CursorShape.Arrow : CursorShape.PointingHand; }

    void Over()
    {
        var on = Picked ? Omnigrave.Look.Green : Live ? Omnigrave.Look.Gold : Hint ? Omnigrave.Look.Violet : (Color?)null;
        var r = new Rect2(Vector2.Zero, Size);
        if (on is { } c)
        {
            var ring = LookTheme.Flat(Colors.Transparent, c);
            ring.DrawCenter = false; ring.AntiAliasing = true;
            ring.BorderWidthBottom = ring.BorderWidthLeft = ring.BorderWidthRight = ring.BorderWidthTop = _hover ? 3 : 2;
            ring.SetCornerRadiusAll((int)(_long * .035f) + 1);
            ring.ShadowColor = c.A(.45f); ring.ShadowSize = 8;
            _over.DrawStyleBox(ring, r.Grow(1.5f));
        }
        var font = Omnigrave.Look.Sans(800);
        void Box(string text, float middle, float bottom, Color ink)
        {
            var w = Math.Max(20, MathF.Ceiling(font.GetStringSize(text, HorizontalAlignment.Left, -1, 12).X) + 10);
            var b = new Rect2(MathF.Round(Math.Min(middle - w / 2, Size.X + 4 - w)), bottom - 19, w, 19);
            _over.DrawRect(b, Omnigrave.Look.Shade);
            _over.DrawRect(b.Grow(-.5f), Omnigrave.Look.Line2, false, 1);
            _over.DrawString(font, new(b.Position.X, b.End.Y - 5), text, HorizontalAlignment.Center, w, 12, ink);
        }
        if (_card is null) return;
        if (!_back && _art.Texture is null) _over.DrawMultilineString(font, new(6, Size.Y / 2), _card.Name, HorizontalAlignment.Center, Size.X - 12, 11, 4, Omnigrave.Look.Text);
        var y = 22f;
        if (!_back) foreach (var (name, count) in _card.Marks) { Box($"{count} {name}", Size.X - 30, y, Omnigrave.Look.Gold2); y += 20; }
        if (Tag != "") Box(Tag, Size.X / 2, Size.Y + 8, _card.Damage > 0 ? Omnigrave.Look.Red : Omnigrave.Look.Text);
        if (Count != "") Box(Count, Size.X, Size.Y + 4, Omnigrave.Look.Text);
    }

    Vector2 _down = new(-1, -1);
    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
        if (b.Pressed) { _down = b.GlobalPosition; if (App.Touch && _card is not null) Look?.Invoke(_card); return; }
        if (_down.X >= 0 && _down.DistanceTo(b.GlobalPosition) < 8) { Press?.Invoke(); if (Press is not null) AcceptEvent(); }
        _down = new(-1, -1);
    }
}
