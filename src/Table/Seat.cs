using Godot;

namespace Omnigrave.Tables;

/// <summary>Where the player looks from: a tilt between straight above and seated that always shows the whole table, a zoom, a shift, and the look around.</summary>
public partial class Seat : Camera3D
{
    /// <summary>The tilt a duel starts with.</summary>
    public const float Home = .62f;
    /// <summary>Lower, for more of the room behind the table while every zone still shows whole.</summary>
    public const float Scenic = .9f;
    const float Near_ = .65f;
    /// <summary>From the usual seat and from above, the eye is over the room's beams or in them: what hangs higher than this over the table is not drawn.</summary>
    const float Ceiling = 14;
    public float Tilt = Home, Zoom = 1;
    /// <summary>Shift of the picture to the right and up in parts of the window; up is negative Y as on the screen.</summary>
    public Vector2 Pan;
    /// <summary>0 at the table, 1 looking around the room.</summary>
    public float Room;
    public Vector3 RoomEye = new(0, -13.5f, 6.6f);
    public float Yaw, Gaze = -.13f;
    public bool WholeRoom = true;
    public float FarSight = 120;
    /// <summary>The part of the window the table fits into, clear of the title bar and the panels, in parts of its width and height.</summary>
    public Rect2 Open = new(0, 0, 1, 1);
    /// <summary>A phone's table is seen from above and fits this box: half its width, its top and its bottom, in table units. Null anywhere else.</summary>
    public Vector3? Box;

    public static float Angle(float tilt) => tilt * .815f;
    public static float Away(float tilt) => 32 - tilt * 13;

    static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    /// <summary>Half the height of what is seen at the table's middle, and how far the picture sits below it.</summary>
    public static (float Height, float Offset) Framing(float tilt, float aspect, bool room)
    {
        float a = Angle(tilt), d = Away(tilt);
        float HeightAt(float y, float z) => d * (y * MathF.Cos(a) + z * MathF.Sin(a)) / (d + y * MathF.Sin(a) - z * MathF.Cos(a));
        float seat = Math.Max(0, (tilt - Home) / (1 - Home)), low = seat * seat * (3 - 2 * seat), over = Math.Max(0, 1 - tilt / Home), upper = HeightAt(5.57f, 1.58f), lower = HeightAt(-4.33f, .03f);
        float b = 1 - over, usual = room ? (1 - low) * b * b * (3 - 2 * b) : 0, wide = usual * Math.Clamp((aspect - 1.39f) / .06f, 0, 1);
        var height = Math.Max(5.02f - .07f * low + .32f * over + .28f * usual, Math.Max((7.69f + .65f * low) / aspect, low * (upper - lower) / 1.54f));
        var offset = low > 0 ? Math.Min(.075f + .033f * low, .075f + low * ((.952f - upper / height) / 2 - .075f)) - .025f * wide + .03f * MathF.Sin(MathF.PI * seat) : .075f - .025f * wide - .004f * over + .012f * MathF.Sin(MathF.PI * over);
        return (height, offset);
    }

    /// <summary>Puts the camera in place. Call after a change.</summary>
    public void Look(float aspect)
    {
        float a = Angle(Tilt), d = Away(Tilt);
        var (height, offset) = Framing(Tilt, aspect * Open.Size.X / Open.Size.Y, WholeRoom);
        if (Box is { } box)
        {
            // How the box looks from this tilt: its nearest edge is the widest, its far and near edges give the height.
            float HeightAt(float y) => d * y * MathF.Cos(a) / (d + y * MathF.Sin(a));
            float top = HeightAt(box.Y), bottom = HeightAt(box.Z), side = box.X * d / (d + box.Z * MathF.Sin(a));
            height = Math.Max((top - bottom) / 2, side / (aspect * Open.Size.X / Open.Size.Y));
            // Room to spare lies at the near edge, under the hand.
            offset = -(top - height) / 2 / height;
        }
        height /= Zoom * Open.Size.Y;
        var k = Smooth(Room);
        var eye = new Vector3(0, -d * MathF.Sin(a), d * MathF.Cos(a)).Lerp(RoomEye, k);
        // Arena axes to Godot's.
        Position = new(eye.X, eye.Z, -eye.Y);
        float down = -(MathF.PI / 2 - a), pitch = Mathf.Lerp(down, Gaze, k);
        Rotation = new(pitch, Yaw * k, 0);
        var half = Mathf.Lerp(height / d, MathF.Tan(Mathf.DegToRad(26)), k);
        Projection = ProjectionType.Frustum;
        KeepAspect = KeepAspectEnum.Height;
        var near = Mathf.Lerp(Near_, d - Ceiling, Smooth((1 - Tilt) / (1 - Home)) * (1 - k));
        Near = near;
        Far = FarSight;
        Size = 2 * near * half;
        var middle = Open.GetCenter() - new Vector2(.5f, .5f);
        FrustumOffset = new Vector2(-(Pan.X + middle.X) * aspect, Pan.Y - offset * Open.Size.Y + middle.Y) * Size * (1 - k);
    }

    /// <summary>How far from the eye the player holds the hand.</summary>
    public float Hand => Math.Max(9, Near + 1.5f);

    /// <summary>Where a place of the table shows on the screen, in points.</summary>
    public Vector2 OnScreen(Vector3 at) => UnprojectPosition(new(at.X, at.Z, -at.Y));

    /// <summary>The place at a height over the table under a point of the screen.</summary>
    public Vector3 OnTable(Vector2 point, float z = 0)
    {
        // Godot's own ProjectRayNormal leaves out the offset of a frustum camera, and with it the panel beside the table.
        var view = GetViewport().GetVisibleRect().Size;
        float half = Size / 2, nx = point.X / view.X * 2 - 1, ny = 1 - point.Y / view.Y * 2;
        var o = GlobalPosition;
        var d = GlobalTransform.Basis.Orthonormalized() * new Vector3(FrustumOffset.X + nx * half * view.X / view.Y, FrustumOffset.Y + ny * half, -Near);
        var t = Math.Abs(d.Y) < 1e-5f ? 0 : (z - o.Y) / d.Y;
        var p = o + d * t;
        return new(p.X, -p.Z, z);
    }
}
