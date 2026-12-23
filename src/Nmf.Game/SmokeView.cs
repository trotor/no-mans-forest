using Godot;
using Nmf.Client.Effects;

namespace Nmf.Game;

/// <summary>Smoke and dust drifting over the men and the trees, under the fog (spec 2026-12-24-graphics-design §3).</summary>
public partial class SmokeView : Node2D
{
    private static readonly Color SmokeColour = new(0.74f, 0.74f, 0.71f), DustColour = new(0.42f, 0.34f, 0.24f), SnowDust = new(0.93f, 0.95f, 1f);

    /// <summary>A round patch with no edge: a puff of smoke, or the light of a flash.</summary>
    internal static readonly Texture2D Soft = SoftDisc();
    private bool _drawn;

    public CombatEffects Effects { get; set; } = null!;
    public bool Winter { get; set; }

    private static GradientTexture2D SoftDisc()
    {
        var gradient = new Gradient { Offsets = [0f, 0.45f, 1f], Colors = [new Color(1, 1, 1, 0.95f), new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0)] };
        return new GradientTexture2D
        {
            Gradient = gradient, Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
        };
    }

    public override void _Ready() => TextureFilter = TextureFilterEnum.Linear;

    public override void _Process(double delta)
    {
        bool any = Effects.Smoke.Count > 0;
        if (any || _drawn)
            QueueRedraw();
        _drawn = any;
    }

    public override void _Draw()
    {
        foreach (var puff in Effects.Smoke)
        {
            float r = (float)puff.RadiusCm * Coords.PixelsPerCm;
            var colour = !puff.Dust ? SmokeColour : Winter ? SnowDust : DustColour;
            DrawTextureRect(Soft, new Rect2(Coords.ToPixels(puff.X, puff.Y) - new Vector2(r, r), new Vector2(2 * r, 2 * r)), false, colour with { A = (float)puff.Density });
        }
    }
}
