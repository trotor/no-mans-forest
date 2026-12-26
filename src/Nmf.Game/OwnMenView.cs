using System;
using System.Collections.Generic;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>A supporter's own names and faces for the men (spec 2026-12-26-tips-design §2).</summary>
public partial class OwnMenView : CanvasLayer
{
    /// <summary>The men by their own names, rank first.</summary>
    public IReadOnlyList<string> Men { get; set; } = [];
    public IReadOnlyDictionary<string, ManLook> Looks { get; set; } = new Dictionary<string, ManLook>();
    public Texture2D Faces { get; set; } = null!;
    public string Language { get; set; } = "en";
    public Action<string, ManLook> Changed { get; set; } = (_, _) => { };
    public Action BackPressed { get; set; } = () => { };

    public override void _Ready()
    {
        Layer = 11; // over the support page
        bool fi = Language == "fi";
        var sheet = new Sheet
        {
            Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Widest = 640, Heading = fi ? "Omat miehet" : "Your men", CloseText = fi ? "Valmis" : "Done", Closed = () => BackPressed(),
        };
        AddChild(sheet);
        Sheet.Text(sheet.Body, fi ? "Vaihda kasvot napauttamalla ja kirjoita nimi. Tehtävien käskyissä miehillä on alkuperäiset nimensä."
            : "Tap a face to change it, and write a name. In the missions' orders the men have their original names.");
        foreach (string man in Men)
            Row(sheet.Body, man);
    }

    private void Row(Container parent, string man)
    {
        var look = Looks.GetValueOrDefault(man) ?? new ManLook();
        int cut = man.LastIndexOf(' ');
        var portrait = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(4, 4), Size = new Vector2(48, 48),
        };
        // No face chosen: he has the one his place in the mission gives.
        var any = new Label
        {
            Text = "?", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = new Vector2(56, 56),
        };
        Ui.InkOn(any, Look.Chalk, 26);
        void Show()
        {
            const float side = ArtLibrary.PortraitSize;
            portrait.Texture = new AtlasTexture { Atlas = Faces, Region = new Rect2((look.Face ?? 0) * side, 0, side, side) };
            portrait.Visible = !(any.Visible = look.Face is null);
        }
        var face = Ui.TouchButton("", () =>
        {
            look = look with { Face = look.Face is not { } now ? 0 : now + 1 < ManLook.Faces ? now + 1 : null };
            Show();
            Changed(man, look);
        });
        face.CustomMinimumSize = new Vector2(56, 56);
        face.AddChild(portrait);
        face.AddChild(any);
        Show();
        var rank = new Label { Text = cut < 0 ? "" : man[..cut], CustomMinimumSize = new Vector2(52, 0), VerticalAlignment = VerticalAlignment.Center };
        Ui.InkOn(rank, Sheet.Ink, 18);
        var name = new LineEdit
        {
            Text = look.Name?.Replace('\u00A0', ' ') ?? "", PlaceholderText = man[(cut + 1)..], MaxLength = ManLook.LongestName, CustomMinimumSize = new Vector2(0, 48),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClearButtonEnabled = true,
        };
        name.AddThemeFontSizeOverride("font_size", 20);
        name.TextChanged += text =>
        {
            look = look with { Name = text };
            Changed(man, look);
        };
        name.TextSubmitted += _ => name.ReleaseFocus();
        var row = Ui.Row(face, rank, name);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(row);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        BackPressed();
    }
}
