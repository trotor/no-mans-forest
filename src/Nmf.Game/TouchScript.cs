using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Sim.Vision;

namespace Nmf.Game;

/// <summary>
/// Fingers from the command line, for pictures and checks of the touch view: the steps go through the engine as real
/// touches do, one after another, and what came of each is printed. Places are points of the screen, <c>@enemy</c>,
/// <c>@man</c>, or <c>#Hyökkää</c>, the button that says so. Steps: <c>tap:x,y</c>, <c>hold:x,y</c>, <c>drag:x,y,x2,y2</c>, <c>pinch:x,y,from,to</c> (distances),
/// <c>two:x,y</c> (a second finger while the first is down), <c>look:@enemy</c>, <c>contact</c> (wait for one),
/// <c>wait:seconds</c>, <c>shot</c> (the picture), <c>away</c> (the system takes the game off the screen), <c>won</c>, <c>quit</c>.
/// Works on the start page too, as long as the scene lasts.
/// </summary>
public partial class TouchScript : Node
{
    public string[] Steps { get; set; } = [];
    /// <summary>The battle, and its camera; neither on the start page.</summary>
    public GameSession? Session { get; set; }
    public CameraController? Camera { get; set; }
    public Action Shoot { get; set; } = () => { };
    /// <summary>Ends the mission in a victory, to see the report.</summary>
    public Action Won { get; set; } = () => { };
    /// <summary>The script takes the camera: a demo no longer moves it.</summary>
    public Action Looked { get; set; } = () => { };

    public override async void _Ready()
    {
        await Wait(0.5);
        foreach (string step in Steps)
        {
            var parts = step.Split(':', 2);
            await Do(parts[0], parts.Length > 1 ? parts[1] : "");
            if (!IsInsideTree())
                return;
            GD.Print(Session is null || Camera is null ? $"[NMF] touch {step}" : $"[NMF] touch {step}: orders {Session.GivenOrders().Count}, selected {Session.Selection.Count}, "
                     + $"{(Session.Clock.Paused ? "paused" : "running")}, plan {(Session.Preview is null ? "no" : "yes")}, camera {Camera.Position.Round()} × {Camera.Zoom.X:0.000}");
        }
    }

    private SignalAwaiter Wait(double seconds) => ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async System.Threading.Tasks.Task Do(string what, string where)
    {
        switch (what)
        {
            case "contact":
                for (int i = 0; i < 150 && Seen() is null; i++)
                    await Wait(0.2);
                if (Seen() is null)
                    GD.PushError("[NMF] --touch-do: no enemy seen in half a minute");
                break;
            case "look":
                Looked();
                Camera!.CenterOn(Camera.ToWorld(Place(where)));
                await Wait(0.1);
                break;
            case "wait":
                await Wait(double.Parse(where, CultureInfo.InvariantCulture));
                break;
            case "shot":
                Shoot();
                break;
            case "away":
                GetTree().Root.PropagateNotification((int)NotificationApplicationPaused);
                break;
            case "won":
                Won();
                break;
            case "quit":
                GetTree().Quit();
                break;
            case "tap":
                var at = Place(where);
                Press(0, at, true);
                await Wait(0.06);
                Press(0, at, false);
                await Wait(0.15);
                break;
            case "hold":
                Press(0, Place(where), true);
                await Wait(0.7);
                Press(0, Place(where), false);
                await Wait(0.15);
                break;
            case "drag" when Numbers(where) is [var x, var y, var x2, var y2]:
                Press(0, new Vector2(x, y), true);
                for (int i = 1; i <= 10; i++)
                {
                    Move(0, new Vector2(x, y).Lerp(new Vector2(x2, y2), i / 10f));
                    await Wait(0.02);
                }
                Press(0, new Vector2(x2, y2), false);
                await Wait(0.15);
                break;
            case "pinch" when Numbers(where) is [var x, var y, var from, var to]:
                var middle = new Vector2(x, y);
                Vector2 Apart(float d) => new(d / 2, 0);
                Press(0, middle - Apart(from), true);
                Press(1, middle + Apart(from), true);
                for (int i = 1; i <= 10; i++)
                {
                    float d = Mathf.Lerp(from, to, i / 10f);
                    Move(0, middle - Apart(d));
                    Move(1, middle + Apart(d));
                    await Wait(0.02);
                }
                Press(0, middle - Apart(to), false);
                await Wait(0.05);
                Press(1, middle + Apart(to), false);
                await Wait(0.15);
                break;
            case "two":
                Press(0, Place(where), true);
                await Wait(0.05);
                Press(1, Place(where) + new Vector2(60, 0), true);
                await Wait(0.05);
                Press(1, Place(where) + new Vector2(60, 0), false);
                Press(0, Place(where), false);
                await Wait(0.15);
                break;
            default:
                GD.PushError($"[NMF] --touch-do: unknown step '{what}:{where}'");
                break;
        }
    }

    private Nmf.Sim.Units.Unit? Seen() => Session?.Sim.Units.FirstOrDefault(u => u.Side != Session.PlayerSide && !u.IsOutOfAction && Session.Knowledge.LevelOf(u.Id) == ContactLevel.Visible);

    private Vector2 Place(string where)
    {
        if (where.StartsWith('#'))
        {
            var button = GetTree().Root.FindChildren("*", "Button", recursive: true, owned: false).OfType<Button>().LastOrDefault(b => b.IsVisibleInTree() && (b.Text == where[1..] || b is ItemButton item && item.Title == where[1..]));
            if (button is null)
                GD.PushError($"[NMF] --touch-do: no button '{where[1..]}'");
            return button?.GetGlobalRect().GetCenter() ?? Vector2.Zero;
        }
        var unit = where == "@enemy" ? Seen() : where == "@man" ? Session?.CardUnits.First(u => !u.IsOutOfAction) : null;
        return unit is not null && Camera is not null ? Camera.ToScreen(Coords.ToPixels(unit.Position)) : Numbers(where) is [var x, var y] ? new Vector2(x, y) : GetViewport().GetVisibleRect().Size / 2;
    }

    private static float[] Numbers(string text) =>
        text.Split(',').Select(n => float.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : float.NaN).Where(f => !float.IsNaN(f)).ToArray();

    /// <summary>From the interface's points to the window's pixels, where the system reports its touches.</summary>
    private Vector2 Pixels(Vector2 at) => GetViewport().GetFinalTransform() * at;

    private void Press(int finger, Vector2 at, bool down)
    {
        _last[finger] = at;
        Input.ParseInputEvent(new InputEventScreenTouch { Index = finger, Position = Pixels(at), Pressed = down });
    }

    private readonly Dictionary<int, Vector2> _last = [];

    /// <summary>With how far it went since the last time, as the system tells: the lists scroll by that.</summary>
    private void Move(int finger, Vector2 at)
    {
        var from = _last.GetValueOrDefault(finger, at);
        _last[finger] = at;
        Input.ParseInputEvent(new InputEventScreenDrag { Index = finger, Position = Pixels(at), Relative = Pixels(at) - Pixels(from) });
    }
}
