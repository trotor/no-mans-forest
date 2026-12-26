using System;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace Nmf.Game;

/// <summary>The parts the screens are put together of, large enough for a finger (spec 2026-12-25-touch-ui-tips-design §4, §7).</summary>
internal static partial class Ui
{
    public static Theme TouchTheme()
    {
        var theme = Hud.BuildTheme();
        theme.DefaultFontSize = 16;
        if (TouchScale.On)
        {
            // No finger hovers: the button touched last would stay lit.
            theme.SetStylebox("hover", "Button", theme.GetStylebox("normal", "Button"));
            theme.SetStylebox("hover_pressed", "Button", theme.GetStylebox("pressed", "Button"));
        }
        theme.SetConstant("v_separation", "PopupMenu", 24); // the rows of an opened list
        theme.SetFontSize("font_size", "PopupMenu", 16);
        return theme;
    }

    public static StyleBoxFlat Box(Color fill, Color edge, int border, float margin)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge };
        box.SetBorderWidthAll(border);
        box.SetCornerRadiusAll(5);
        box.SetContentMarginAll(margin);
        return box;
    }

    public static void InkOn(Label label, Color colour, int size)
    {
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeConstantOverride("outline_size", 0);
    }

    public static VBoxContainer Column(int gap)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", gap);
        return column;
    }

    public static HBoxContainer Row(params Control[] parts)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 8);
        foreach (var part in parts)
            row.AddChild(part);
        return row;
    }

    public static Button TouchButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(96, 48) };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>Copies the text, and the button says so.</summary>
    public static void Copy(Button button, string text, string language)
    {
        DisplayServer.ClipboardSet(text);
        button.Text = language == "fi" ? "Kopioitu: liitä viestiin" : "Copied: paste it in a message";
    }

    /// <summary>A sign over the button's words (or, <paramref name="beside"/>, before them).</summary>
    public static T Signed<T>(T button, Glyph glyph, bool beside = false) where T : Button
    {
        button.Icon = Glyphs.Of(glyph);
        button.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        if (beside)
            return button;
        button.IconAlignment = HorizontalAlignment.Center;
        button.VerticalIconAlignment = VerticalAlignment.Top;
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeConstantOverride("h_separation", 0);
        button.AddThemeConstantOverride("icon_max_width", 20);
        button.AddThemeConstantOverride("line_spacing", 0);
        foreach (var (state, style) in new[] { ("normal", Look.Plate(4, 3)), ("hover", TouchScale.On ? Look.Plate(4, 3) : Look.PlateLit(4, 3)), ("pressed", Look.PlateOn(4, 3)), ("hover_pressed", Look.PlateOn(4, 3)), ("disabled", Look.PlateOff(4, 3)) })
            button.AddThemeStyleboxOverride(state, style);
        return button;
    }

    /// <summary>The button to press if in doubt.</summary>
    public static void Highlight(Button button, float side = 10, float ends = 6)
    {
        foreach (var state in new[] { "normal", "hover" })
            button.AddThemeStyleboxOverride(state, Look.BrassPlate(false, side, ends));
        foreach (var state in new[] { "pressed", "hover_pressed" })
            button.AddThemeStyleboxOverride(state, Look.BrassPlate(true, side, ends));
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, Look.Ink);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(state, Look.Ink);
    }

    /// <summary>One of a few, all in sight: a list to open would take two touches.</summary>
    public static HBoxContainer Segments(string[] options, int selected, Action<int> chosen)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        var group = new ButtonGroup();
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            var button = new Button
            {
                Text = options[i], ToggleMode = true, ButtonGroup = group, ButtonPressed = i == selected, FocusMode = Control.FocusModeEnum.None,
                CustomMinimumSize = new Vector2(84, 48),
            };
            button.Pressed += () => chosen(index);
            row.AddChild(button);
        }
        return row;
    }

    /// <summary>
    /// The buttons of a list hand a finger drawn over them on to it: it scrolls, and the button is not pressed. Only for
    /// buttons in a <see cref="Scroll"/>: elsewhere the touch would go on to the map.
    /// </summary>
    public static void LetScroll(Node list)
    {
        foreach (var button in list.FindChildren("*", "BaseButton", recursive: true, owned: false).OfType<BaseButton>())
            button.MouseFilter = Control.MouseFilterEnum.Pass;
    }

    /// <summary>Scrolls up and down; buttons put into it need <see cref="LetScroll"/>.</summary>
    public static ScrollContainer Scroll() => new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, ScrollDeadzone = 10 };

    /// <summary>A dark cover over the whole screen that takes every touch; hidden at first.</summary>
    public static Control Dim()
    {
        var cover = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        cover.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.5f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        cover.AddChild(dim);
        return cover;
    }

    /// <summary>The text without a key in brackets at its end, "Kartta (M)".</summary>
    public static string WithoutKeys(string text) => KeyInBrackets().Replace(text, "");

    [GeneratedRegex(@" \((?:[A-Z]|F\d+|Esc|Enter)\)$")]
    private static partial Regex KeyInBrackets();
}
