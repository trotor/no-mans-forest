using System.Linq;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>
/// The outfits on show (spec 2026-12-26-tips-design §7): three men on forest ground in the one looked at, words beside them, and a
/// button with a picture for each outfit. What it means is for the page to say.
/// </summary>
public partial class OutfitPicker : VBoxContainer
{
    public Texture2D Pictures { get; init; } = null!;
    public string Language { get; init; } = "en";
    public string Shown { get; set; } = Outfits.Grey;
    /// <summary>Beside the men.</summary>
    public VBoxContainer Words { get; } = Ui.Column(6);

    private readonly Button[] _buttons = new Button[Outfits.All.Count];
    private Ground _men = null!;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _men = new Ground { Pictures = Pictures, CustomMinimumSize = new Vector2(248, 98) };
        Words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var top = Ui.Row(_men, Words);
        top.AddThemeConstantOverride("separation", 14);
        top.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(top);
        var row = Ui.Row();
        row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        for (int i = 0; i < _buttons.Length; i++)
        {
            string outfit = Outfits.All[i];
            var button = _buttons[i] = Ui.TouchButton("", () => Look(outfit));
            button.CustomMinimumSize = new Vector2(84, 66);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            // The man from the hat to the belt.
            var man = new TextureRect
            {
                Texture = new AtlasTexture { Atlas = Pictures, Region = new Rect2(78, i * ArtLibrary.ShownSize + 52, 132, 108) }, MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            };
            man.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            (man.OffsetTop, man.OffsetBottom) = (3, -21);
            var name = new Label { Text = Outfits.Name(outfit, Language), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            Ui.InkOn(name, Nmf.Game.Look.Chalk, 14);
            name.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
            (name.OffsetTop, name.OffsetBottom) = (-23, -3);
            button.AddChild(man);
            button.AddChild(name);
            row.AddChild(button);
        }
        AddChild(row);
        Look(Shown);
    }

    private void Look(string outfit)
    {
        Shown = outfit;
        _men.Row = Outfits.All.ToList().IndexOf(outfit);
        _men.QueueRedraw();
        for (int i = 0; i < _buttons.Length; i++)
        {
            bool on = Outfits.All[i] == outfit;
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                _buttons[i].AddThemeStyleboxOverride(state, on ? Nmf.Game.Look.PlateOn() : Nmf.Game.Look.Plate());
        }
    }

    /// <summary>A piece of forest ground with the three men on it.</summary>
    private sealed partial class Ground : Control
    {
        public Texture2D Pictures { get; init; } = null!;
        public int Row { get; set; }

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            ClipContents = true;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }

        public override void _Draw()
        {
            DrawStyleBox(new StyleBoxFlat { BgColor = new Color("55613f"), BorderColor = Nmf.Game.Look.PaperEdge, CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8, BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2 }, new Rect2(Vector2.Zero, Size));
            const int cell = ArtLibrary.ShownSize;
            // Each picture of the show with the empty edges cut off, side by side.
            Rect2[] parts = [new(72, 46, 144, 196), new(372 - cell, 46, 184, 196), new(596 - 2 * cell, 66, 184, 196)];
            float scale = (Size.Y - 10) / 196, x = 0;
            foreach (var part in parts)
                x += part.Size.X * scale;
            x = (Size.X - x) / 2;
            for (int i = 0; i < parts.Length; i++)
            {
                var size = parts[i].Size * scale;
                DrawSetTransform(new Vector2(x + size.X * 0.5f, 5 + size.Y * 0.88f), 0, new Vector2(1, 0.4f));
                DrawCircle(Vector2.Zero, size.Y * 0.24f, new Color(0, 0, 0, 0.22f));
                DrawSetTransform(Vector2.Zero);
                DrawTextureRectRegion(Pictures, new Rect2(new Vector2(x, 5), size), new Rect2(parts[i].Position + new Vector2(i * cell, Row * cell), parts[i].Size));
                x += size.X;
            }
        }
    }
}
