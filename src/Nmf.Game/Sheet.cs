using System;
using Godot;

namespace Nmf.Game;

/// <summary>
/// A sheet of paper with a heading, a body that scrolls by finger and by wheel, and a row of buttons under it: the screens
/// that are the same on every device are put together on it (spec 2026-12-25-touch-ui-tips-design §7). It keeps clear of the
/// notch and is no higher than what is on it.
/// </summary>
public partial class Sheet : Control
{
    public static readonly Color Paper = Look.Paper;
    public static readonly Color Edge = Look.PaperEdge;
    public static readonly Color Ink = Look.Ink;
    public static readonly Color Alarm = new(0.6f, 0.12f, 0.08f);

    public string Heading { get; init; } = "";
    /// <summary>The widest it gets; a small screen is filled.</summary>
    public float Widest { get; init; } = 720;
    /// <summary>What lies behind it: opaque for a page of its own, see-through over the game.</summary>
    public Color Behind { get; init; } = new(0.09f, 0.1f, 0.07f);
    public string CloseText { get; init; } = "";
    public Action? Closed { get; init; }

    /// <summary>What the sheet holds, one under the other.</summary>
    public VBoxContainer Body { get; } = Ui.Column(10);
    /// <summary>Buttons that stay in sight; left out when there are none.</summary>
    public HBoxContainer Footer { get; } = Ui.Row();
    public ScrollContainer Scroll { get; } = Ui.Scroll();

    private PanelContainer _paper = null!;
    private VBoxContainer _column = null!;
    private Control _head = null!, _line = null!;

    public override void _Ready()
    {
        Theme = Ui.TouchTheme();
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var behind = new ColorRect { Color = Behind, MouseFilter = MouseFilterEnum.Ignore };
        behind.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(behind);
        _paper = new PanelContainer();
        _paper.AddThemeStyleboxOverride("panel", Look.PaperSheet(18));
        AddChild(_paper);
        _column = Ui.Column(8);
        _paper.AddChild(_column);

        var head = Ui.Row();
        var title = new Label { Text = Heading, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        Ui.InkOn(title, Ink, 26);
        title.AddThemeFontOverride("font", Look.Bold);
        head.AddChild(title);
        if (Closed is not null)
            head.AddChild(Ui.TouchButton(CloseText, () => Closed()));
        _column.AddChild(_head = head);
        _column.AddChild(_line = new HSeparator());
        Body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        var clear = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        clear.AddThemeConstantOverride("margin_right", 14); // of the scroll bar
        clear.AddChild(Body);
        Scroll.AddChild(clear);
        _column.AddChild(Scroll);
        _column.AddChild(Footer);
        Fit();
    }

    private bool _scrolls, _typing;

    public override void _Process(double delta)
    {
        if (!_scrolls)
            Ui.LetScroll(Body); // the body is full by the first frame
        _scrolls = true;
        Fit();
    }

    private void Fit()
    {
        // While a name or a code is typed the keyboard has over half of a phone: the rest is for the field.
        float keyboard = TouchScale.Keyboard(GetViewport());
        _head.Visible = _line.Visible = keyboard == 0;
        Footer.Visible = keyboard == 0 && Footer.GetChildCount() > 0;
        var safe = TouchScale.Screen(GetViewport()).Safe;
        if (keyboard > 0)
            safe = safe with { H = Mathf.Max(60, GetViewport().GetVisibleRect().Size.Y - keyboard - safe.Y) };
        if (keyboard > 0 && !_typing && GetViewport().GuiGetFocusOwner() is { } field && Body.IsAncestorOf(field))
            Callable.From(() => Scroll.EnsureControlVisible(field)).CallDeferred();
        _typing = keyboard > 0;
        float width = Mathf.Min(Widest, safe.W);
        // All but the body: what the paper would take with nothing scrolling.
        float rest = _paper.GetCombinedMinimumSize().Y - Scroll.GetCombinedMinimumSize().Y;
        float height = Mathf.Min(rest + Body.GetCombinedMinimumSize().Y + 2, safe.H);
        var size = new Vector2(width, height);
        if (_paper.Size != size)
            _paper.Size = size;
        _paper.Position = new Vector2(safe.X + (safe.W - width) / 2, safe.Y + (safe.H - height) / 2);
    }

    /// <summary>A line of ink that goes on to the next one when it is long.</summary>
    public static Label Text(Container parent, string text, int size = 16, Color? colour = null)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Ui.InkOn(label, colour ?? Ink, size);
        parent.AddChild(label);
        return label;
    }

    /// <summary>A wide button of a list: what it is, and smaller what there is to know of it.</summary>
    public static Button Item(Container parent, string title, string detail, Action pressed, bool primary = false, bool disabled = false)
    {
        var button = new ItemButton { Title = title, Detail = detail, Primary = primary, Disabled = disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }
}

/// <summary>A button with a title and smaller lines under it, as high as they need and never lower than a finger.</summary>
public partial class ItemButton : Button
{
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    /// <summary>The one to press if in doubt.</summary>
    public bool Primary { get; set; }

    private const float Pad = 14;
    private VBoxContainer _lines = null!;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        if (Primary)
            Ui.Highlight(this);
        _lines = Ui.Column(0);
        _lines.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_lines);
        Line(Title, Primary ? 20 : 18, 1);
        ((Label)_lines.GetChild(0)).AddThemeFontOverride("font", Look.Bold);
        if (Detail.Length > 0)
            Line(Detail, 14, 0.8f);
        Resized += Fit;
        Fit();
    }

    public override void _Process(double delta) => Fit(); // the lines know their height only after they have wrapped

    private void Line(string text, int size, float strength)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        var colour = Primary ? new Color(0.12f, 0.1f, 0.05f) : new Color(0.93f, 0.92f, 0.84f);
        Ui.InkOn(label, colour with { A = Disabled ? 0.6f : strength }, size);
        _lines.AddChild(label);
    }

    private void Fit()
    {
        float width = Mathf.Max(0, Size.X - 2 * Pad);
        if (!Mathf.IsEqualApprox(_lines.Size.X, width))
            _lines.Size = new Vector2(width, 0);
        float need = _lines.GetCombinedMinimumSize().Y;
        float height = Mathf.Max(48, need + 14);
        if (!Mathf.IsEqualApprox(CustomMinimumSize.Y, height))
            CustomMinimumSize = new Vector2(CustomMinimumSize.X, height);
        _lines.Size = new Vector2(width, need);
        _lines.Position = new Vector2(Pad, (Size.Y - need) / 2);
    }
}
