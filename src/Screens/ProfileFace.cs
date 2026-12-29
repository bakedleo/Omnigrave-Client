using Godot;

namespace Omnigrave.Screens;

/// <summary>A player's picture, or the first letter of the name on a small plate.</summary>
public partial class Face : Control
{
    readonly string _letter = "?";
    readonly CardArt? _picture;

    public Face() { }
    public Face(string name, J picture, float size = 24) : this(name, picture.Str, size) { }
    /// <summary>`picture` is the id the server gives with a player; empty when there is none.</summary>
    public Face(string name, string picture, float size = 24)
    {
        CustomMinimumSize = new(size, size);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        if (name != "") _letter = char.ConvertFromUtf32(char.ConvertToUtf32(name, 0)).ToUpperInvariant();
        if (picture != "") AddChild((_picture = new CardArt("/api/v1/me/pictures/" + Api.Part(picture)) { StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered }).Fill());
        if (_picture is not null) _picture.Draw += QueueRedraw;
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        Brush.Slant(GetCanvasItem(), r, 135, (Look.PlateHi, 0), (Look.PlateLo, 1));
        Brush.Frame(GetCanvasItem(), r, Look.Line2);
        if (_picture?.Texture is not null) return;
        var font = Look.Display(700);
        var px = (int)(Size.Y * .48f);
        var wide = font.GetStringSize(_letter, HorizontalAlignment.Left, -1, px).X;
        DrawString(font, new((Size.X - wide) / 2, (Size.Y + font.GetAscent(px) - font.GetDescent(px)) / 2), _letter, HorizontalAlignment.Left, -1, px, Look.Gold2);
    }
}
