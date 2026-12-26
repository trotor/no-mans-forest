using System;
using Godot;

namespace Nmf.Game;

/// <summary>
/// While a saved mission is played again to where it was left (spec 2026-12-25-touch-ui-tips-design §8): how far it is. The
/// playing goes on beside the drawing, so the bar moves and the system does not think the game has stopped.
/// </summary>
public partial class ResumeView : CanvasLayer
{
    public string Title { get; set; } = "";
    /// <summary>From 0 to 1.</summary>
    public Func<double> Done { get; set; } = () => 0;

    private ProgressBar _bar = null!;

    public override void _Ready()
    {
        var root = new Control { Theme = Ui.TouchTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        var centre = new CenterContainer();
        centre.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(centre);
        var column = Ui.Column(16);
        var title = new Label { Text = Title, HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 20);
        column.AddChild(title);
        _bar = new ProgressBar { MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(320, 12) };
        _bar.AddThemeStyleboxOverride("fill", Ui.Box(new Color(0.85f, 0.72f, 0.36f), new Color(0.85f, 0.72f, 0.36f), 0, 0));
        _bar.AddThemeStyleboxOverride("background", Ui.Box(new Color(0.2f, 0.21f, 0.16f), new Color(0.38f, 0.41f, 0.28f), 1, 0));
        column.AddChild(_bar);
        centre.AddChild(column);
    }

    public override void _Process(double delta) => _bar.Value = Done();
}
