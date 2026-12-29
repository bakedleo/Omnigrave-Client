using Godot;

namespace Omnigrave;

/// <summary>Turns the colours of <see cref="Look"/> into a Godot theme. Plain controls look right without more; the variations below are for the rest.</summary>
static class LookTheme
{
    public static StyleBoxFlat Flat(Color fill, Color? edge = null, float x = 0, float y = 0) => new()
    {
        BgColor = fill, BorderColor = edge ?? fill, BorderWidthLeft = edge is null ? 0 : 1, BorderWidthRight = edge is null ? 0 : 1, BorderWidthTop = edge is null ? 0 : 1, BorderWidthBottom = edge is null ? 0 : 1,
        ContentMarginLeft = x, ContentMarginRight = x, ContentMarginTop = y, ContentMarginBottom = y, AntiAliasing = false
    };

    public static T Pad<T>(T box, float x, float y = 0) where T : StyleBox { box.ContentMarginLeft = box.ContentMarginRight = x; box.ContentMarginTop = box.ContentMarginBottom = y; return box; }

    public static Theme Make()
    {
        var t = new Theme { DefaultFont = Look.Sans(), DefaultFontSize = Look.Px(13) };
        var none = new StyleBoxEmpty();
        var focus = Flat(Colors.Transparent, Look.Gold2);
        focus.DrawCenter = false;

        t.SetColor("font_color", "Label", Look.Text);
        t.SetConstant("line_spacing", "Label", 3);

        void Button(string name, string parent, StyleBox normal, StyleBox hover, StyleBox pressed, StyleBox off, Color text, Color over, Color down, int size = 13, int weight = 600)
        {
            if (name is not ("Button" or "OptionButton")) t.SetTypeVariation(name, parent);
            t.SetStylebox("normal", name, normal); t.SetStylebox("hover", name, hover); t.SetStylebox("pressed", name, pressed);
            t.SetStylebox("hover_pressed", name, pressed); t.SetStylebox("disabled", name, off); t.SetStylebox("focus", name, focus);
            foreach (var kind in new[] { "font", "icon" })
            {
                t.SetColor($"{kind}_color" is "icon_color" ? "icon_normal_color" : "font_color", name, text);
                t.SetColor($"{kind}_hover_color", name, over); t.SetColor($"{kind}_pressed_color", name, down); t.SetColor($"{kind}_hover_pressed_color", name, down);
                t.SetColor($"{kind}_focus_color", name, text); t.SetColor($"{kind}_disabled_color", name, Look.Dim);
            }
            t.SetFont("font", name, Look.Sans(weight));
            t.SetFontSize("font_size", name, Look.Px(size));
            t.SetConstant("h_separation", name, 6);
        }

        StyleBoxFlat Face(Color edge, float x) => Flat(Look.Pn2, edge, x);
        foreach (var (name, x, size) in new[] { ("Button", 12f, 13), ("ButtonSmall", 8f, 12), ("ButtonLarge", 16f, 14) })
            Button(name, "Button", Face(Look.Line2, x), Face(Look.Gold, x), Flat(Look.Mix(Look.Gold, Look.Pn2, .15f), Look.Gold, x), Face(Look.Line, x), Look.Text, Look.Gold2, Look.Gold2, size);
        foreach (var (name, x, size) in new[] { ("Primary", 14f, 13), ("PrimarySmall", 8f, 12), ("PrimaryLarge", 18f, 14) })
            Button(name, "Button", Pad(new FoldBox(), x), Pad(new FoldBox { Bright = true }, x), Pad(new FoldBox { Bright = true }, x), Face(Look.Line, x), Look.OnGold, Look.OnGold, Look.OnGold, size, 700);
        Button("Ghost", "Button", Flat(Colors.Transparent, null, 8), Flat(Look.Pn2, null, 8), Flat(Look.Wash, null, 8), Flat(Colors.Transparent, null, 8), Look.Text, Look.Gold2, Look.Gold2);
        Button("Glass", "Button", Flat(Look.Pn.A(.78f), Look.Line2.A(.8f), 10), Flat(Look.Pn.A(.78f), Look.Gold, 10), Flat(Look.Pn.A(.9f), Look.Gold, 10), Flat(Look.Pn.A(.78f), Look.Line, 10), Look.Text, Look.Gold2, Look.Gold2);
        // A row of a list or menu that can be pressed; toggled on it is the chosen one.
        Button("Item", "Button", Flat(Colors.Transparent, null, 12), Flat(Look.Pn2, null, 12), Pad(new ChosenBox { Side = 3, Corner = 9, Fades = true }, 12), Flat(Colors.Transparent, null, 12), Look.Text, Look.Text, Look.Gold2);
        // One of a row of choices (Ui.Choice).
        Button("Choice", "Button", Flat(Colors.Transparent, null, 10), Flat(Look.Pn2, null, 10), Pad(new ChosenBox(), 10), Flat(Colors.Transparent, null, 10), Look.Muted, Look.Text, Look.Gold2, 12, 700);
        // A tab of the title bar.
        Button("Tab", "Button", Pad(new StyleBoxEmpty(), 16), Pad(new StyleBoxEmpty(), 16), Pad(new StyleBoxEmpty(), 16), Pad(new StyleBoxEmpty(), 16), Look.Text.A(.86f), Look.Text, Look.Gold2, 15);
        t.SetFont("font", "Tab", Look.Display());
        Button("Frame", "Button", Flat(Look.Pn.A(.78f)), Flat(Look.Pn2), Flat(Look.Pn2), Flat(Look.Pn), Look.Text, Look.Text, Look.Text);
        Button("FrameClose", "Button", Flat(Look.Pn.A(.78f)), Flat(new Color("c42b3a")), Flat(new Color("a02230")), Flat(Look.Pn), Look.Text, Colors.White, Colors.White);

        var field = Flat(Look.Bg0.A(.62f), Look.Line2, 10, 4);
        var infield = Flat(Look.Bg0.A(.62f), Look.Gold, 10, 4);
        infield.DrawCenter = false;
        foreach (var kind in new[] { "LineEdit", "TextEdit" })
        {
            t.SetStylebox("normal", kind, field); t.SetStylebox("focus", kind, infield); t.SetStylebox("read_only", kind, Flat(Look.Bg1, Look.Line, 10, 4));
            t.SetColor("font_color", kind, Look.Text); t.SetColor("font_placeholder_color", kind, Look.Dim); t.SetColor("caret_color", kind, Look.Gold2);
            t.SetColor("selection_color", kind, Look.Gold.A(.4f)); t.SetColor("font_selected_color", kind, Look.Text);
        }

        Button("OptionButton", "Button", Flat(Look.Bg0.A(.62f), Look.Line2, 10), Flat(Look.Bg0.A(.62f), Look.Gold, 10), Flat(Look.Bg0.A(.62f), Look.Gold, 10), Flat(Look.Bg0.A(.4f), Look.Line, 10), Look.Text, Look.Text, Look.Gold2);
        t.SetIcon("arrow", "OptionButton", Look.Icon("chev", 14)); t.SetConstant("arrow_margin", "OptionButton", 8); t.SetConstant("modulate_arrow", "OptionButton", 1);

        t.SetStylebox("panel", "PopupMenu", Flat(Look.Pn, Look.Edge, 4, 4)); t.SetStylebox("hover", "PopupMenu", Flat(Look.Wash));
        t.SetColor("font_color", "PopupMenu", Look.Text); t.SetColor("font_hover_color", "PopupMenu", Look.Gold2);
        t.SetConstant("v_separation", "PopupMenu", 12); t.SetConstant("item_start_padding", "PopupMenu", 8); t.SetConstant("item_end_padding", "PopupMenu", 12);
        var dot = new Image[2];
        t.SetIcon("radio_checked", "PopupMenu", Look.Icon("check", 14)); t.SetIcon("radio_unchecked", "PopupMenu", Blank(14)); t.SetIcon("checked", "PopupMenu", Look.Icon("check", 14)); t.SetIcon("unchecked", "PopupMenu", Blank(14));

        t.SetStylebox("panel", "Panel", new PlateBox()); t.SetStylebox("panel", "PanelContainer", new PlateBox());
        t.SetTypeVariation("Bare", "PanelContainer"); t.SetStylebox("panel", "Bare", none);
        t.SetTypeVariation("Float", "PanelContainer"); var over_ = Flat(Look.Pn, Look.Edge, 4, 4); over_.ShadowColor = Colors.Black.A(.5f); over_.ShadowSize = 24; over_.ShadowOffset = new(0, 12); t.SetStylebox("panel", "Float", over_);
        t.SetStylebox("panel", "ScrollContainer", none); t.SetStylebox("focus", "ScrollContainer", none);
        t.SetStylebox("panel", "TooltipPanel", Flat(Look.Pn, Look.Edge, 8, 4)); t.SetColor("font_color", "TooltipLabel", Look.Text); t.SetFontSize("font_size", "TooltipLabel", Look.Px(12));

        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            var thumb = Flat(Look.Line2, null, 3, 3);
            t.SetStylebox("scroll", bar, Flat(Colors.Transparent, null, 3, 3)); t.SetStylebox("scroll_focus", bar, none);
            t.SetStylebox("grabber", bar, thumb); t.SetStylebox("grabber_highlight", bar, Flat(Look.Dim, null, 3, 3)); t.SetStylebox("grabber_pressed", bar, Flat(Look.Gold, null, 3, 3));
        }

        var rail = Flat(Look.Line, Look.Line2, 0, 3); var full = Flat(Look.Gold, null, 0, 3);
        t.SetStylebox("slider", "HSlider", rail); t.SetStylebox("grabber_area", "HSlider", full); t.SetStylebox("grabber_area_highlight", "HSlider", full); t.SetStylebox("focus", "HSlider", none);
        t.SetIcon("grabber", "HSlider", Knob(Look.Gold)); t.SetIcon("grabber_highlight", "HSlider", Knob(Look.Gold2)); t.SetIcon("grabber_disabled", "HSlider", Knob(Look.Dim));

        t.SetStylebox("background", "ProgressBar", Flat(Look.Line)); t.SetStylebox("fill", "ProgressBar", Flat(Look.Gold));
        t.SetConstant("separation", "HBoxContainer", 8); t.SetConstant("separation", "VBoxContainer", 8);
        t.SetConstant("h_separation", "GridContainer", 8); t.SetConstant("v_separation", "GridContainer", 8); t.SetConstant("h_separation", "HFlowContainer", 8); t.SetConstant("v_separation", "HFlowContainer", 8);
        t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Look.Line }); t.SetConstant("separation", "HSeparator", 1);
        t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = Look.Line, Vertical = true }); t.SetConstant("separation", "VSeparator", 1);
        t.SetColor("default_color", "RichTextLabel", Look.Text); t.SetFont("normal_font", "RichTextLabel", Look.Sans()); t.SetFont("bold_font", "RichTextLabel", Look.Sans(700)); t.SetFontSize("normal_font_size", "RichTextLabel", Look.Px(13)); t.SetFontSize("bold_font_size", "RichTextLabel", Look.Px(13)); t.SetConstant("line_separation", "RichTextLabel", 3);
        return t;
    }

    static ImageTexture Blank(int size) => ImageTexture.CreateFromImage(Image.CreateEmpty(size, size, false, Image.Format.Rgba8));

    static Texture2D Knob(Color c)
    {
        var s = App.Scale;
        var image = new Image();
        image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"16\" height=\"16\"><circle cx=\"8\" cy=\"8\" r=\"7\" fill=\"#{c.ToHtml(false)}\"/></svg>", s);
        var t = ImageTexture.CreateFromImage(image);
        t.SetSizeOverride(new(16, 16));
        return t;
    }
}
