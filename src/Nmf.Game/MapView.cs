using System;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Mission;
using Nmf.Sim.Mission;
using Nmf.Sim.Vision;

namespace Nmf.Game;

/// <summary>
/// The whole area as a paper map with what the player knows marked on it (M). A click on one of our men selects him;
/// with men selected a click is their route (Shift: leg by leg, Alt: sneaking, double: running) and the map stays
/// open showing it; with nobody selected, or with the right button, a click looks at that spot.
/// </summary>
public partial class MapView : Control
{
    private static readonly Color Own = new(0.12f, 0.3f, 0.75f);
    private static readonly Color Enemy = new(0.75f, 0.12f, 0.1f);
    private static readonly Color Fallen = new(0.2f, 0.18f, 0.16f);
    private static readonly Color StartZone = new(0.1f, 0.42f, 0.15f);
    private static readonly Color EnemyZone = new(0.72f, 0.16f, 0.1f);
    private static readonly Color SearchZone = new(0.62f, 0.42f, 0.05f);
    private static readonly Color InkColor = new(0.15f, 0.11f, 0.07f);
    private static readonly Color ViewFrame = new(0.95f, 0.72f, 0.1f);

    private ImageTexture _paper = null!;

    public GameSession Session { get; set; } = null!;
    /// <summary>World pixels the camera shows now, for the frame on the map.</summary>
    public Func<Rect2> ViewRect { get; set; } = () => new Rect2();
    public Action<Vector2> LookAt { get; set; } = _ => { };
    /// <summary>Recent shots, blasts and casualties, shown on the map as they happen.</summary>
    public Func<System.Collections.Generic.IReadOnlyList<Nmf.Client.Effects.Signal>> Signals { get; set; } = () => [];

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        OffsetTop = TouchScale.On ? 0 : Hud.TopBarHeight; // with the mouse the top bar stays usable over the map
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        var image = PaperMap.Render(Session.PlayerMap, MapRegion.Whole(Session.Sim.Map), 1);
        var paper = Image.CreateFromData(image.Width, image.Height, false, Image.Format.Rgba8, image.Rgba);
        paper.GenerateMipmaps(); // drawn at about half size: mipmaps keep the fine patterns from shimmering
        _paper = ImageTexture.CreateFromImage(paper);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        if (TouchScale.On)
            BuildTouch();
    }

    private Label? _notes;
    private Button? _close;

    /// <summary>By touch (spec 2026-12-25-touch-ui-tips-design §4): the title and what a tap does beside the map, and a button to close it.</summary>
    private void BuildTouch()
    {
        bool fi = Session.Language == "fi";
        string title = Session.Mission?.Title.In(Session.Language) ?? "";
        _notes = new Label
        {
            Text = title + (fi ? "\n\nNapauta kohtaa, niin näet sen.\n\nNapauta miestä, niin valitset hänen ryhmänsä."
                : "\n\nTap a place to look at it.\n\nTap a man to select his squad."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_notes);
        _close = Ui.TouchButton(fi ? "Sulje" : "Close", () => Visible = false);
        Ui.Highlight(_close);
        AddChild(_close);
    }

    /// <summary>Where the finger came down, while it can still be a tap.</summary>
    private Vector2? _tapFrom;

    /// <summary>A tap: one of our men, or a place to look at. Never a route: a finger covers forty metres of this map.</summary>
    private void Tap(Vector2 at)
    {
        var rect = MapRect();
        if (!rect.HasPoint(at))
            return;
        const float reach = 22;
        var near = Session.CardUnits.Where(u => !u.IsOutOfAction)
            .Select(u => (Unit: u, Away: ToScreen(rect, u.Position.X, u.Position.Y).DistanceTo(at)))
            .Where(u => u.Away <= reach).OrderBy(u => u.Away).ThenBy(u => u.Unit.Id.Value).Select(u => u.Unit).FirstOrDefault();
        if (near is not null)
        {
            Session.SelectSquad(near.Squad);
            return;
        }
        var map = Session.Sim.Map;
        LookAt((at - rect.Position) / rect.Size * new Vector2(map.Width, map.Height) * Coords.PixelsPerCell);
        Visible = false;
    }

    public void Toggle() => Visible = !Visible;

    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        QueueRedraw();
        if (_notes is null || _close is null)
            return;
        var safe = TouchScale.Screen(GetViewport()).Safe;
        _notes.Position = new Vector2(safe.X, safe.Y);
        _notes.Size = new Vector2(MapRect().Position.X - safe.X - 20, 0);
        _close.Position = new Vector2(safe.Right - _close.Size.X, safe.Y);
    }

    private Rect2 MapRect()
    {
        var map = Session.Sim.Map;
        float shape = (float)map.Height / map.Width;
        if (TouchScale.On)
        {
            // Beside it on both sides room for the notes and the button, below it for the letters of the grid.
            var safe = TouchScale.Screen(GetViewport()).Safe;
            float width = Mathf.Min((safe.H - 28) / shape, safe.W - 2 * 150);
            return new Rect2(new Vector2(safe.X + (safe.W - width) / 2, safe.Y + 4), new Vector2(width, width * shape));
        }
        var size = Size;
        // Room for the title above and the hint below.
        float side = Mathf.Min(size.X - 80, size.Y - 170);
        var paper = new Vector2(side, side * shape);
        return new Rect2(new Vector2((size.X - paper.X) / 2, 45), paper);
    }

    private Vector2 ToScreen(Rect2 rect, double xCm, double yCm) =>
        rect.Position + new Vector2((float)(xCm / Session.Sim.Map.WidthCm), (float)(yCm / Session.Sim.Map.HeightCm)) * rect.Size;

    /// <summary>How near a man's mark on the map a click still picks him, in screen pixels.</summary>
    private const float PickPixels = 9;

    public override void _GuiInput(InputEvent @event)
    {
        if (TouchScale.On)
        {
            switch (@event)
            {
                case InputEventScreenTouch { Pressed: true, Index: > 0 }:
                    _tapFrom = null; // two fingers: no tap
                    break;
                case InputEventMouseButton { ButtonIndex: MouseButton.Left } finger when finger.Pressed:
                    _tapFrom = finger.Position;
                    break;
                case InputEventMouseMotion move when _tapFrom?.DistanceTo(move.Position) > Nmf.Client.Touch.TouchGesture.SlackPoints:
                    _tapFrom = null; // a drag
                    break;
                case InputEventMouseButton { ButtonIndex: MouseButton.Left } finger when _tapFrom is not null:
                    _tapFrom = null;
                    Tap(finger.Position);
                    break;
            }
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } click)
        {
            var rect = MapRect();
            if (rect.HasPoint(click.Position))
            {
                var t = (click.Position - rect.Position) / rect.Size;
                var map = Session.Sim.Map;
                var point = new Nmf.Sim.Core.Vec2((int)(t.X * map.WidthCm), (int)(t.Y * map.HeightCm));
                int reachCm = (int)(PickPixels * map.WidthCm / rect.Size.X);
                bool route = click.ButtonIndex == MouseButton.Left
                             && Session.MapClick(point, reachCm, click.DoubleClick, click.ShiftPressed, click.AltPressed).Result != ClickResult.None;
                if (!route)
                {
                    LookAt(new Vector2(t.X * map.Width, t.Y * map.Height) * Coords.PixelsPerCell);
                    Visible = false;
                }
            }
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        bool fi = Session.Language == "fi";
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.6f));
        var rect = MapRect();
        DrawRect(rect.Grow(6), new Color(0.3f, 0.23f, 0.15f));
        DrawTextureRect(_paper, rect, false);

        // Zones: the start area, the enemy position as reported, and where a search is to be made (spec 2026-10-10-events-design §5).
        foreach (var area in Nmf.Client.Mission.MissionPaper.Areas(Session))
        {
            var a = ToScreen(rect, area.Zone.Min.X, area.Zone.Min.Y);
            var b = ToScreen(rect, area.Zone.Max.X, area.Zone.Max.Y);
            var colour = area.Kind switch
            {
                Nmf.Client.Mission.MapAreaKind.Enemy => EnemyZone,
                Nmf.Client.Mission.MapAreaKind.Search => SearchZone,
                _ => StartZone,
            };
            DashedBox(a, b, colour);
            Text(font, new Vector2(a.X, a.Y - 6), area.Label, 15, colour);
        }

        // Objectives still open, numbered as on the orders.
        if (Session.Tracker is { } tracker)
        {
            // Only those shown on the orders, numbered as there; a search marks its area, never the place (spec 2026-10-10-events-design §5).
            foreach (var (number, objective, spot) in Nmf.Client.Mission.MissionPaper.MapObjectives(Session))
            {
                if (tracker.IsDone(objective.Id) || spot is not { } where)
                    continue;
                var at = ToScreen(rect, where.X, where.Y) + new Vector2(0, -14);
                if (Nmf.Client.Mission.MissionPaper.MarkZone(Session, objective) is { } zone)
                    at = ToScreen(rect, zone.Max.X, zone.Min.Y) + new Vector2(16, 4); // beside the zone box, clear of its name
                DrawCircle(at, 11, new Color(0.95f, 0.85f, 0.3f));
                DrawArc(at, 11, 0, Mathf.Tau, 24, InkColor, 1.5f);
                Text(font, at + new Vector2(-4, 6), number.ToString(), 16, InkColor);
            }
        }

        // What the men know about the enemy: seen now, or last seen / heard.
        foreach (var contact in Session.Knowledge.Contacts)
        {
            if (contact.Level == ContactLevel.Unknown || Session.Sim.FindUnit(contact.Target) is not { } target)
                continue;
            var p = ToScreen(rect, contact.Position.X, contact.Position.Y);
            if (contact.Level == ContactLevel.Visible)
            {
                if (target.IsOutOfAction)
                    FallenMark(p, Fallen, BodyMarks.Of(target, Session.PlayerSide) == BodyMark.Searched);
                else
                {
                    DrawCircle(p, 5, Enemy);
                    DrawArc(p, 5, 0, Mathf.Tau, 16, Colors.White, 1.2f);
                }
            }
            else
            {
                Text(font, p + new Vector2(-4, 6), "?", 17, Enemy with { A = 0.7f });
            }
        }

        // Where our men are going: the way under way, then the legs queued after it (dashed, numbered).
        foreach (var route in MapRoutes.For(Session))
        {
            bool selected = route.Men.Any(Session.Selection.Contains);
            var colour = Own with { A = selected ? 0.95f : 0.55f };
            for (int i = 1; i < route.Points.Count; i++)
            {
                var a = ToScreen(rect, route.Points[i - 1].X, route.Points[i - 1].Y);
                var b = ToScreen(rect, route.Points[i].X, route.Points[i].Y);
                if (i < route.QueuedFrom)
                    DrawLine(a, b, colour, selected ? 2.5f : 1.5f);
                else
                    DrawDashedLine(a, b, colour, selected ? 2.5f : 1.5f, 7);
            }
            if (route.Points.Count > 1)
            {
                var end = ToScreen(rect, route.Points[^1].X, route.Points[^1].Y);
                Cross(end, 4, colour, 2);
            }
            for (int i = route.QueuedFrom; i < route.Points.Count; i++)
            {
                var leg = ToScreen(rect, route.Points[i].X, route.Points[i].Y);
                DrawCircle(leg, 7, new Color(0.95f, 0.92f, 0.85f, 0.9f));
                Text(font, leg + new Vector2(-4, 5), (i - route.QueuedFrom + 1).ToString(), 12, Own);
            }
        }

        foreach (var unit in Session.CardUnits) // a man still to be found is not on the map
        {
            var (x, y) = Session.InterpolatedPositionCm(unit);
            var p = ToScreen(rect, x, y);
            if (unit.IsOutOfAction)
            {
                FallenMark(p, Own.Darkened(0.35f), BodyMarks.Of(unit, Session.PlayerSide) == BodyMark.Searched); // ours: a blue cross
                continue;
            }
            if (Session.Selection.Contains(unit.Id))
                DrawArc(p, 9, 0, Mathf.Tau, 20, ViewFrame, 2.5f); // selected: ringed as on the ground
            DrawCircle(p, 5, Own);
            DrawArc(p, 5, 0, Mathf.Tau, 16, Colors.White, 1.2f);
        }

        foreach (var signal in Signals())
            SignalDrawing.Draw(this, signal, ToScreen(rect, signal.At.X, signal.At.Y), 12, 2);

        // Grid letters along the top (west to east) and numbers down the side (north to south), every 100 m.
        var map = Session.Sim.Map;
        var labelColour = new Color(0.85f, 0.82f, 0.72f);
        for (int i = 0; i * 100 + 100 <= map.Width && i < 26; i++) // whole 100 m columns only
        {
            var at = ToScreen(rect, (i * 100 + 50) * 100, 0);
            Text(font, new Vector2(at.X - 5, rect.End.Y + 18), ((char)('A' + i)).ToString(), 13, labelColour);
        }
        for (int j = 0; j * 100 + 100 <= map.Height; j++)
        {
            var at = ToScreen(rect, 0, (j * 100 + 50) * 100);
            Text(font, new Vector2(rect.End.X + 10, at.Y + 5), (j + 1).ToString(), 13, labelColour);
        }

        // Where the camera looks now.
        var view = ViewRect();
        var worldPx = new Vector2(Session.Sim.Map.Width, Session.Sim.Map.Height) * Coords.PixelsPerCell;
        var va = rect.Position + view.Position / worldPx * rect.Size;
        var vb = rect.Position + view.End / worldPx * rect.Size;
        DrawRect(new Rect2(va, vb - va).Intersection(rect), ViewFrame, false, 1.5f);

        // North arrow and a 100 m scale bar.
        var north = rect.Position + new Vector2(rect.Size.X - 34, 40);
        DrawColoredPolygon([north + new Vector2(0, -22), north + new Vector2(9, 8), north + new Vector2(-9, 8)], InkColor);
        Text(font, north + new Vector2(-6, 30), fi ? "P" : "N", 18, InkColor);
        float hundred = rect.Size.X * 100f / Session.Sim.Map.Width;
        var s = rect.Position + new Vector2(24, rect.Size.Y - 24);
        DrawLine(s, s + new Vector2(hundred, 0), InkColor, 3);
        DrawLine(s + new Vector2(0, -6), s + new Vector2(0, 6), InkColor, 2);
        DrawLine(s + new Vector2(hundred, -6), s + new Vector2(hundred, 6), InkColor, 2);
        Text(font, s + new Vector2(hundred + 8, 6), "100 m", 15, InkColor);

        if (TouchScale.On)
            return; // beside the map: BuildTouch
        string title = Session.Mission?.Title.In(Session.Language) ?? "";
        Text(font, new Vector2(rect.Position.X, rect.Position.Y - 16), title, 22, Colors.White);
        string hint = Session.Selection.Count > 0
            ? fi ? "M / Esc — sulje · klikkaa: valitut menevät sinne · Shift: reitti piste pisteeltä · Alt: hiipien · tupla: juosten · oikea: katso"
                 : "M / Esc — close · click: the selected go there · Shift: a route leg by leg · Alt: sneaking · double: running · right: look"
            : fi ? "M / Esc — sulje · klikkaa miestä valitaksesi hänet (Shift: lisää) · klikkaa muualle katsoaksesi sinne"
                 : "M / Esc — close · click a man to select him (Shift: add) · click elsewhere to look there";
        Text(font, new Vector2(rect.Position.X, rect.End.Y + 40), hint, 15, new Color(0.85f, 0.85f, 0.8f));
    }

    /// <summary>Just right of the top-right corner of the objective's zone (or of the reported enemy position).</summary>
    private void DashedBox(Vector2 a, Vector2 b, Color colour)
    {
        DrawDashedLine(a, new Vector2(b.X, a.Y), colour, 2, 6);
        DrawDashedLine(new Vector2(b.X, a.Y), b, colour, 2, 6);
        DrawDashedLine(b, new Vector2(a.X, b.Y), colour, 2, 6);
        DrawDashedLine(new Vector2(a.X, b.Y), a, colour, 2, 6);
    }

    private void Cross(Vector2 p, float r, Color colour, float width = 2)
    {
        DrawLine(p - new Vector2(r, r), p + new Vector2(r, r), colour, width);
        DrawLine(p + new Vector2(-r, r), p + new Vector2(r, -r), colour, width);
    }

    private void Text(Font font, Vector2 at, string text, int size, Color colour)
    {
        DrawString(font, at + new Vector2(1, 1), text, HorizontalAlignment.Left, -1, size, new Color(1, 1, 1, 0.5f * colour.A));
        DrawString(font, at, text, HorizontalAlignment.Left, -1, size, colour);
    }

    /// <summary>A fallen man on the map: a cross on a pale spot; faded with a tick once our men have searched him.</summary>
    private void FallenMark(Vector2 p, Color colour, bool searched)
    {
        float a = searched ? 0.45f : 1f;
        DrawCircle(p, 5.5f, new Color(0.95f, 0.92f, 0.85f, 0.85f * a));
        Cross(p, 4, colour with { A = a }, 2.5f);
        if (searched)
            UnitView.Tick(this, p + new Vector2(7, -4), 4.5f, 1.8f);
    }
}
