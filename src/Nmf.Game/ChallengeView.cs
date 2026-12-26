using System;
using System.Collections.Generic;
using Godot;
using Nmf.Client.Mission;
using Nmf.Content.Missions;

namespace Nmf.Game;

/// <summary>A friend's code, typed or pasted with the whole message round it (spec 2026-12-26-daily-battle-design §3).</summary>
public partial class ChallengeView : CanvasLayer
{
    public IReadOnlyList<MissionLoader.Entry> Missions { get; set; } = [];
    public string Build { get; set; } = "";
    public string Language { get; set; } = "en";
    /// <summary>The mission and the seed.</summary>
    public Action<string, ulong> Chosen { get; set; } = (_, _) => { };
    public Action BackPressed { get; set; } = () => { };

    private LineEdit _field = null!;
    private Label _says = null!;
    private Button _play = null!;
    private Challenge _challenge = new(null, null, false);

    public override void _Ready()
    {
        Layer = 11; // over the list of missions
        bool fi = Language == "fi";
        var sheet = new Sheet
        {
            Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Widest = 560, Heading = fi ? "Kaverin haaste" : "A friend's challenge",
            CloseText = fi ? "Takaisin" : "Back", Closed = () => BackPressed(),
        };
        AddChild(sheet);
        _field = new LineEdit
        {
            PlaceholderText = fi ? "Koodi tai koko viesti" : "The code or the whole message", CustomMinimumSize = new Vector2(0, 48),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClearButtonEnabled = true,
        };
        _field.AddThemeFontSizeOverride("font_size", 20);
        _field.TextChanged += _ => Look();
        _field.TextSubmitted += _ =>
        {
            _field.ReleaseFocus(); // the keyboard goes away, code or no code
            Play();
        };
        var paste = Ui.TouchButton(fi ? "Liitä" : "Paste", () =>
        {
            _field.Text = DisplayServer.ClipboardGet().ReplaceLineEndings(" ").Trim();
            Look();
        });
        var row = Ui.Row(_field, paste);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        sheet.Body.AddChild(row);
        _says = Sheet.Text(sheet.Body, "", 18);
        _play = Ui.TouchButton(fi ? "Pelaa" : "Play", Play);
        _play.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Ui.Highlight(_play);
        sheet.Footer.AddChild(_play);
        Look();
    }

    private void Look()
    {
        _challenge = Challenge.Read(_field.Text, Missions, Build);
        _says.Text = _challenge.Text(_field.Text, Language);
        _says.Visible = _says.Text.Length > 0;
        _play.Disabled = _challenge.Mission is null;
    }

    private void Play()
    {
        if (_challenge is { Mission: { } mission, Code: { } code })
            Chosen(mission.Id, code.Seed);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        BackPressed();
    }
}
