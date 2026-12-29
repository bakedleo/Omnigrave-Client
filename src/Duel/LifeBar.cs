using Godot;

namespace Omnigrave.Duel;

/// <summary>What is left of a player's life.</summary>
public partial class LifeBar : Control
{
    float _part = 1;
    public bool Mine { get; set; }
    [Export] public float Part { get => _part; set { _part = value; QueueRedraw(); } }
    public LifeBar() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero, Size), Look.Line.A(.8f));
        DrawRect(new(0, 0, Size.X * Math.Clamp(_part, 0, 1), Size.Y), Mine ? new("67d9b4") : new("eb877d"));
    }
}
