using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>
/// What the scene root asks of the view over the battlefield: the mouse's <see cref="Hud"/> or the fingers'
/// <see cref="TouchHud"/> (spec 2026-12-25-touch-ui-tips-design §4). What the news of the fight says is the same in both.
/// </summary>
public abstract partial class BattleHud : CanvasLayer
{
    public GameSession Session { get; set; } = null!;
    public ArtLibrary Art { get; set; } = null!;

    public Action? OrdersPressed { get; set; }
    public Action? MapPressed { get; set; }
    public Action? PausePressed { get; set; }
    public Action<double>? SpeedPressed { get; set; }
    /// <summary>Whether the game is (or, with a paper open, will be) paused: the pause button shows it.</summary>
    public Func<bool>? PausedAfter { get; set; }
    public Action<int>? SquadPressed { get; set; }
    /// <summary>The follow toggle (L) was pressed.</summary>
    public Action? FollowPressed { get; set; }
    public Action? SettingsPressed { get; set; }
    public Action? RetryPressed { get; set; }
    public Action? SavePressed { get; set; }
    /// <summary>Set for a campaign mission: the end screen goes back to the campaign instead of trying again or the menu.</summary>
    public Action? CampaignPressed { get; set; }
    public Action? MenuPressed { get; set; }
    public Action? QuitPressed { get; set; }
    /// <summary>Called before the menu opens (the owner closes the papers so it is never hidden under them).</summary>
    public Action? MenuOpening { get; set; }
    public Action<int>? PlanSelected { get; set; }
    public Action? PlanStart { get; set; }
    public Action? PlanReset { get; set; }
    public Action? PlanCancel { get; set; }

    /// <summary>What the bar at the top covers.</summary>
    public abstract float TopInset { get; }

    /// <summary>Where on the screen an attack plan can be seen, between what the view shows of it.</summary>
    public abstract Rect2 PlanRoom(Vector2 view);

    /// <summary>The game menu; the owner pauses the war while it is visible.</summary>
    public abstract Control GameMenu { get; }
    public abstract bool EndPanelVisible { get; }
    public abstract bool HelpVisible { get; }
    /// <summary>How much of the guide shows (it fades out while the men are busy).</summary>
    public abstract float GuideAlpha { set; }

    /// <summary>Full-screen views (orders, map) go on this layer, over everything else.</summary>
    public abstract void AddOverlay(Control overlay);
    public abstract void ToggleMenu();
    public abstract void HideMenu();
    public abstract void HideEndPanel();
    public abstract void ShowToast(string text, double seconds = 4);
    public abstract void ShowGuide(Vector2? screen, string text);
    public abstract void ShowTip(string? text, Vector2 at);
    /// <summary>The guided battle's tip (none: null) and the squad whose card it asks for (spec 2026-12-26-first-battle-design §4).</summary>
    public abstract void ShowLesson(string? text, int? squad);
    /// <summary>The player wants no more tips in this battle.</summary>
    public Action? LessonsSkipped { get; set; }
    public abstract void ShowPlanPanel(AttackPreview? preview);
    public abstract void AskAboutQueue(string text, Action goOn, Action callOff);
    public abstract void HideQueuePrompt();
    public abstract void ShowReport(string heading, IReadOnlyList<string> lines);

    /// <summary>Under the report: the result as text for a friend; hidden until there is one.</summary>
    protected Button CopyButton { get; set; } = null!;

    public void ShowCopy(string text)
    {
        CopyButton.Visible = true;
        CopyButton.Pressed += () => Ui.Copy(CopyButton, text, Session.Language);
    }
    public abstract void ShowFollow(bool on);
    public abstract void Tick(double delta);
    public abstract void Refresh();
    protected abstract void ShowEnd(string head, string stats);

    // Of the mouse and the keys only.
    public virtual void ShowCursorHint(string? text, Vector2 mouse) { }
    public virtual void ToggleHelp() { }
    public virtual void SetCardSize(CardSize size) { }
    public virtual void CycleCardSize() { }

    /// <summary>Objective and mission-end messages.</summary>
    /// <param name="result">How the mission went, when it ended in these events (computed once, by the caller).</param>
    public void OnEvents(System.Collections.Generic.IEnumerable<Nmf.Sim.Events.SimEvent> events, Nmf.Client.Mission.MissionResult? result = null)
    {
        foreach (var e in events)
        {
            if (e is Nmf.Sim.Events.CounterattackStarted shout && shout.Side != Session.PlayerSide
                && Nmf.Client.Mission.Alerts.Counterattack(shout, Session.OwnUnits.Where(u => !u.IsOutOfAction).Select(u => u.Position), Session.Language) is { } heard)
                ShowToast(heard);
            // Our planned attacks: the assault, a halt and why, the position taken.
            else if (e is Nmf.Sim.Events.PlannedAttackPhaseChanged phase && phase.Side == Session.PlayerSide
                     && Nmf.Client.Mission.Alerts.Phase(phase, Session.Language) is { } going)
                ShowToast(going);
            else if (e is Nmf.Sim.Events.PlannedAttackHalted halted && halted.Side == Session.PlayerSide)
                ShowToast(Nmf.Client.Mission.Alerts.Halted(halted, Session.Language));
            else if (e is Nmf.Sim.Events.PlannedAttackEnded ended && ended.Side == Session.PlayerSide
                     && Nmf.Client.Mission.Alerts.Ended(ended, Session.Language) is { } over)
                ShowToast(over);
            else if (e is Nmf.Sim.Events.CacheOpened cache && Nmf.Client.Mission.Alerts.Cache(cache, Session.PlayerSide, Session.Language) is { } stores)
                ShowToast(stores, seconds: 7);
            else if (e is Nmf.Sim.Events.UnitBandaged bound && Nmf.Client.Mission.Alerts.Bandaged(bound, Session.Sim, Session.PlayerSide, Session.Language) is { } aid)
                ShowToast(aid, seconds: 4);
            else if (Nmf.Client.Mission.Alerts.Mortar(e, Session.Language, Session.PlayerSide) is { } mortar)
                ShowToast(mortar, seconds: 5);
            else if (Nmf.Client.Mission.Alerts.Alarm(e, Session.OwnUnits.Where(u => !u.IsOutOfAction && !u.Stranded).Select(u => u.Position),
                         Session.PlayerSide, Session.Language) is { } alarm)
                ShowToast(alarm, seconds: 5);
        }
        if (Session.Tracker is not { } tracker)
            return;
        bool fi = Session.Language == "fi";
        foreach (var e in events)
        {
            if (e is Nmf.Sim.Events.MissionMessage message)
                ShowToast(message.Text.In(Session.Language), seconds: 8);
            else if (e is Nmf.Sim.Events.StrandedFound found)
                ShowToast(Nmf.Client.Mission.Alerts.Found(found, Session));
            else if (e is Nmf.Sim.Events.ObjectiveRevealed revealed && Nmf.Client.Mission.Alerts.Revealed(revealed, Session) is { } newObjective)
                ShowToast(newObjective, seconds: 6);
            else if (e is Nmf.Sim.Events.ObjectiveChanged changed && tracker.IsVisible(changed.Id)
                     && tracker.Spec.Objectives.FirstOrDefault(o => o.Id == changed.Id) is { } objective)
            {
                string text = objective.Text.In(Session.Language);
                ShowToast(changed.Done ? (fi ? "Tavoite täytetty: " : "Objective complete: ") + text
                                       : (fi ? "Tavoite menetetty: " : "Objective lost: ") + text);
            }
            else if (e is Nmf.Sim.Events.MissionEnded ended)
            {
                result ??= Nmf.Client.Mission.MissionResult.From(Session);
                string losses = Nmf.Client.Mission.MissionProgress.LossesText(result.OwnKilled, result.OwnWounded, Session.Language);
                string head = ended.Success ? (fi ? "TEHTÄVÄ SUORITETTU" : "MISSION ACCOMPLISHED") : (fi ? "TEHTÄVÄ EPÄONNISTUI" : "MISSION FAILED");
                string stats = fi
                    ? $"Aika {result.TimeText} · tavoitteet {result.ObjectivesDone}/{result.Objectives}\nOmat tappiot: {losses}\nVihollisia pois taistelusta (nähty): {result.EnemyDown}"
                    : $"Time {result.TimeText} · objectives {result.ObjectivesDone}/{result.Objectives}\nOwn losses: {losses}\nEnemy out of action (seen): {result.EnemyDown}";
                ShowEnd(head, stats);
            }
        }
    }
}
