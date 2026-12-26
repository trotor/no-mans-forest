using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Mission;
using Nmf.Client.Touch;
using Nmf.Sim.Core;

namespace Nmf.Game;

/// <summary>
/// The fingers on the battlefield (spec 2026-12-25-touch-ui-tips-design §5, §6): what they mean is <see cref="TouchGesture"/>'s
/// to say, what can be ordered <see cref="TouchMenu"/>'s; this moves the camera and opens and closes the buttons.
/// </summary>
public partial class TouchInput : Node
{
    /// <summary>How far from the finger a target is still picked, in points.</summary>
    private const float ReachPoints = 22;

    public GameSession Session { get; set; } = null!;
    public CameraController Camera { get; set; } = null!;
    public TouchHud Hud { get; set; } = null!;
    public UnitView Units { get; set; } = null!;
    public OverlayPause Pause { get; set; } = null!;
    /// <summary>Whether the war waits while the buttons are open.</summary>
    public Func<bool> PauseForOrders { get; set; } = () => true;
    /// <summary>A row of the menu, with all it shows and sounds.</summary>
    public Action<MenuItem> Run { get; set; } = _ => { };
    /// <summary>The player moved the map: it no longer follows the men.</summary>
    public Action MapMoved { get; set; } = () => { };
    /// <summary>What our men can tell of the enemy there, if one is there.</summary>
    public Func<Vec2, int, string?> Describe { get; set; } = (_, _) => null;

    private const string Overlay = "buttons";
    private readonly TouchGesture _gesture = new(1); // the interface is in points here
    private readonly HashSet<int> _down = [];
    private TouchMenu? _menu;
    private bool _queueing;
    private readonly TapPair _pair = new();
    /// <summary>The buttons a tap asked for, held back a moment in case it is the first of two.</summary>
    private TouchMenu? _waiting;
    /// <summary>Kept from mission to mission.</summary>
    private static readonly WayToMove Way = new();

    private int ReachCm() => Math.Max(GameSession.ClickRadiusCm, (int)(ReachPoints / Camera.Zoom.X / Coords.PixelsPerCm));

    private Vec2 At(Vector2 screen) => Coords.ToCm(Camera.ToWorld(screen));

    public override void _Ready()
    {
        Hud.OrderPressed = item =>
        {
            var menu = _menu;
            Close();
            if (menu is not null)
                Give(menu, item);
        };
        Hud.QueueSwitched = on =>
        {
            _queueing = on;
            if (_menu is { } menu)
                Open(MenuAt(menu.At) ?? menu, keepList: true);
        };
    }

    private TouchMenu? MenuAt(Vec2 point) => TouchMenu.For(Session, point, ReachCm(), _queueing, way: Way.For(Session));

    /// <summary>The order given, if it still goes to the men it was meant for, and said where it was given.</summary>
    private void Give(TouchMenu menu, MenuItem item)
    {
        if (!menu.StillHolds(Session))
            return;
        Way.Learn(item.Slot);
        string said = menu.Buttons.Concat(menu.More).FirstOrDefault(b => b.Item == item)?.Text ?? "";
        Run(item);
        Hud.SayOrder(said, item.Slot, menu.At);
    }

    /// <summary>A finger that came down on the battlefield is ours until it lifts, whatever it is drawn over.</summary>
    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventScreenDrag drag when _down.Contains(drag.Index):
                Move(drag.Index, drag.Position);
                break;
            case InputEventScreenTouch { Pressed: false } lift when _down.Remove(lift.Index):
                if (lift.Canceled)
                    Forget();
                else
                    Up(lift.Index, lift.Position);
                break;
        }
    }

    /// <summary>Only what no button took: a finger on a button never starts anything on the map.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventScreenTouch { Pressed: true } touch)
            return;
        _down.Add(touch.Index);
        Down(touch.Index, touch.Position);
        GetViewport().SetInputAsHandled();
    }

    public override void _Notification(int what)
    {
        // The system took over (a call, the app switcher): the lifts may never come.
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationPaused)
            Forget();
    }

    public override void _Process(double delta)
    {
        if (Session.Preview is not null || Hud.GameMenu.Visible)
            Close();
        if (_menu is { } menu)
        {
            if (menu.StillHolds(Session))
                Hud.PlaceButtons(Camera.ToScreen(Coords.ToPixels(menu.At)));
            else
                Close();
        }
        if (_waiting is not null && (Session.Preview is not null || !_waiting.StillHolds(Session)))
            DropWaiting();
        if (_pair.Tick(delta) && _waiting is { } alone)
        {
            DropWaiting();
            Open(alone, keepList: false);
        }
        Hud.FollowMark(point => Camera.ToScreen(Coords.ToPixels(point)));
        if (_gesture.Tick(delta))
            LongPress(new Vector2(_gesture.Start.X, _gesture.Start.Y));
    }

    /// <summary>Every finger forgotten: a paper opened over the map, or the game left the screen.</summary>
    public void Forget()
    {
        _down.Clear();
        DropWaiting();
        _gesture.Cancel();
        _planDrag = null;
        Units.PlanDrag = null;
    }

    private void Down(int finger, Vector2 at)
    {
        Hud.ShowTip(null, at);
        if (Session.Preview is { } plan && _down.Count == 1 && TakePlan(plan, at))
        {
            _planFinger = finger;
            return;
        }
        if (_planDrag is not null)
        {
            _planDrag = null; // a second finger: the map is meant, the plan stays as it was
            Units.PlanDrag = null;
            _gesture.Down(_planFinger, _planAt.X, _planAt.Y);
        }
        _gesture.Down(finger, at.X, at.Y);
    }

    private void Move(int finger, Vector2 at)
    {
        if (_planDrag is { } held)
        {
            if (finger == _planFinger)
            {
                _planAt = at;
                Units.PlanDrag = (held.Handle, At(at));
            }
            return;
        }
        var move = _gesture.Move(finger, at.X, at.Y);
        if (_gesture.Kind is not (TouchKind.Pan or TouchKind.Pinch) || move == TouchMove.Nothing)
            return;
        DropWaiting();
        MapMoved();
        Camera.Drag(new Vector2(move.Dx, move.Dy));
        if (move.Zoom != 1)
            Camera.ZoomAbout(move.Zoom, new Vector2(move.X, move.Y));
    }

    private void Up(int finger, Vector2 at)
    {
        if (_planDrag is not null)
        {
            if (finger == _planFinger)
                DropPlan(at);
            return;
        }
        if (_gesture.Up(finger, at.X, at.Y) == TouchKind.Tap)
            Tap(at);
    }

    private void Tap(Vector2 at)
    {
        if (Session.Preview is not null)
            return; // the plan has its own buttons
        bool second = _pair.Tap(at.X, at.Y);
        var meant = _waiting;
        if (meant is not null)
        {
            _waiting = null;
            Hud.OfferOrder(null, default, default);
        }
        if (second && meant is not null)
        {
            Give(meant, meant.Buttons[0].Item);
            return;
        }
        if (_menu is { } open)
        {
            _pair.Forget();
            bool again = open.Buttons.Count > 0 && at.DistanceTo(Camera.ToScreen(Coords.ToPixels(open.At))) <= ReachPoints;
            if (again)
                Hud.OrderPressed!(open.Buttons[0].Item);
            else
                Close();
            return;
        }
        var point = At(at);
        if (MenuAt(point) is { } menu)
        {
            _waiting = menu;
            Hud.OfferOrder(menu.Buttons[0].Text, menu.Buttons[0].Item.Slot, menu.At);
        }
        else if (TouchMenu.SquadTap(Session, point, ReachCm()) is { } squad)
        {
            Hud.SquadPressed?.Invoke(squad);
        }
    }

    private void DropWaiting()
    {
        if (_waiting is null)
            return;
        _waiting = null;
        _pair.Forget();
        Hud.OfferOrder(null, default, default);
    }

    private void LongPress(Vector2 at)
    {
        if (Session.Preview is null && Describe(At(at), ReachCm()) is { } told)
        {
            Close();
            Hud.ShowTip(told, at);
        }
    }

    private void Open(TouchMenu menu, bool keepList)
    {
        if (_menu is null && PauseForOrders())
            Pause.Opened(Overlay);
        _menu = menu;
        Hud.ShowButtons(menu, Camera.ToScreen(Coords.ToPixels(menu.At)), _queueing, keepList);
    }

    /// <summary>The buttons away without an order; whether there were any.</summary>
    public bool Close()
    {
        if (_menu is null)
            return false;
        _menu = null;
        Hud.HideButtons();
        Pause.Closed(Overlay);
        return true;
    }

    /// <summary>For pictures: the buttons for a point of the map.</summary>
    public void OpenAt(Vec2 point)
    {
        if (MenuAt(point) is { } menu)
            Open(menu, keepList: false);
    }

    // The attack plan's handles and way under the finger.

    private (PlanHandle? Handle, int Slot)? _planDrag;
    private int _planFinger;
    private Vector2 _planFrom, _planAt;
    private double _planHeld;

    private bool TakePlan(AttackPreview plan, Vector2 at)
    {
        var point = At(at);
        int reach = ReachCm();
        if (plan.HandleAt(point, reach) is { } handle)
            _planDrag = (handle, 0);
        else if (plan.ViaSlotAt(point, reach) is { } slot)
            _planDrag = (null, slot);
        else
            return false;
        (_planFrom, _planAt) = (at, at);
        _planHeld = Time.GetTicksMsec();
        return true;
    }

    private void DropPlan(Vector2 at)
    {
        var (handle, slot) = _planDrag!.Value;
        _planDrag = null;
        Units.PlanDrag = null;
        if (Session.Preview is not { } plan)
            return;
        if (at.DistanceTo(_planFrom) >= TouchGesture.SlackPoints)
        {
            if (handle is { } moved)
                plan.Drag(moved, At(at));
            else
                plan.AddVia(At(at), slot);
        }
        else if (handle is { Kind: PlanHandleKind.Via } via && Time.GetTicksMsec() - _planHeld >= TouchGesture.LongPressSeconds * 1000)
        {
            plan.RemoveVia(via.Index); // held where it is: away with it
        }
        else
        {
            return;
        }
        Hud.ShowPlanPanel(plan);
    }
}
