using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>
/// The first page (spec 2026-12-25-touch-ui-tips-design §7): the soldier before the low sun, the name of the game, and a few
/// buttons, the first of which gets the player into the forest. The pictures are made by <c>tools/art/start.py</c>.
/// </summary>
public partial class StartView : CanvasLayer
{
    public IReadOnlyList<StartButton> Buttons { get; set; } = [];
    public string Language { get; set; } = "en";
    public Action<StartButton> Pressed { get; set; } = _ => { };
    /// <summary>The player has left a tip; asked again each frame, as the store answers when it does.</summary>
    public Func<bool> Supporter { get; set; } = () => false;
    /// <summary>Why the mission could not start or go on, if it could not.</summary>
    public string? Error { get; set; }

    /// <summary>Where the sun is on the background and behind the soldier (of his picture's size).</summary>
    private static readonly Vector2 Sun = new(1680, 620), SunBehindHim = new(0.61f, 0.27f);

    private TextureRect _back = null!, _soldier = null!;
    private VBoxContainer _column = null!;
    private PanelContainer _badge = null!;
    private Label _title = null!, _subtitle = null!;

    public override void _Ready()
    {
        var root = new Control { Theme = Ui.TouchTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        _back = Picture(root, "res://start_back.png");
        _soldier = Picture(root, "res://start_soldier.png");

        _column = Ui.Column(8);
        root.AddChild(_column);
        _title = new Label { Text = "No Man's Forest" };
        _title.AddThemeConstantOverride("outline_size", 8);
        _title.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.08f, 0.08f, 0.8f));
        _badge = new PanelContainer { Visible = false, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _badge.AddThemeStyleboxOverride("panel", Look.BrassPlate(false, 10, 4));
        Sheet.Text(_badge, Language == "fi" ? "★ Tukija" : "★ Supporter", 15).AutowrapMode = TextServer.AutowrapMode.Off;
        var top = Ui.Row(_title, _badge);
        top.Alignment = BoxContainer.AlignmentMode.Begin;
        _column.AddChild(top);
        _subtitle = new Label
        {
            Text = Language == "fi" ? "Ryhmätaktiikkaa Karjalan metsissä 1942" : "Squad tactics in the Karelian forest, 1942",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _subtitle.AddThemeFontSizeOverride("font_size", 16);
        _column.AddChild(_subtitle);
        if (Error is { } error)
        {
            var note = new PanelContainer();
            note.AddThemeStyleboxOverride("panel", Ui.Box(Sheet.Paper, Sheet.Alarm, 2, 8));
            Sheet.Text(note, error, 14, Sheet.Alarm);
            _column.AddChild(note);
        }
        // The settings and the support side by side: a phone on its side has room for four rows.
        HBoxContainer? pair = null;
        foreach (var button in Buttons)
        {
            Container into = _column;
            if (button.Action is StartAction.Settings or StartAction.Support && Buttons.Any(b => b.Action == StartAction.Support))
            {
                if (pair is null)
                    _column.AddChild(pair = Ui.Row());
                into = pair;
            }
            Sheet.Item(into, button.Title, button.Detail, () => Pressed(button), button.Primary);
        }
        Place();
    }

    public override void _Process(double delta)
    {
        _badge.Visible = Supporter();
        Place();
    }

    private static TextureRect Picture(Control root, string path)
    {
        var picture = new TextureRect
        {
            Texture = GD.Load<Texture2D>(path), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        root.AddChild(picture);
        return picture;
    }

    private void Place()
    {
        var screen = TouchScale.Screen(GetViewport());
        var view = new Vector2(screen.W, screen.H);
        var safe = screen.Safe;
        bool low = view.Y < 500; // a phone on its side
        float inset = low ? 8 : 40;
        float width = Mathf.Min(low ? 330 : 400, safe.W - 2 * inset);

        // The man on the right, cut off by the lower edge, as large as fits beside the buttons.
        var man = _soldier.Texture.GetSize();
        float room = view.X - (safe.X + inset + width);
        float scale = Mathf.Min(view.Y * 0.94f / man.Y, room * 1.12f / man.X);
        var size = man * scale;
        var at = new Vector2(view.X - room / 2 - size.X / 2 + room * 0.03f, view.Y - size.Y + 1);
        _soldier.Position = at;
        _soldier.Size = size;

        // The background covers the screen, its sun behind his helmet as far as that goes.
        var back = _back.Texture.GetSize();
        float cover = Mathf.Max(Mathf.Max(view.X / back.X, view.Y / back.Y), size.X * 0.42f / 430f);
        var sun = at + SunBehindHim * size - Sun * cover;
        _back.Size = back * cover;
        _back.Position = new Vector2(Mathf.Clamp(sun.X, view.X - back.X * cover, 0), Mathf.Clamp(sun.Y, view.Y - back.Y * cover, 0));

        _title.AddThemeFontSizeOverride("font_size", low ? 32 : 46);
        float height = _column.GetCombinedMinimumSize().Y;
        _column.Size = new Vector2(width, height);
        _column.Position = new Vector2(safe.X + inset, safe.Y + Mathf.Max(0, (safe.H - height) / 2));
    }
}
