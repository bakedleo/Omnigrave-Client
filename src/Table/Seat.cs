using Godot;

namespace Omnigrave.Tables;

/// <summary>Where the player looks from: a tilt between straight above and seated that always shows the whole table, a zoom, a shift, and the look around.</summary>
public partial class Seat : Camera3D
{
    /// <summary>The tilt a duel starts with.</summary>
    public const float Home = .62f;
    const float Near_ = .65f;
    public float Tilt = Home, Zoom = 1;
    /// <summary>Shift of the picture in parts of its height.</summary>
    public Vector2 Pan;
    /// <summary>0 at the table, 1 looking around the room.</summary>
    public float Room;
    public Vector3 RoomEye = new(0, -13.5f, 6.6f);
    public float Yaw, Gaze = -.13f;
    public bool WholeRoom = true;
    public float FarSight = 120;
    /// <summary>Panels that cover the picture: left, top, right, bottom, in parts of its width and height. The table fits between them.</summary>
    public Vector4 Covered;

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
        float a = Angle(Tilt), d = Away(Tilt), open = 1 - Covered.X - Covered.Z;
        var (height, offset) = Framing(Tilt, aspect * open, WholeRoom);
        height /= Zoom;
        var k = Smooth(Room);
        var eye = new Vector3(0, -d * MathF.Sin(a), d * MathF.Cos(a)).Lerp(RoomEye, k);
        // Arena axes to Godot's.
        Position = new(eye.X, eye.Z, -eye.Y);
        float down = -(MathF.PI / 2 - a), pitch = Mathf.Lerp(down, Gaze, k);
        Rotation = new(pitch, Yaw * k, 0);
        var half = Mathf.Lerp(height / d, MathF.Tan(Mathf.DegToRad(26)), k);
        Projection = ProjectionType.Frustum;
        KeepAspect = KeepAspectEnum.Height;
        Near = Near_;
        Far = FarSight;
        Size = 2 * Near_ * half;
        FrustumOffset = new Vector2((Pan.X - (Covered.X - Covered.Z) / 2) * aspect, Pan.Y - offset) * Size * (1 - k);
    }

    /// <summary>Where a place of the table shows on the screen, in points.</summary>
    public Vector2 OnScreen(Vector3 at) => UnprojectPosition(new(at.X, at.Z, -at.Y));

    /// <summary>The place at a height over the table under a point of the screen.</summary>
    public Vector3 OnTable(Vector2 point, float z = 0)
    {
        Vector3 o = ProjectRayOrigin(point), d = ProjectRayNormal(point);
        var t = Math.Abs(d.Y) < 1e-5f ? 0 : (z - o.Y) / d.Y;
        var p = o + d * t;
        return new(p.X, -p.Z, z);
    }
}
