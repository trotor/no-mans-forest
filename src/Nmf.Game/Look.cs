using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nmf.Game;

/// <summary>
/// What the interface is made of (spec 2026-12-26-look-design §3), in the colours of the start page: painted steel for what is
/// pressed, brass for what is chosen, map paper for what is read.
/// </summary>
internal static class Look
{
    public static readonly Color Spruce = new("14211f"), Steel = new("33443a"), SteelEdge = new("5d7060"), SteelLip = new("131c18");
    public static readonly Color Brass = new("dda94a"), BrassEdge = new("f7dc92"), BrassLip = new("7c5420");
    public static readonly Color Paper = new("eadfc3"), PaperEdge = new("a48f63"), Ink = new("2a2115");
    public static readonly Color Chalk = new("f3eede"), Fit = new("8cc66a"), Hurt = new("f2b63c"), Alarm = new("d8492f");

    public static PlateStyle Plate(float side = 10, float ends = 6) => new PlateStyle { Face = Steel, Edge = SteelEdge, Lip = SteelLip }.Margins(side, ends);

    public static PlateStyle PlateLit(float side = 10, float ends = 6) => new PlateStyle { Face = new Color("45584a"), Edge = new Color("8fa48c"), Lip = SteelLip }.Margins(side, ends);

    /// <summary>Held down, or switched on: sunk, with a brass rim.</summary>
    public static PlateStyle PlateOn(float side = 10, float ends = 6) => new PlateStyle { Face = new Color("4c5535"), Edge = Brass, Lip = SteelLip, Rim = 2, Sunk = true }.Margins(side, ends);

    public static PlateStyle PlateOff(float side = 10, float ends = 6) => new PlateStyle { Face = new Color("4a524a90"), Edge = new Color("6a726850"), Lip = new Color("13181540") }.Margins(side, ends);

    /// <summary>The button to press if in doubt.</summary>
    public static PlateStyle BrassPlate(bool down = false, float side = 10, float ends = 6) =>
        new PlateStyle { Face = down ? new Color("b98832") : Brass, Edge = BrassEdge, Lip = BrassLip, Sunk = down }.Margins(side, ends);

    /// <summary>A dark sheet of metal that things lie on.</summary>
    public static PlateStyle Panel(float margin = 12) => new PlateStyle { Face = new Color("1c2a26f4"), Edge = new Color("4d5f52"), Lip = new Color("0b1210"), Radius = 10, Shade = 14 }.Margins(margin, margin);

    public static PlateStyle PaperSheet(float margin = 16) =>
        new PlateStyle { Face = Paper, Edge = PaperEdge, Lip = new Color("8a754c"), Radius = 4, Grain = PaperGrain, GrainStrength = 1f, Shade = 16, Aged = true }.Margins(margin, margin);

    public static readonly Texture2D SteelGrain = Speckle(7, 0.05f, 2), PaperGrain = Speckle(11, 0.05f, 5);

    /// <summary>Lighter above, darker below.</summary>
    public static readonly Texture2D Fall = Column(new Color(1, 1, 1, 0.13f), new Color(1, 1, 1, 0), new Color(0, 0, 0, 0.2f));

    /// <summary>Old paper, browner toward its edges; and the dusk round the edges of the screen.</summary>
    public static readonly Texture2D Browned = Round(new Color(0.45f, 0.28f, 0.08f, 0), new Color(0.45f, 0.28f, 0.08f, 0.26f), 0.55f);
    public static readonly Texture2D Dusk = Round(new Color(0.02f, 0.05f, 0.06f, 0), new Color(0.02f, 0.05f, 0.06f, 0.62f), 0.62f);

    private static GradientTexture2D Column(Color top, Color middle, Color bottom) => new()
    {
        Width = 4, Height = 64, FillFrom = Vector2.Zero, FillTo = new Vector2(0, 1),
        Gradient = new Gradient { Offsets = [0, 0.45f, 1], Colors = [top, middle, bottom] },
    };

    private static GradientTexture2D Round(Color heart, Color edge, float from) => new()
    {
        Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1.08f, 1.08f),
        Gradient = new Gradient { Offsets = [0, from, 1], Colors = [heart, heart, edge] },
    };

    /// <summary>Fine unevenness that repeats without a seam: <paramref name="stretch"/> makes fibres of the grains.</summary>
    private static ImageTexture Speckle(int seed, float strength, int stretch)
    {
        const int size = 128;
        var rng = new Random(seed);
        var values = new float[size * size];
        for (int i = 0; i < 5200; i++)
        {
            int x = rng.Next(size), y = rng.Next(size), n = rng.Next(1, stretch + 1);
            float v = (float)(rng.NextDouble() * 2 - 1);
            for (int k = 0; k < n; k++)
                values[y * size + (x + k) % size] += v;
        }
        var data = new byte[size * size * 4];
        for (int i = 0; i < values.Length; i++)
        {
            byte tone = values[i] > 0 ? (byte)255 : (byte)0;
            (data[i * 4], data[i * 4 + 1], data[i * 4 + 2]) = (tone, tone, tone);
            data[i * 4 + 3] = (byte)(Math.Min(1.6f, Math.Abs(values[i])) * strength * 255);
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rgba8, data));
    }

    /// <summary>A heavier, slightly narrower cut of the game's font, for names and buttons.</summary>
    public static readonly FontVariation Bold = new()
    {
        BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.55f, VariationTransform = new Transform2D(0.95f, 0, 0, 1, 0, 0),
    };

    /// <summary>The dark round the edges of the battlefield, under the buttons.</summary>
    public static TextureRect Vignette()
    {
        var dusk = new TextureRect { Texture = Dusk, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
        dusk.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return dusk;
    }

    /// <summary>The styles of every button, tick, switch and slider.</summary>
    public static void Dress(Theme theme, string narrow)
    {
        theme.SetStylebox("panel", "PanelContainer", Panel());
        foreach (var (type, side) in new[] { ("Button", 10f), (narrow, 6f) })
        {
            theme.SetStylebox("normal", type, Plate(side));
            theme.SetStylebox("hover", type, PlateLit(side));
            theme.SetStylebox("pressed", type, PlateOn(side));
            theme.SetStylebox("hover_pressed", type, PlateOn(side));
            theme.SetStylebox("disabled", type, PlateOff(side));
        }
        theme.SetFont("font", "Button", Bold);
        theme.SetColor("font_color", "Button", Chalk);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_pressed_color", "Button", BrassEdge);
        theme.SetColor("font_hover_pressed_color", "Button", BrassEdge);
        theme.SetColor("font_disabled_color", "Button", Chalk with { A = 0.5f });
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color" })
            theme.SetColor(state, "Button", Chalk);
        foreach (var state in new[] { "icon_pressed_color", "icon_hover_pressed_color" })
            theme.SetColor(state, "Button", BrassEdge);
        theme.SetColor("icon_disabled_color", "Button", Chalk with { A = 0.45f });
        theme.SetConstant("icon_max_width", "Button", 22);
        theme.SetConstant("h_separation", "Button", 6);

        foreach (var type in new[] { "CheckBox", "CheckButton" })
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                theme.SetStylebox(state, type, new StyleBoxEmpty()); // a tick and its words, on what they lie on
            theme.SetConstant("icon_max_width", type, 0);
            theme.SetConstant("h_separation", type, 10);
            foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color", "icon_disabled_color" })
                theme.SetColor(state, type, Colors.White);
        }
        theme.SetIcon("unchecked", "CheckBox", Glyphs.Svg("""<rect x="2" y="2" width="20" height="20" rx="4" fill="#fbf5e2" stroke="#6d5b36" stroke-width="2"/>""", 24, 24, 1));
        theme.SetIcon("checked", "CheckBox", Glyphs.Svg("""<rect x="2" y="2" width="20" height="20" rx="4" fill="#33443a" stroke="#131c18" stroke-width="2"/><path d="M6.5 12.5 L10.5 16.5 L17.5 7.5" fill="none" stroke="#f7dc92" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>""", 24, 24, 1));
        theme.SetIcon("unchecked", "CheckButton", Glyphs.Svg("""<rect x="1" y="1" width="50" height="26" rx="13" fill="#0f1614" stroke="#5d7060" stroke-width="2"/><circle cx="14" cy="14" r="9" fill="#93a08f"/>""", 52, 28, 1));
        theme.SetIcon("checked", "CheckButton", Glyphs.Svg("""<rect x="1" y="1" width="50" height="26" rx="13" fill="#7c5420" stroke="#f7dc92" stroke-width="2"/><circle cx="38" cy="14" r="9" fill="#f7dc92"/>""", 52, 28, 1));

        var grab = Glyphs.Svg("""<circle cx="14" cy="14" r="12" fill="#33443a" stroke="#131c18" stroke-width="2"/><circle cx="14" cy="14" r="5" fill="#dda94a"/>""", 28, 28, 1);
        foreach (var state in new[] { "grabber", "grabber_highlight", "grabber_disabled" })
            theme.SetIcon(state, "HSlider", grab);
        theme.SetStylebox("slider", "HSlider", Groove(new Color("b7a681"), 4));
        foreach (var state in new[] { "grabber_area", "grabber_area_highlight" })
            theme.SetStylebox(state, "HSlider", Groove(new Color("8a6428"), 4));
        theme.SetStylebox("scroll", "VScrollBar", Groove(new Color(0, 0, 0, 0.12f), 3));
        foreach (var state in new[] { "grabber", "grabber_highlight", "grabber_pressed" })
            theme.SetStylebox(state, "VScrollBar", Groove(new Color(0.35f, 0.28f, 0.16f, 0.7f), 3));
        // Fields to write in lie on the paper of a sheet.
        StyleBoxFlat Field(Color edge)
        {
            var box = new StyleBoxFlat { BgColor = new Color(1, 0.98f, 0.92f, 0.75f), BorderColor = edge, ContentMarginLeft = 12, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 };
            box.SetBorderWidthAll(2);
            box.SetCornerRadiusAll(6);
            return box;
        }
        theme.SetStylebox("normal", "LineEdit", Field(new Color(0.4f, 0.32f, 0.18f, 0.5f)));
        theme.SetStylebox("focus", "LineEdit", Field(new Color("8a6428")));
        theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetColor("font_placeholder_color", "LineEdit", Ink with { A = 0.5f });
        theme.SetColor("caret_color", "LineEdit", Ink);
        foreach (string state in new[] { "clear_button_color", "clear_button_color_pressed" })
            theme.SetColor(state, "LineEdit", Ink with { A = 0.6f });
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(0.4f, 0.32f, 0.18f, 0.5f), Thickness = 2 });
    }

    private static StyleBoxFlat Groove(Color colour, float half)
    {
        var box = new StyleBoxFlat { BgColor = colour };
        box.SetCornerRadiusAll((int)half);
        box.SetContentMarginAll(half);
        return box;
    }
}

/// <summary>
/// A plate with some body to it: a shadow, a dark lip under it, a face lit from above, a rim, a grain. Drawn, not a picture, so it
/// is sharp on every screen.
/// </summary>
public partial class PlateStyle : StyleBox
{
    public Color Face { get; set; }
    public Color Edge { get; set; }
    public Color Lip { get; set; }
    public int Rim { get; set; } = 1;
    public int Radius { get; set; } = 7;
    public int Shade { get; set; } = 5;
    public bool Sunk { get; set; }
    public bool Aged { get; set; }
    public Texture2D? Grain { get; set; }
    public float GrainStrength { get; set; } = 1;

    private const float LipHeight = 3;
    private StyleBoxFlat? _lip, _face;

    public PlateStyle Margins(float side, float ends)
    {
        ContentMarginLeft = ContentMarginRight = side;
        // The words go down with the plate.
        ContentMarginTop = ends + (Sunk ? 1 : 0);
        ContentMarginBottom = ends + (Sunk ? 1 : 2);
        return this;
    }

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        if (_lip is null || _face is null)
        {
            _lip = new StyleBoxFlat { BgColor = Lip, ShadowColor = new Color(0, 0, 0, 0.32f * Lip.A), ShadowSize = Shade, ShadowOffset = new Vector2(0, Shade * 0.35f) };
            _lip.SetCornerRadiusAll(Radius + 1);
            _face = new StyleBoxFlat { BgColor = Face, BorderColor = Edge };
            _face.SetCornerRadiusAll(Radius);
            _face.SetBorderWidthAll(Rim);
        }
        _lip.Draw(toCanvasItem, rect);
        var face = Sunk ? new Rect2(rect.Position + new Vector2(0, 2), rect.Size - new Vector2(0, 3)) : new Rect2(rect.Position, rect.Size - new Vector2(0, LipHeight));
        _face.Draw(toCanvasItem, face);
        var inside = face.Grow(-Rim - 1);
        if (inside.Size.X <= 0 || inside.Size.Y <= 0)
            return;
        if (Aged)
            RenderingServer.CanvasItemAddTextureRect(toCanvasItem, inside, Look.Browned.GetRid());
        else
            RenderingServer.CanvasItemAddTextureRect(toCanvasItem, inside, Look.Fall.GetRid(), false, Colors.White with { A = Face.A });
        RenderingServer.CanvasItemAddTextureRect(toCanvasItem, inside, (Grain ?? Look.SteelGrain).GetRid(), true, new Color(1, 1, 1, GrainStrength * Face.A));
    }
}
