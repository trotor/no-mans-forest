using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Art;
using Nmf.Client.Effects;
using Nmf.Sim.Combat;
using Nmf.Sim.Units;
using Side = Nmf.Sim.Units.Side;
using Nmf.Sim.Vision;

namespace Nmf.Game;

/// <summary>Draws soldiers as animated sprites plus selection, paths and the contacts the player knows about.</summary>
public partial class UnitView : Node2D
{
    private static readonly Color SelectedRing = new(1f, 0.9f, 0.35f, 0.95f);
    private static readonly Color BagColor = new(0.78f, 0.68f, 0.45f);
    private static readonly Color BagEdge = new(0.2f, 0.16f, 0.08f);
    private static readonly Color NoteColor = new(1f, 0.95f, 0.75f);
    private static readonly Color PathColor = new(1f, 0.9f, 0.35f, 0.75f);
    private static readonly Color SuspectedColor = new(1f, 0.62f, 0.15f, 0.9f);
    private static readonly Color GhostTint = new(1f, 0.55f, 0.5f, 0.4f);
    private static readonly Color PinnedColor = new(1f, 0.6f, 0.15f);
    private static readonly Color BrokenColor = new(1f, 0.25f, 0.2f);
    private static readonly Color ReloadColor = new(0.85f, 0.85f, 0.8f);
    private static readonly Color AimLine = new(1f, 0.3f, 0.25f, 0.6f);
    private const float MuzzleCm = 60f;
    private static readonly Color CraterColor = new(0.12f, 0.1f, 0.07f, 0.55f);
    private static readonly Color GrenadeColor = new(0.15f, 0.17f, 0.12f);
    private static readonly Color SquadRing = new(1f, 0.9f, 0.35f, 0.35f);
    private static readonly Color CapturedTint = new(0.6f, 0.6f, 0.6f);
    private static readonly Color OwnGlow = new(0.72f, 0.92f, 1f, 0.85f);
    private static readonly Color EnemyGlow = new(1f, 0.4f, 0.3f, 0.85f);
    private static readonly Color HoverEnemy = new(1f, 0.3f, 0.25f, 0.9f);
    private static readonly Color MoveMarkerColor = new(0.45f, 1f, 0.45f);
    private static readonly Color OwnMarker = new(0.2f, 0.45f, 0.95f);
    private static readonly Color SpoilColor = new(0.47f, 0.38f, 0.25f, 0.95f);
    private static readonly Color SpoilEdge = new(0.33f, 0.26f, 0.16f, 0.9f);
    private static readonly Color PitColor = new(0.14f, 0.11f, 0.08f);
    private static readonly Color PitShadow = new(0.05f, 0.04f, 0.03f);
    private static readonly Color EnemyMarker = new(0.85f, 0.15f, 0.12f);
    private static readonly Color FallenMarker = new(0.22f, 0.2f, 0.18f);
    private static readonly Vector2[] GlowOffsets =
        [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(0.7f, 0.7f), new(-0.7f, 0.7f), new(0.7f, -0.7f), new(-0.7f, -0.7f)];

    // Soldiers are drawn larger than true scale (as in JA2 / Close Combat) so they read against the terrain.
    private const float SpriteScale = 1.5f;
    /// <summary>Screen pixels of the notes on what a man found: readable at any zoom.</summary>
    private const int NoteFontPx = 20;

    /// <summary>Normal or clear outlines (the O key); kept over a restart of the mission.</summary>
    public static OutlineStrength OutlineChoice { get; set; } = OutlineStrength.Normal;

    public GameSession Session { get; set; } = null!;
    public ArtLibrary Art { get; set; } = null!;
    public UnitAnimator Animator { get; set; } = null!;
    public bool RevealAll { get; set; }
    public Rect2? DragRect { get; set; }
    public CombatEffects Effects { get; set; } = null!;

    /// <summary>Heard sounds, drawn when <see cref="SoundMarksOn"/> (playing without sound, spec 2026-10-10-settings-hints-design).</summary>
    public SoundMarks SoundMarks { get; } = new();

    public static bool SoundMarksOn { get; set; }
    public Nmf.Sim.Core.Vec2 HoverCm { get; set; }
    /// <summary>The click reach at this zoom, so the hover ring marks the man a click would pick.</summary>
    public int PickRadiusCm { get; set; } = GameSession.ClickRadiusCm;
    /// <summary>The zone of the next objective, outlined on the ground (above fog and canopies).</summary>
    public Nmf.Sim.World.MapZone? GuideZone { get; set; }
    public string GuideLabel { get; set; } = "";
    public float GuideAlpha { get; set; } = 1;
    /// <summary>False while the pointer is off the battlefield (outside the window, over the HUD or a paper, dragging).</summary>
    public bool HoverActive { get; set; } = true;
    public float Zoom { get; set; } = 1f;
    /// <summary>The preview's handle under the mouse.</summary>
    public PlanHandle? PlanHot { get; set; }
    /// <summary>A preview handle being dragged (or a new route point when the handle is null), and where to.</summary>
    public (PlanHandle? Handle, Nmf.Sim.Core.Vec2 At)? PlanDrag { get; set; }

    /// <summary>Below this zoom events are shown as signals (spec 2026-09-26-maps-design §4).</summary>
    public static float SignalZoom => 0.4f / TouchScale.WorldFactor;
    private const float SignalRadiusPx = 14f;

    /// <summary>Only units the player may see are animated, so a last-known ghost keeps the facing it was last seen with.</summary>
    public void Animate()
    {
        foreach (var unit in Session.Sim.Units)
            if (Session.IsShownToPlayer(unit, RevealAll))
                Animator.Update(unit, Session.InterpolatedPositionCm(unit), Session.Clock.Paused);
    }

    public override void _Draw()
    {
        _overlay?.QueueRedraw();
        var font = ThemeDB.FallbackFont;
        var sheet = Art.SoldierSheet;
        // From far off the men are drawn larger than the ground they stand on: on a phone they must still be seen among the trees.
        float grown = Mathf.Clamp(0.62f / Mathf.Max(Zoom, 0.05f), 1f, 1.8f);
        float cell = sheet.CellSize * Coords.PixelsPerCell / sheet.PixelsPerMetre * SpriteScale * grown;

        // Foxholes: a dark pit in a ring of thrown-up earth, under everything else.
        foreach (var hole in Session.Sim.Map.Features.Points)
        {
            if (hole.Type != "foxhole")
                continue;
            var at = Coords.ToPixels(hole.Position);
            float r = Coords.PixelsPerCell;
            DrawSetTransform(at, 0, new Vector2(1f, 0.8f));
            DrawCircle(Vector2.Zero, r * 1.25f, SpoilColor);
            DrawArc(Vector2.Zero, r * 1.25f, 0, Mathf.Tau, 24, SpoilEdge, 2f);
            DrawCircle(new Vector2(0, 1), r * 0.62f, PitColor);
            DrawArc(new Vector2(0, 1), r * 0.62f, Mathf.Pi * 1.05f, Mathf.Pi * 1.95f, 12, PitShadow, 3f);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        foreach (var crater in Effects.Craters)
        {
            DrawSetTransform(Coords.ToPixels(crater), 0.3f, new Vector2(1f, 0.7f));
            DrawCircle(Vector2.Zero, 22f, CraterColor);
            DrawCircle(new Vector2(4, 3), 11f, CraterColor);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        DrawWires();
        DrawTracks();
        foreach (var prop in RevealAll ? Session.Mission?.Props ?? [] : Session.ShownProps())
            if (prop.Kind == "plane_wreck")
                DrawPlaneWreck(Coords.ToPixels(prop.At), Mathf.DegToRad(prop.HeadingDeg));
            else if (Art.HasProp(prop.Kind))
                DrawProp(prop);
        foreach (var cache in Session.ShownCaches())
            DrawBag(Coords.ToPixels(cache.At) + new Vector2(0, -1.3f * Coords.PixelsPerCell));

        foreach (var contact in Session.Knowledge.Contacts)
        {
            var at = Coords.ToPixels(contact.Position);
            if (contact.Level == ContactLevel.Suspected)
            {
                float r = 5f * Coords.PixelsPerCell;
                for (int i = 0; i < 16; i += 2)
                    DrawArc(at, r, i * Mathf.Tau / 16, (i + 1) * Mathf.Tau / 16, 6, SuspectedColor, 2f);
                DrawString(font, at + new Vector2(-9, 12), "?", HorizontalAlignment.Left, -1, 34, SuspectedColor);
            }
            else if (contact.Level == ContactLevel.LastKnown)
            {
                // Drawn from the player's memory only: the enemy side and the facing when last seen.
                var enemySide = Session.PlayerSide == Side.Blue ? Side.Red : Side.Blue;
                var frame = sheet.FrameRect("idle", Animator.DirectionOf(contact.Target, Facing.South), 0);
                DrawTextureRectRegion(Art.Soldiers(enemySide), new Rect2(at - new Vector2(cell, cell) / 2, cell, cell),
                    new Rect2(frame.X, frame.Y, frame.Size, frame.Size), GhostTint);
                DrawString(font, at + new Vector2(10, -12), "?", HorizontalAlignment.Left, -1, 24, GhostTint with { A = 0.9f });
            }
        }

        var visible = Session.Sim.Units
            .Where(u => Session.IsShownToPlayer(u, RevealAll))
            .Select(u => (Unit: u, Pos: Coords.ToPixels(Session.InterpolatedPositionCm(u).X, Session.InterpolatedPositionCm(u).Y)))
            .OrderBy(p => p.Unit.IsAlive ? 1 : 0) // corpses under the living
            .ThenBy(p => p.Pos.Y)
            .ToList();

        // The ahkio under a man pulling the wounded through the snow.
        if (Session.Sim.Winter is not null)
            foreach (var (unit, pos) in visible)
                if (unit.Carrying is not null && unit.HasAhkio)
                {
                    var sled = new Rect2(pos + new Vector2(-cell * 0.22f, cell * 0.02f), new Vector2(cell * 0.44f, cell * 0.5f));
                    DrawRect(sled, SledColor);
                    DrawRect(sled, SledEdge, false, 2f);
                }

        foreach (var (unit, pos) in visible)
        {
            if (!unit.IsAlive)
            {
                float blood = Art.Blood.GetHeight() * 1.2f;
                DrawTextureRectRegion(Art.Blood, new Rect2(pos - new Vector2(blood, blood) / 2 + new Vector2(0, 6), blood, blood),
                    new Rect2(unit.Id.Value % 2 * Art.Blood.GetHeight(), 0, Art.Blood.GetHeight(), Art.Blood.GetHeight()), new Color(1, 1, 1, 0.85f));
                continue;
            }
            bool prone = unit.Stance == Stance.Prone;
            var shadowSize = new Vector2(prone ? 74 : 62, prone ? 44 : 30) * grown;
            DrawTextureRect(Art.Shadow, new Rect2(pos - shadowSize / 2 + new Vector2(prone ? 5 : 15, prone ? 7 : 8) * grown, shadowSize), false, new Color(1, 1, 1, 0.85f));
            if (unit.Side == Session.PlayerSide && Session.IsSquadCommanded && !unit.IsOutOfAction)
            {
                Ring(pos, (prone ? 44 : 25) * grown, SquadRing, 2f * grown);
            }
            if (unit.Side == Session.PlayerSide && Session.Selection.Contains(unit.Id))
            {
                Ring(pos, (prone ? 44 : 25) * grown, SelectedRing, 3.2f * grown);
                var from = pos;
                for (int i = unit.PathIndex; i < unit.Path.Count; i++)
                {
                    var to = Coords.ToPixels(unit.Path[i]);
                    DrawDashedLine(from, to, PathColor, 2f, 8f);
                    from = to;
                }
            }
        }

        foreach (var (unit, pos) in visible)
        {
            var anim = Animator.Current(unit, sheet);
            var frame = sheet.FrameRect(anim.Animation, anim.Direction, anim.Frame);
            var src = new Rect2(frame.X, frame.Y, frame.Size, frame.Size);
            // Upright he stands with his feet just below the middle of his cell on the ground; lying, he is in the middle.
            bool lying = anim.Animation is "prone" or "crawl" or "dead";
            var dest = new Rect2(pos - new Vector2(cell, cell) / 2 - new Vector2(0, lying ? 0 : cell * 0.13f), cell, cell);
            if (unit.IsAlive && !unit.IsCaptured)
            {
                // A thin team-coloured glow keeps soldiers readable on any ground and at any zoom; the clear outlines
                // (O) widen it, make it opaque, rim it in black and ring the ground under the man.
                var look = UnitOutlines.Of(OutlineChoice);
                float width = Mathf.Clamp(0.9f / Zoom, 0.9f, 3f) * look.WidthScale;
                var glow = (unit.Side == Session.PlayerSide ? OwnGlow : EnemyGlow) with { A = look.Alpha };
                if (look.GroundRing)
                {
                    DrawSetTransform(pos, 0, new Vector2(1f, 0.62f));
                    DrawArc(Vector2.Zero, cell * 0.3f, 0, Mathf.Tau, 32, new Color(0, 0, 0, 0.7f), 3f * width, true);
                    DrawArc(Vector2.Zero, cell * 0.3f, 0, Mathf.Tau, 32, glow, 1.6f * width, true);
                    DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                }
                if (look.DarkRim)
                    foreach (var offset in GlowOffsets)
                        DrawTextureRectRegion(Art.Silhouettes(unit.Side), new Rect2(dest.Position + offset * (width + Mathf.Clamp(1.5f / Zoom, 1f, 4f)), dest.Size), src, new Color(0, 0, 0, 0.85f));
                foreach (var offset in GlowOffsets)
                    DrawTextureRectRegion(Art.Silhouettes(unit.Side), new Rect2(dest.Position + offset * width, dest.Size), src, glow);
            }
            DrawTextureRectRegion(Art.Soldiers(unit.Side), dest, src, unit.IsCaptured ? CapturedTint : null);
        }

        var commanded = Session.CommandedIds;
        foreach (var (unit, pos) in visible)
        {
            if (unit.Side != Session.PlayerSide || unit.IsOutOfAction)
                continue;
            if (commanded.Contains(unit.Id) && unit.Target is { } targetId && Session.Sim.FindUnit(targetId) is { } target
                && Session.IsShownToPlayer(target, RevealAll))
            {
                var (tx, ty) = Session.InterpolatedPositionCm(target);
                DrawDashedLine(pos, Coords.ToPixels(tx, ty), AimLine, 1.5f, 6f);
            }
            else if (commanded.Contains(unit.Id) && unit.AreaTarget is { } area)
            {
                // Area fire: a longer-dashed line to the place and a small cross on it.
                var at = Coords.ToPixels(area);
                DrawDashedLine(pos, at, AimLine, 1.5f, 14f);
                DrawLine(at - new Vector2(6, 6), at + new Vector2(6, 6), AimLine, 2f);
                DrawLine(at - new Vector2(6, -6), at + new Vector2(6, -6), AimLine, 2f);
            }
            var (icon, colour) = unit.MoraleState switch
            {
                MoraleState.Broken => ("!!", BrokenColor),
                MoraleState.Pinned => ("!", PinnedColor),
                _ => unit.Action == CombatAction.Reloading ? ("R", ReloadColor) : ("", ReloadColor),
            };
            if (icon.Length > 0)
            {
                var at = pos + new Vector2(-6, -cell * 0.56f);
                DrawString(font, at + new Vector2(1, 1), icon, HorizontalAlignment.Left, -1, 22, Colors.Black);
                DrawString(font, at, icon, HorizontalAlignment.Left, -1, 22, colour);
            }
        }

        foreach (var (unit, pos) in visible)
        {
            if (unit.Action == CombatAction.Melee)
                Icon(font, pos + new Vector2(-10, -cell * 0.6f), "⚔", new Color(1f, 0.85f, 0.5f));
            else if (unit.IsCaptured)
                Icon(font, pos + new Vector2(-6, -cell * 0.56f), "⚑", Colors.White);
            else if (Session.AlertMark(unit, RevealAll) is { } awake)
                Icon(font, pos + new Vector2(-5, -cell * 0.62f), awake, awake == "?" ? WaryColor : AlertedColor); // how awake a seen enemy looks
            var mark = BodyMarks.Of(unit, Session.PlayerSide);
            if (mark == BodyMark.Searched)
                DrawSearched(pos + new Vector2(cell * 0.28f, cell * 0.1f));
            else if (mark == BodyMark.Unsearched && !unit.Looted)
                DrawBag(pos + new Vector2(cell * 0.28f, cell * 0.1f));
        }


        foreach (var grenade in Session.Sim.Grenades)
        {
            var landingCell = grenade.Landing.ToCell();
            bool landingSeen = Session.Sim.Map.InBounds(landingCell)
                               && Session.Fog.IsVisible(grenade.Landing);
            bool throwerSeen = Session.Sim.FindUnit(grenade.Thrower) is { } thrower && Session.IsShownToPlayer(thrower, RevealAll);
            if (!landingSeen && !throwerSeen)
                continue;
            long now = Session.Sim.Tick;
            float t = Mathf.Clamp((now - grenade.ThrowTick) / (float)(grenade.LandTick - grenade.ThrowTick), 0f, 1f);
            if (!throwerSeen && t < 0.7f)
                continue; // from a thrower out of sight only the end of its flight shows, not where it came from
            var from = Coords.ToPixels(grenade.From);
            var to = Coords.ToPixels(grenade.Landing);
            var at = from.Lerp(to, t) + new Vector2(0, -Mathf.Sin(t * Mathf.Pi) * 40f); // lobbed arc
            bool landed = t >= 1f;
            if (landed && (now / 4) % 2 == 0)
                DrawCircle(at, 7f, new Color(1f, 0.3f, 0.2f, 0.45f)); // blinking: live grenade on the ground
            if (grenade.Def.Id == "m32")
                DrawLine(at, at + new Vector2(6, -6), new Color(0.45f, 0.32f, 0.2f), 2.5f); // stick grenade handle
            DrawCircle(at, 3.5f, GrenadeColor);
        }

        if (HoverActive && Session.CommandedIds.Count > 0 && Session.EnemyAt(HoverCm, PickRadiusCm) is { } hovered)
        {
            var (hx, hy) = Session.InterpolatedPositionCm(hovered);
            var at = Coords.ToPixels(hx, hy);
            DrawSetTransform(at, 0, new Vector2(1f, 0.62f));
            DrawArc(Vector2.Zero, 30, 0, Mathf.Tau, 32, HoverEnemy, 3f / Mathf.Max(Zoom, 0.5f));
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        foreach (var effect in Effects.Active)
        {
            float fade = 1f - (float)effect.Progress;
            var from = Coords.ToPixels(effect.From);
            var to = Coords.ToPixels(effect.To);
            var dir = (to - from).Normalized();
            var muzzle = from + dir * MuzzleCm * Coords.PixelsPerCm;
            switch (effect.Kind)
            {
                case EffectKind.Tracer:
                {
                    // The bullet's streak runs along the line, a faint trail behind it.
                    float head = Mathf.Min(1f, (float)effect.Progress * 1.6f + 0.25f), tail = Mathf.Max(0f, head - 0.35f);
                    DrawLine(muzzle, to, new Color(1f, 0.92f, 0.6f, 0.4f * fade), 1.4f);
                    DrawLine(muzzle.Lerp(to, tail), muzzle.Lerp(to, head), new Color(1f, 0.95f, 0.7f, 0.5f + 0.5f * fade), 2.6f);
                    break;
                }
                case EffectKind.MuzzleFlash:
                {
                    if (dir == Vector2.Zero)
                        break; // point-blank: no way for the flame to go
                    var side = dir.Orthogonal();
                    Glow(muzzle, 60f, new Color(1f, 0.8f, 0.4f, 0.45f * fade));
                    // Drawn round its own origin: so far out on the map a shape this small loses the precision to be filled.
                    DrawSetTransform(muzzle, 0, Vector2.One);
                    DrawColoredPolygon([-side * 3f, dir * 5f - side * 5.5f, dir * (12f + 12f * fade), dir * 5f + side * 5.5f, side * 3f], new Color(1f, 0.75f, 0.3f, 0.9f));
                    DrawColoredPolygon([-side * 2f, dir * (7f + 7f * fade), side * 2f], new Color(1f, 0.98f, 0.85f));
                    DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                    break;
                }
                case EffectKind.Impact:
                {
                    // Clods and chips knocked up where the bullet struck.
                    float q = (float)effect.Progress;
                    for (int i = 0; i < 5; i++)
                    {
                        float angle = Scatter(effect.To, i) * Mathf.Tau, far = (5f + 11f * Scatter(effect.To, i + 20)) * q;
                        DrawCircle(to + new Vector2(Mathf.Cos(angle) * far, Mathf.Sin(angle) * far * 0.7f - 14f * q * (1f - q)), 1.7f, ClodColour with { A = fade });
                    }
                    break;
                }
                case EffectKind.Explosion:
                {
                    float p = (float)effect.Progress;
                    float flash = Mathf.Max(0f, 1f - p * 3.5f);
                    Glow(to, 260f, new Color(1f, 0.72f, 0.38f, 0.6f * flash));
                    // The fireball: a ragged burst, white at the heart.
                    DrawSetTransform(to, 0, Vector2.One);
                    DrawColoredPolygon(Burst(effect.To, 24f + 38f * Mathf.Sqrt(p)), new Color(1f, 0.55f, 0.18f, 0.85f * Mathf.Max(0f, 1f - p * 2.2f)));
                    DrawColoredPolygon(Burst(effect.To, 14f + 20f * Mathf.Sqrt(p)), new Color(1f, 0.95f, 0.75f, flash));
                    DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                    DrawArc(to, 24f + 95f * p, 0, Mathf.Tau, 40, new Color(0.9f, 0.88f, 0.8f, 0.28f * fade * fade), 3f);
                    // Earth thrown up and falling back.
                    for (int i = 0; i < 22; i++)
                    {
                        float angle = Scatter(effect.To, i) * Mathf.Tau, reach = 35f + 85f * Scatter(effect.To, i + 40);
                        var at = to + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.75f) * reach * Mathf.Sqrt(p) - new Vector2(0, 70f * p * (1f - p));
                        DrawCircle(at, 1.6f + 2.2f * Scatter(effect.To, i + 80), ClodColour with { A = Mathf.Min(1f, fade * 2f) });
                    }
                    break;
                }
                case EffectKind.Flare:
                {
                    // High over the place, sinking as it burns: a white star in a wide pale glow.
                    float sink = (float)effect.Progress;
                    var star = to - new Vector2(0, 90f * (1f - sink));
                    DrawCircle(star, 140f, new Color(1f, 1f, 0.85f, 0.10f * fade));
                    DrawCircle(star, 60f, new Color(1f, 1f, 0.9f, 0.18f * fade));
                    DrawCircle(star, 7f, new Color(1f, 1f, 0.95f, fade));
                    break;
                }
                case EffectKind.MoveMarker:
                    DrawSetTransform(to, 0, new Vector2(1f, 0.62f));
                    DrawArc(Vector2.Zero, 12f + 22f * fade, 0, Mathf.Tau, 28, MoveMarkerColor with { A = fade }, 2.5f);
                    DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                    break;
                case EffectKind.FireMarker:
                    float r = 14f + 10f * fade;
                    var red = HoverEnemy with { A = fade };
                    DrawArc(to, r, 0, Mathf.Tau, 28, red, 2.5f);
                    DrawLine(to - new Vector2(r + 6, 0), to - new Vector2(r - 6, 0), red, 2.5f);
                    DrawLine(to + new Vector2(r - 6, 0), to + new Vector2(r + 6, 0), red, 2.5f);
                    DrawLine(to - new Vector2(0, r + 6), to - new Vector2(0, r - 6), red, 2.5f);
                    DrawLine(to + new Vector2(0, r - 6), to + new Vector2(0, r + 6), red, 2.5f);
                    break;
            }
        }

        if (DragRect is { } rect)
        {
            DrawRect(rect, SelectedRing with { A = 0.12f }, true);
            DrawRect(rect, SelectedRing, false, 1.5f);
        }
    }

    /// <summary>
    /// A fallen man seen from far: a dark cross on a pale ground, a hint of his side's colour at its heart. One our men
    /// have searched is faded, with a tick beside it: no need to go back.
    /// </summary>
    internal static void FallenCross(CanvasItem c, Vector2 at, float r, Color side, bool searched = false)
    {
        float w = r * 0.45f;
        float a = searched ? 0.45f : 1f;
        c.DrawCircle(at, r * 1.25f, new Color(0.9f, 0.88f, 0.8f, 0.8f * a));
        c.DrawLine(at - new Vector2(r, r), at + new Vector2(r, r), FallenMarker with { A = a }, w);
        c.DrawLine(at + new Vector2(-r, r), at + new Vector2(r, -r), FallenMarker with { A = a }, w);
        c.DrawCircle(at, w * 0.6f, side with { A = a });
        if (searched)
            Tick(c, at + new Vector2(r * 1.5f, -r * 0.9f), r * 0.9f, w * 0.8f);
    }

    /// <summary>A thing the mission has set there, on its shade; a fire flickers.</summary>
    private void DrawProp(Nmf.Sim.Mission.PropSpec prop)
    {
        var at = Coords.ToPixels(prop.At);
        var (strip, part, world) = Art.Prop(prop.Kind, prop.HeadingDeg, Session.Sim.Winter is not null);
        bool flat = prop.Kind is "wire" or "fence" or "campfire" or "crater";
        if (!flat)
            DrawTextureRect(Art.Shadow, new Rect2(at - new Vector2(world, world) * 0.5f + new Vector2(0.09f, 0.1f) * world, new Vector2(world, world)), false, new Color(1, 1, 1, 0.9f));
        if (prop.Kind == "campfire")
        {
            float flicker = 0.75f + 0.25f * Mathf.Sin(Time.GetTicksMsec() * 0.011f + at.X) * Mathf.Sin(Time.GetTicksMsec() * 0.0047f);
            for (int i = 5; i >= 1; i--)
                DrawCircle(at, i * 0.55f * Coords.PixelsPerCell, new Color(1f, 0.55f, 0.18f, 0.075f * flicker));
        }
        DrawTextureRectRegion(strip, new Rect2(at - new Vector2(world, world) / 2, world, world), part);
    }

    private void Ring(Vector2 at, float radius, Color colour, float width)
    {
        DrawSetTransform(at, 0, new Vector2(1f, 0.62f));
        DrawArc(Vector2.Zero, radius, 0, Mathf.Tau, 40, new Color(0, 0, 0, 0.45f * colour.A), width * 2f, antialiased: true);
        DrawArc(Vector2.Zero, radius, 0, Mathf.Tau, 40, colour, width, antialiased: true);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private static readonly Color ClodColour = new(0.2f, 0.15f, 0.1f);

    /// <summary>A number 0..1 of its own for each piece thrown up at a place: the same from frame to frame.</summary>
    private static float Scatter(Nmf.Sim.Core.Vec2 at, int piece)
    {
        uint h = (uint)(at.X * 73856093) ^ (uint)(at.Y * 19349663) ^ (uint)(piece * 83492791);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xffff) / 65535f;
    }

    private void Glow(Vector2 at, float radius, Color colour) =>
        DrawTextureRect(SmokeView.Soft, new Rect2(at - new Vector2(radius, radius), new Vector2(2 * radius, 2 * radius)), false, colour);

    private static Vector2[] Burst(Nmf.Sim.Core.Vec2 seed, float radius)
    {
        var points = new Vector2[18];
        for (int i = 0; i < points.Length; i++)
            points[i] = Vector2.FromAngle(i * Mathf.Tau / points.Length) * radius * (i % 2 == 0 ? 0.8f + 0.35f * Scatter(seed, i + 120) : 0.55f + 0.2f * Scatter(seed, i + 120));
        return points;
    }

    private static readonly Color TickColor = new(0.35f, 0.85f, 0.4f);

    /// <summary>A tick mark: done.</summary>
    internal static void Tick(CanvasItem c, Vector2 at, float size, float width)
    {
        var a = at + new Vector2(-size * 0.6f, 0);
        var b = at + new Vector2(-size * 0.15f, size * 0.5f);
        var d = at + new Vector2(size * 0.7f, -size * 0.6f);
        c.DrawPolyline([a, b, d], Colors.Black with { A = 0.7f }, width * 1.8f);
        c.DrawPolyline([a, b, d], TickColor, width);
    }

    /// <summary>
    /// Tracks in the snow the player may see (spec 2026-10-10-winter-design §3): each trail drawn as a ski track, two
    /// grooves side by side along the way the man went.
    /// </summary>
    private void DrawTracks()
    {
        if (Session.Sim.Tracks.Count == 0)
            return;
        // Only the part of the map on the screen.
        var view = GetCanvasTransform().AffineInverse() * GetViewportRect();
        var lo = new Nmf.Sim.Core.CellCoord((int)(view.Position.X / Coords.PixelsPerCell) - 2, (int)(view.Position.Y / Coords.PixelsPerCell) - 2);
        var hi = new Nmf.Sim.Core.CellCoord((int)(view.End.X / Coords.PixelsPerCell) + 2, (int)(view.End.Y / Coords.PixelsPerCell) + 2);
        // A ski track's two grooves, as wide on the screen at any zoom.
        float width = 2.2f / Mathf.Max(Zoom, 0.3f), apart = Mathf.Max(Coords.PixelsPerCell * 0.12f, width * 1.6f);
        foreach (var (from, to, _) in TrackMarks.Segments(Session, lo, hi))
        {
            var a = Coords.ToPixels(from);
            var b = Coords.ToPixels(to);
            var side = (b - a).Normalized().Orthogonal() * apart;
            DrawLine(a + side, b + side, TrackColor, width);
            DrawLine(a - side, b - side, TrackColor, width);
        }
    }

    private static readonly Color PlaneBody = new(0.36f, 0.4f, 0.27f), PlaneCamo = new(0.16f, 0.19f, 0.13f), PlaneDark = new(0.12f, 0.12f, 0.11f);
    private static readonly Color PlaneLine = new(0.1f, 0.11f, 0.08f, 0.55f), PlaneGlass = new(0.58f, 0.7f, 0.78f), PlaneMetal = new(0.42f, 0.42f, 0.4f);
    private static readonly Color PlaneBand = new(0.95f, 0.78f, 0.15f), Furrow = new(0.5f, 0.52f, 0.58f, 0.5f), PlaneSnow = new(0.97f, 0.98f, 1f, 0.42f);

    // The plane seen from above in metres, nose up (-y), the right wing to +x: a single-engined monoplane, 9.6 m long,
    // 11.4 m across the wings.
    private static readonly Vector2[] Fuselage = Mirror(
        (0.5f, -4.75f), (0.62f, -4.3f), (0.64f, -2.6f), (0.58f, -1.0f), (0.46f, 1.0f), (0.32f, 3.0f), (0.2f, 4.4f), (0.12f, 5.0f));
    private static readonly Vector2[] LeftWing =
        [new(-0.55f, -2.25f), new(-4.6f, -1.95f), new(-5.4f, -1.75f), new(-5.72f, -1.35f), new(-5.6f, -0.95f), new(-4.9f, -0.75f), new(-0.55f, -0.15f)];
    /// <summary>The right wing, broken off ragged a third of the way out.</summary>
    private static readonly Vector2[] RightWingStub =
        [new(0.55f, -2.25f), new(2.35f, -2.1f), new(2.05f, -1.8f), new(2.55f, -1.45f), new(2.15f, -1.05f), new(2.4f, -0.7f), new(2.0f, -0.42f), new(0.55f, -0.15f)];
    /// <summary>The rest of the right wing, its broken root at x = 0.</summary>
    private static readonly Vector2[] WingPiece =
        [new(0.1f, -0.85f), new(2.3f, -0.6f), new(3.1f, -0.42f), new(3.4f, -0.05f), new(3.25f, 0.35f), new(2.6f, 0.5f), new(0.25f, 0.85f), new(-0.15f, 0.45f), new(0.25f, 0.1f), new(-0.1f, -0.3f)];
    private static readonly Vector2[] Tailplane = Mirror((0.18f, 3.85f), (1.75f, 4.0f), (2.05f, 4.3f), (1.95f, 4.7f), (1.4f, 4.85f), (0.15f, 4.8f));

    /// <summary>A shape symmetric about the fuselage: the right side's points nose to tail, then the left side's back.</summary>
    private static Vector2[] Mirror(params (float X, float Y)[] right) =>
        right.Select(p => new Vector2(p.X, p.Y)).Concat(right.Reverse().Select(p => new Vector2(-p.X, p.Y))).ToArray();

    /// <summary>The fuselage between two points along it, for the band round it.</summary>
    private static Vector2[] FuselageSlice(float from, float to)
    {
        float Half(float y)
        {
            var side = Fuselage.Take(Fuselage.Length / 2).ToArray();
            for (int i = 1; i < side.Length; i++)
                if (y <= side[i].Y)
                    return Mathf.Lerp(side[i - 1].X, side[i].X, (y - side[i - 1].Y) / (side[i].Y - side[i - 1].Y));
            return side[^1].X;
        }
        return [new(Half(from), from), new(Half(to), to), new(-Half(to), to), new(-Half(from), from)];
    }

    private static Vector2[] Scaled(Vector2[] shape, float m, Vector2 offset = default) => shape.Select(p => (p + offset) * m).ToArray();

    /// <summary>
    /// The plane where it came down (spec 2026-10-10-wreck-mission-design §1): a furrow ploughed through the snow behind it,
    /// strewn with bits; a single-engined monoplane in Finnish green and black with the Eastern Front's yellow band, the
    /// propeller bent back, the right wing broken off and lying beside it, snow drifted on it. Nose toward the heading
    /// (degrees from north, clockwise).
    /// </summary>
    private void DrawPlaneWreck(Vector2 at, float heading)
    {
        float m = Coords.PixelsPerCell; // a metre
        var plane = new Transform2D(heading, at);
        DrawSetTransformMatrix(plane);

        // The furrow: 40 m back along the way it slid, narrowing, ploughed snow banked on its edges, bits torn off.
        DrawColoredPolygon(Scaled([new(-1.9f, 3f), new(1.9f, 3f), new(1.3f, 43f), new(-1.3f, 43f)], m), Furrow);
        var bank = new Color(0.97f, 0.98f, 1f, 0.85f);
        DrawPolyline(Scaled([new(-2.2f, 3f), new(-1.9f, 15f), new(-1.8f, 28f), new(-1.5f, 43f)], m), bank, 0.45f * m);
        DrawPolyline(Scaled([new(2.2f, 3f), new(2.0f, 14f), new(1.8f, 29f), new(1.5f, 43f)], m), bank, 0.45f * m);
        foreach (var (x, y, w, h) in new[] { (0.6f, 9f, 0.5f, 0.25f), (-0.8f, 16f, 0.3f, 0.3f), (0.2f, 22f, 0.7f, 0.2f), (-0.4f, 31f, 0.35f, 0.25f), (0.9f, 36f, 0.25f, 0.2f) })
            DrawRect(new Rect2(x * m, y * m, w * m, h * m), PlaneDark);

        // Its shadow on the snow.
        var shadow = new Color(0.05f, 0.07f, 0.12f, 0.28f);
        var cast = new Vector2(0.45f, 0.55f);
        foreach (var shape in new[] { Fuselage, LeftWing, RightWingStub, Tailplane })
            DrawColoredPolygon(Scaled(shape, m, cast), shadow);

        // Wings and tailplane under the fuselage: green with black splinter patches, panel lines, a dark leading edge.
        DrawColoredPolygon(Scaled(LeftWing, m), PlaneBody);
        DrawColoredPolygon(Scaled([new(-1.6f, -2.15f), new(-3.4f, -1.98f), new(-2.6f, -0.62f), new(-1.2f, -0.42f)], m), PlaneCamo);
        DrawColoredPolygon(Scaled([new(-4.3f, -1.9f), new(-5.3f, -1.72f), new(-5.1f, -0.85f), new(-4.0f, -0.95f)], m), PlaneCamo);
        DrawColoredPolygon(Scaled(RightWingStub, m), PlaneBody);
        DrawColoredPolygon(Scaled([new(0.9f, -2.2f), new(1.9f, -2.1f), new(1.6f, -0.7f), new(0.8f, -0.4f)], m), PlaneCamo);
        DrawPolyline(Scaled([new(-0.55f, -2.25f), new(-4.6f, -1.95f), new(-5.4f, -1.75f)], m), PlaneDark, 0.12f * m);
        DrawLine(new Vector2(-1.5f, -2.1f) * m, new Vector2(-1.1f, -0.3f) * m, PlaneLine, 0.05f * m);
        DrawLine(new Vector2(-3.4f, -1.98f) * m, new Vector2(-3.2f, -0.55f) * m, PlaneLine, 0.05f * m);
        DrawLine(new Vector2(-4.9f, -0.78f) * m, new Vector2(-2.6f, -0.5f) * m, PlaneLine, 0.08f * m); // the aileron
        DrawColoredPolygon(Scaled(Tailplane, m), PlaneBody);
        DrawColoredPolygon(Scaled([new(0.4f, 3.9f), new(1.5f, 4.0f), new(1.3f, 4.8f), new(0.3f, 4.8f)], m), PlaneCamo);
        DrawLine(new Vector2(-1.9f, 4.55f) * m, new Vector2(1.9f, 4.55f) * m, PlaneLine, 0.06f * m); // the elevators' hinge

        // The fuselage: green, a black patch, the yellow band behind the cockpit, panel lines.
        DrawColoredPolygon(Scaled(Fuselage, m), PlaneBody);
        DrawColoredPolygon(Scaled([new(0.5f, 0.2f), new(0.36f, 2.2f), new(-0.2f, 2.0f), new(-0.3f, 0.6f)], m), PlaneCamo);
        DrawColoredPolygon(Scaled([new(-0.55f, -3.8f), new(0.1f, -3.3f), new(-0.2f, -2.5f), new(-0.62f, -2.6f)], m), PlaneCamo);
        DrawColoredPolygon(Scaled(FuselageSlice(2.5f, 3.1f), m), PlaneBand);
        DrawLine(new Vector2(0, -2.4f) * m, new Vector2(0, 4.9f) * m, PlaneLine, 0.04f * m);
        foreach (float y in new[] { -3.0f, 0.4f, 1.8f })
        {
            var slice = FuselageSlice(y, y + 0.01f);
            DrawLine(slice[0] * m, slice[3] * m, PlaneLine, 0.05f * m);
        }
        // The fin seen from above, and the rudder.
        DrawRect(new Rect2(-0.09f * m, 3.5f * m, 0.18f * m, 1.6f * m), PlaneDark);
        // The canopy: glass in its frame.
        DrawSetTransformMatrix(plane * new Transform2D(0, new Vector2(0, -1.55f) * m).ScaledLocal(new Vector2(0.36f, 1f)));
        DrawCircle(Vector2.Zero, 1.0f * m, PlaneDark);
        DrawCircle(Vector2.Zero, 0.86f * m, PlaneGlass);
        DrawSetTransformMatrix(plane);
        DrawLine(new Vector2(-0.3f, -1.95f) * m, new Vector2(0.3f, -1.95f) * m, PlaneDark, 0.06f * m);
        DrawLine(new Vector2(-0.3f, -1.2f) * m, new Vector2(0.3f, -1.2f) * m, PlaneDark, 0.06f * m);
        DrawLine(new Vector2(0.12f, -2.3f) * m, new Vector2(0.12f, -0.8f) * m, new Color(1, 1, 1, 0.5f), 0.06f * m); // the glint

        // The engine: the cowling ring with its exhausts, the spinner, the propeller's blades bent back by the ground.
        DrawCircle(new Vector2(0, -4.45f) * m, 0.66f * m, PlaneDark);
        DrawCircle(new Vector2(0, -4.45f) * m, 0.5f * m, PlaneMetal.Darkened(0.35f));
        foreach (float side in new[] { -1f, 1f })
            DrawRect(new Rect2((side * 0.66f - 0.08f) * m, -4.1f * m, 0.16f * m, 0.5f * m), PlaneDark);
        var hub = new Vector2(0, -5.0f) * m;
        DrawPolyline([hub, new Vector2(-0.9f, -5.2f) * m, new Vector2(-1.4f, -4.7f) * m], PlaneMetal, 0.2f * m);
        DrawPolyline([hub, new Vector2(0.95f, -5.25f) * m, new Vector2(1.55f, -4.95f) * m], PlaneMetal, 0.2f * m);
        DrawPolyline([hub, new Vector2(0.1f, -5.8f) * m, new Vector2(-0.3f, -6.2f) * m], PlaneMetal, 0.2f * m);
        DrawCircle(hub, 0.24f * m, PlaneBand); // a yellow spinner

        // The broken-off wing, lying askew beside the plane, the snow it threw up round it.
        var piece = plane * new Transform2D(Mathf.DegToRad(28f), new Vector2(4.6f, 1.4f) * m);
        DrawSetTransformMatrix(piece);
        DrawColoredPolygon(Scaled(WingPiece, m, cast), shadow);
        DrawColoredPolygon(Scaled(WingPiece, m), PlaneBody);
        DrawColoredPolygon(Scaled([new(1.2f, -0.72f), new(2.6f, -0.55f), new(2.3f, 0.45f), new(1.0f, 0.62f)], m), PlaneCamo);
        DrawLine(new Vector2(2.4f, -0.6f) * m, new Vector2(2.2f, 0.5f) * m, PlaneLine, 0.05f * m);
        DrawSetTransformMatrix(piece * new Transform2D(0, new Vector2(1.6f, 1.0f) * m).ScaledLocal(new Vector2(1.8f, 0.45f)));
        DrawCircle(Vector2.Zero, 0.6f * m, PlaneSnow);

        // Snow drifted on it since it came down: soft heaps on the wing root, the tail, the cowling.
        foreach (var (x, y, sx, sy, r) in new[] { (-2.2f, -1.2f, 2.2f, 0.7f, 0.55f), (-4.9f, -1.3f, 1.2f, 0.6f, 0.4f), (1.2f, -1.3f, 1.2f, 0.6f, 0.4f),
                     (-1.1f, 4.4f, 1.4f, 0.5f, 0.4f), (0.2f, 0.9f, 0.6f, 1.6f, 0.35f) })
        {
            // A heap is a few soft lumps, not one round blot.
            DrawSetTransformMatrix(plane * new Transform2D(0, new Vector2(x, y) * m).ScaledLocal(new Vector2(sx, sy)));
            DrawCircle(Vector2.Zero, r * m, PlaneSnow);
            DrawCircle(new Vector2(r * 0.55f, -r * 0.25f) * m, r * 0.7f * m, PlaneSnow);
            DrawCircle(new Vector2(-r * 0.5f, r * 0.2f) * m, r * 0.6f * m, PlaneSnow);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private static readonly Color TrackColor = new(0.24f, 0.31f, 0.46f, 0.42f);
    private static readonly Color SledColor = new(0.45f, 0.36f, 0.25f, 0.95f), SledEdge = new(0.2f, 0.15f, 0.1f, 1f);

    private static readonly Color WireColor = new(0.1f, 0.08f, 0.06f, 0.95f), WireUnder = new(0.95f, 0.92f, 0.8f, 0.45f);
    private static readonly Color WireCutColor = new(0.9f, 0.2f, 0.15f, 1f);
    private static readonly Color WaryColor = new(1f, 0.85f, 0.25f), AlertedColor = new(1f, 0.3f, 0.2f);

    /// <summary>
    /// The field telephones' wires (spec 2026-10-10-alertness-design §7): a thin dashed line from the phone to the rear,
    /// known from the briefing; the phone a small box, a cut a red cross.
    /// </summary>
    private void DrawWires()
    {
        foreach (var phone in Session.Sim.FieldPhones)
        {
            // The same width on the screen at any zoom, pale under dark so it reads on forest and field alike.
            float w = 2.5f / Mathf.Max(Zoom, 0.3f);
            for (int i = 1; i < phone.Line.Count; i++)
            {
                var a = Coords.ToPixels(phone.Line[i - 1]);
                var b = Coords.ToPixels(phone.Line[i]);
                DrawLine(a, b, WireUnder, w * 2f);
                DrawDashedLine(a, b, WireColor, w, 6f * w);
            }
            var at = Coords.ToPixels(phone.At);
            DrawRect(new Rect2(at - new Vector2(3, 2.5f) * w, new Vector2(6, 5) * w), WireUnder);
            DrawRect(new Rect2(at - new Vector2(2, 1.5f) * w, new Vector2(4, 3) * w), WireColor);
            if (phone.CutAt is { } cut)
            {
                var x = Coords.ToPixels(cut);
                DrawLine(x - new Vector2(3, 3) * w, x + new Vector2(3, 3) * w, WireCutColor, w * 1.4f);
                DrawLine(x - new Vector2(3, -3) * w, x + new Vector2(3, -3) * w, WireCutColor, w * 1.4f);
            }
        }
    }

    private void DrawSearched(Vector2 at) => Tick(this, at, Mathf.Clamp(10f / Zoom, 7f, 20f), Mathf.Clamp(3f / Zoom, 2.5f, 6f));

    /// <summary>
    /// Drawn above the tree canopies and the fog: our men's markers when zoomed far out, the last order's flash, event
    /// signals — things that must be seen even from far away.
    /// </summary>
    private void DrawOverlay(CanvasItem c)
    {
        var visible = Session.Sim.Units
            .Where(u => Session.IsShownToPlayer(u, RevealAll))
            .Select(u => (Unit: u, Pos: Coords.ToPixels(Session.InterpolatedPositionCm(u).X, Session.InterpolatedPositionCm(u).Y)))
            .ToList();
        // Zoomed far out the men are a few pixels: mark them at a fixed screen size — our own blue (the commanded ones
        // rimmed in yellow), seen enemies red, the fallen of either side a dark cross.
        if (Zoom < SignalZoom)
        {
            var commandedIds = Session.IsSquadCommanded ? null : Session.CommandedIds.ToHashSet();
            foreach (var (unit, pos) in visible)
            {
                if (unit.IsOutOfAction)
                    FallenCross(c, pos, 5f / Zoom, unit.Side == Session.PlayerSide ? OwnMarker : EnemyMarker,
                        BodyMarks.Of(unit, Session.PlayerSide) == BodyMark.Searched);
                else if (unit.Side != Session.PlayerSide)
                {
                    c.DrawCircle(pos, 7.5f / Zoom, Colors.White);
                    c.DrawCircle(pos, 5.5f / Zoom, EnemyMarker);
                }
            }
            foreach (var (unit, pos) in visible)
            {
                if (unit.Side != Session.PlayerSide || unit.IsOutOfAction)
                    continue;
                bool inCommand = commandedIds?.Contains(unit.Id) == true;
                c.DrawCircle(pos, 7.5f / Zoom, inCommand ? SelectedRing : Colors.White);
                c.DrawCircle(pos, 5.5f / Zoom, OwnMarker);
            }
        }

        // What a man found on a body, floating over him for a few seconds: the same size on the screen at any zoom, on
        // a dark plate, so it can always be read.
        var noteFont = ThemeDB.FallbackFont;
        foreach (var note in Effects.Notes)
        {
            if (Session.Sim.FindUnit(note.Unit) is not { } looter || !Session.IsShownToPlayer(looter, RevealAll))
                continue;
            var (lx, ly) = Session.InterpolatedPositionCm(looter);
            float px = 1f / Mathf.Max(Zoom, 0.05f);
            float rise = (float)(note.Age / note.Lifetime) * 16f;
            var size = noteFont.GetStringSize(note.Text, HorizontalAlignment.Left, -1, NoteFontPx);
            float above = Mathf.Max(28f, Coords.PixelsPerCell * SpriteScale * 0.5f * Zoom);
            var at = new Vector2(-size.X / 2, -above - rise);
            c.DrawSetTransform(Coords.ToPixels(lx, ly), 0, new Vector2(px, px));
            float ascent = noteFont.GetAscent(NoteFontPx);
            c.DrawRect(new Rect2(at + new Vector2(-6, -ascent - 3), new Vector2(size.X + 12, size.Y + 6)), new Color(0.05f, 0.05f, 0.04f, 0.72f));
            c.DrawString(noteFont, at, note.Text, HorizontalAlignment.Left, -1, NoteFontPx, NoteColor);
            c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        // The zone of the next objective, outlined so it is found again (the way home above all).
        if (GuideZone is { } zone && GuideAlpha > 0.01f)
        {
            float px = 1f / Mathf.Max(Zoom, 0.05f);
            var a = Coords.ToPixels(zone.Min);
            var b = Coords.ToPixels(zone.Max);
            var colour = zone.Name == "outpost" ? new Color(0.95f, 0.35f, 0.25f, 0.85f * GuideAlpha) : new Color(0.98f, 0.86f, 0.3f, 0.9f * GuideAlpha);
            foreach (var (p, q) in new[] { (a, new Vector2(b.X, a.Y)), (new Vector2(b.X, a.Y), b), (b, new Vector2(a.X, b.Y)), (new Vector2(a.X, b.Y), a) })
            {
                c.DrawDashedLine(p, q, new Color(0, 0, 0, 0.5f * GuideAlpha), 5f * px, 18f * px);
                c.DrawDashedLine(p, q, colour, 3f * px, 18f * px);
            }
            var font = ThemeDB.FallbackFont;
            c.DrawString(font, a + new Vector2(4, -8) * px, GuideLabel, HorizontalAlignment.Left, -1, (int)(22 * px), colour);
        }

        // Attacks under way, faded; the one being looked at before it starts, with its handles (spec 2026-10-10-plan-preview-design).
        foreach (var attack in Session.Sim.PlannedAttacks)
            if (!attack.Ended && attack.Side == Session.PlayerSide)
                PlanDrawing.Draw(c, Session, attack.Plan, Zoom, 0.35f);
        if (Session.Preview is { } preview)
        {
            if (preview.Plan is { } plan)
                PlanDrawing.Draw(c, Session, plan, Zoom, 1f, preview.Handles, PlanHot, PlanDrag);
            else
                PlanDrawing.DrawAssault(c, Session, preview.Men, preview.Target, Zoom);
        }

        // The mortar's target while a fire mission is on (spec 2026-10-10-mortar-design §4): a dashed ring.
        if (Session.Mortar is { Phase: not Nmf.Sim.Combat.MortarPhase.Idle } mortar)
        {
            float px = 1f / Mathf.Max(Zoom, 0.05f);
            var at = Coords.ToPixels(mortar.Target);
            var ring = new Color(1f, 0.55f, 0.2f, 0.9f);
            for (int i = 0; i < 16; i += 2)
                c.DrawArc(at, 30f * px + 20f, i * Mathf.Tau / 16, (i + 1) * Mathf.Tau / 16, 6, ring, 3f * px, true);
            c.DrawLine(at + new Vector2(-8, 0) * px, at + new Vector2(8, 0) * px, ring, 2f * px);
            c.DrawLine(at + new Vector2(0, -8) * px, at + new Vector2(0, 8) * px, ring, 2f * px);
        }

        // Queued orders: numbered marks joined from the men's middle, dim while the queue waits for the player.
        DrawQueues(c);

        // The last order: its men flash, with a line to where they were sent.
        foreach (var flash in Effects.OrderFlashes)
        {
            float p = (float)flash.Progress, fade = 1f - p;
            float px = 1f / Mathf.Max(Zoom, 0.05f);
            var colour = flash.Kind == OrderFlashKind.Fire ? HoverEnemy : SelectedRing;
            Vector2? target = flash.Target is { } t ? Coords.ToPixels(t) : null;
            foreach (var id in flash.Units)
            {
                if (Session.Sim.FindUnit(id) is not { } man)
                    continue;
                var (mx, my) = Session.InterpolatedPositionCm(man);
                var at = Coords.ToPixels(mx, my);
                float ring = (12f + 30f * p) * px;
                c.DrawCircle(at, ring, colour with { A = 0.18f * fade });
                c.DrawArc(at, ring, 0, Mathf.Tau, 32, new Color(0, 0, 0, 0.6f * fade), 7f * px, true);
                c.DrawArc(at, ring, 0, Mathf.Tau, 32, colour with { A = fade }, 4f * px, true);
                if (target is { } to)
                {
                    c.DrawDashedLine(at, to, new Color(0, 0, 0, 0.5f * fade), 5f * px, 12f * px);
                    c.DrawDashedLine(at, to, colour with { A = 0.95f * fade }, 3f * px, 12f * px);
                }
            }
            if (target is { } dest)
            {
                c.DrawArc(dest, (20f - 6f * p) * px, 0, Mathf.Tau, 32, new Color(0, 0, 0, 0.6f * fade), 7f * px, true);
                c.DrawArc(dest, (20f - 6f * p) * px, 0, Mathf.Tau, 32, colour with { A = fade }, 4f * px, true);
                c.DrawCircle(dest, 4f * px, colour with { A = fade });
                if (flash.Kind == OrderFlashKind.Fire)
                {
                    c.DrawLine(dest - new Vector2(22, 0) * px, dest + new Vector2(22, 0) * px, colour with { A = fade }, 2.5f * px);
                    c.DrawLine(dest - new Vector2(0, 22) * px, dest + new Vector2(0, 22) * px, colour with { A = fade }, 2.5f * px);
                }
            }
        }

        // Zoomed far out, shots and blasts are too small to see: show them as signals of a fixed screen size.
        if (Zoom < SignalZoom)
        {
            float r = SignalRadiusPx / Zoom, w = 2.5f / Zoom;
            foreach (var signal in Effects.Signals)
                SignalDrawing.Draw(c, signal, Coords.ToPixels(signal.At), r, w);
        }
        // Sounds as marks, at every zoom, a fixed size on screen.
        if (SoundMarksOn)
        {
            float r = SignalRadiusPx / Zoom, w = 2f / Zoom;
            foreach (var mark in SoundMarks.Marks)
                SoundMarkDrawing.Draw(c, mark, Coords.ToPixels(mark.At), r, w);
        }

    }

    private sealed partial class OverlayNode : Node2D
    {
        public System.Action<CanvasItem>? Paint { get; set; }

        public override void _Draw() => Paint?.Invoke(this);
    }

    private OverlayNode? _overlay;

    public override void _Ready()
    {
        _overlay = new OverlayNode { ZIndex = 20, Paint = DrawOverlay };
        AddChild(_overlay);
    }

    private static readonly Color QueueColour = new(0.95f, 0.9f, 0.55f);

    private void DrawQueues(CanvasItem c)
    {
        float px = 1f / Mathf.Max(Zoom, 0.05f);
        var font = ThemeDB.FallbackFont;
        foreach (var group in Session.Queue.Groups)
        {
            var men = group.Men.Select(Session.Sim.FindUnit).Where(u => u is { IsOutOfAction: false }).ToList();
            if (men.Count == 0)
                continue;
            var colour = QueueColour with { A = group.Paused ? 0.45f : 0.9f };
            var from = Coords.ToPixels(new Nmf.Sim.Core.Vec2((int)men.Average(u => u!.Position.X), (int)men.Average(u => u!.Position.Y)));
            for (int i = System.Math.Max(0, group.Current); i < group.Items.Count; i++)
            {
                var to = Coords.ToPixels(group.Items[i].Point);
                c.DrawDashedLine(from, to, colour, 2f * px, 10f * px, true);
                c.DrawCircle(to, 11f * px, new Color(0, 0, 0, colour.A * 0.6f));
                c.DrawArc(to, 11f * px, 0, Mathf.Tau, 24, colour, 2f * px, true);
                string number = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                c.DrawString(font, to + new Vector2(-5, 6) * px, number, HorizontalAlignment.Left, -1, (int)Mathf.Max(8, 16 * px), colour);
                from = to;
            }
        }
    }

    /// <summary>A small haversack by a body that has not been searched yet.</summary>
    private void DrawBag(Vector2 at)
    {
        var rect = new Rect2(at - new Vector2(7, 5), new Vector2(14, 11));
        DrawRect(rect.Grow(1.5f), BagEdge);
        DrawRect(rect, BagColor);
        DrawLine(at + new Vector2(-7, -1), at + new Vector2(7, -1), BagEdge, 1.5f);
        DrawArc(at + new Vector2(0, -5), 4, Mathf.Pi, Mathf.Tau, 8, BagEdge, 1.5f);
    }

    private void Icon(Font font, Vector2 at, string text, Color colour)
    {
        DrawString(font, at + new Vector2(1, 1), text, HorizontalAlignment.Left, -1, 22, Colors.Black);
        DrawString(font, at, text, HorizontalAlignment.Left, -1, 22, colour);
    }
}
