using System;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Effects;
using Nmf.Client.Mission;
using Nmf.Client.Touch;

namespace Nmf.Game;

/// <summary>The touch view joined to the scene root (spec 2026-12-25-touch-ui-tips-design §4–§6).</summary>
public partial class GameRoot
{
    private void SetUpTouch(GameSession session, TouchHud hud, OverlayPause pause, bool resumed)
    {
        _units.HoverActive = false;
        _camera.BottomOverscroll = hud.BottomInset;
        TouchSquads.Start(session, resumed);
        hud.EverybodyPressed = session.Selection.Clear;
        hud.SquadLookedAt = squad =>
        {
            LetGoOfMen(session);
            LookAtSquad(session, squad);
        };
        hud.ManPressed = id =>
        {
            session.Selection.Clear();
            SelectMan(session, id);
        };
        hud.StancePressed = stance =>
        {
            session.OrderStance(stance);
            FlashStanceOrder(session);
        };
        hud.StopPressed = () =>
        {
            session.OrderStop();
            FlashStanceOrder(session);
        };
        hud.FirePressed = session.CycleFirePolicy;
        hud.PanelOpen = (name, open) =>
        {
            if (open) pause.Opened(name); else pause.Closed(name);
        };
        hud.SavePressed = () =>
        {
            // A mission already over leaves nothing to save: only out.
            if (!Nmf.Client.Saves.SavedGame.CanSave(session) || SaveGame(session))
                Relaunch(null);
        };
        _touch = new TouchInput
        {
            Session = session, Camera = _camera, Hud = hud, Units = _units, Pause = pause,
            PauseForOrders = () => Settings.PauseForOrders,
            Run = item => RunMenuItem(session, item),
            MapMoved = () => LetGoOfMen(session),
            Describe = (point, reach) => session.InspectAt(point, reach) is { } seen ? DescribeEnemy(seen, null) : DescribeEnemy(null, session.ContactAt(point, reach)),
        };
        AddChild(_touch);
        void Covered(CanvasItem paper)
        {
            if (!paper.Visible)
                return;
            _touch!.Forget();
            _touch.Close();
            hud.CloseSquad();
        }
        _orders.VisibilityChanged += () => Covered(_orders);
        _mapView.VisibilityChanged += () => Covered(_mapView);
        hud.GameMenu.VisibilityChanged += () => Covered(hud.GameMenu);
    }

    /// <summary>Each frame of the touch view, after the news of the fight.</summary>
    private void UpdateTouch(GameSession session)
    {
        if (_touch is null)
            return;
        if (TouchSquads.Update(session, session.Language) is { } fallen)
            _hud.ShowToast(fallen, seconds: 5);
    }

    /// <summary>The end a check asked for (<c>won</c>), told to the game like any other.</summary>
    private Nmf.Sim.Events.SimEvent? _endedByScript;

    /// <summary><c>--touch-do=</c>: fingers from the command line, for pictures and checks (<see cref="TouchScript"/>).</summary>
    private void StartTouchScript(GameSession? session, string[] args)
    {
        if (args.FirstOrDefault(a => a.StartsWith("--touch-do=", StringComparison.Ordinal)) is not { } script)
            return;
        _screenshotFrame = int.MaxValue; // the script says when
        AddChild(new TouchScript
        {
            Steps = script["--touch-do=".Length..].Split('/'), Session = session, Camera = _camera,
            Looked = () =>
            {
                _demoFollow = false;
                if (session is not null)
                    LetGoOfMen(session);
            },
            Won = () => _endedByScript = session?.Tracker?.End(true, session.Sim.Tick),
            Shoot = () =>
            {
                _screenshotAtSeconds = null;
                _screenshotFrame = _frame + 2;
            },
        });
    }
}
