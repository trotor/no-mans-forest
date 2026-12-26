using System;
using System.IO;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Audio;
using Nmf.Client.Mission;
using Nmf.Client.Campaign;
using Nmf.Client.Saves;
using Nmf.Content.Campaigns;
using Nmf.Client.Art;
using Nmf.Client.Effects;
using Nmf.Content;
using Nmf.Content.Audio;
using Nmf.Sim.Mission;
using Nmf.Content.Missions;
using Nmf.Content.Weapons;
using Nmf.Content.Tiled;
using Nmf.Sim.Core;
using Nmf.Sim.Scenarios;
using Nmf.Sim.Units;
using Nmf.Sim.World;
using GridMap = Nmf.Sim.World.GridMap;

namespace Nmf.Game;

/// <summary>Scene root: loads the skirmish, builds the views and turns input into session calls.</summary>
public partial class GameRoot : Node2D
{
    private const int ClickRadiusCm = 150;
    private int _screenshotFrame = 90;
    /// <summary>Game seconds to shoot at instead of a frame: the same moment of the fight whatever the frame rate.</summary>
    private double? _screenshotAtSeconds;
    private EffectKind? _screenshotOn;
    private Vector2? _heldAt;

    private GameSession? _session;
    private ArtLibrary _art = null!;
    private GroundView _ground = null!;
    private DecorationView _decorations = null!;
    private WeatherView? _weather;

    /// <summary>By the settings, at once when they change.</summary>
    private void ShowWeather()
    {
        if (_weather is not null)
            _weather.Visible = Settings.Weather || _weather.Weather == Weather.Fog; // the fog hides men: always shown
        DecorationView.SetWind(Settings.Weather);
    }

    private UnitView _units = null!;
    private FogView _fog = null!;
    private OrdersView _orders = null!;
    private MapView _mapView = null!;
    private OverlayPause? _overlayPause;
    private BattleHud _hud = null!;
    private TouchInput? _touch;
    private CameraController _camera = null!;
    private Vector2? _dragStart;
    private readonly LeftDrag _leftDrag = new();
    private bool _ignoreNextRelease;
    private string? _screenshotPath;
    private int _frame;

    public override async void _Ready()
    {
        // tools/picture.py: without a window the size comes over the debugger, a few frames late.
        for (int i = 0; i < 300 && DisplayServer.GetName() == "embedded" && DisplayServer.WindowGetSize().X < 200; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        bool firstStart = !_windowSetUp;
        if (!_windowSetUp) // once: a scene reload (a mission started, tried again) keeps the window as the player left it
        {
            SetupWindow();
            _windowSetUp = true;
            Settings = LoadSettings();
            UnitNames.Looks = Settings.Men;
            Shop.Open(OS.GetCmdlineUserArgs().Where(a => a.StartsWith("--shop=", StringComparison.Ordinal)).Select(a => a["--shop=".Length..]).FirstOrDefault());
            // For pictures, from the project only, like --shop=.
            if (OS.HasFeature("editor") && OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--outfit=", StringComparison.Ordinal)) is { } outfit)
                Settings = Settings with { Outfit = Outfits.Known(outfit["--outfit=".Length..]) };
            // What the settings choose for a start; K, L and V change these while playing.
            Hud.CardSizeChoice = CardSizeOf(Settings.CardSize);
            FollowOn = Settings.FollowAtStart;
            UnitView.SoundMarksOn = Settings.SoundMarksEffective(MuteArg);
        }
        ApplySettings(Settings, windowMode: firstStart);
        // Space past the map edges (visible when scrolling the south edge above the cards) matches the HUD panels.
        RenderingServer.SetDefaultClearColor(new Color(0.09f, 0.1f, 0.07f));
        string? contentRoot = ContentLocator.FindContentRoot(ProjectSettings.GlobalizePath("res://"))
                              ?? ContentLocator.FindContentRoot(OS.GetExecutablePath().GetBaseDir());
        if (contentRoot is null)
        {
            GD.PushError("[NMF] content/ directory not found");
            GetTree().Quit(1);
            return;
        }

        _contentRoot = contentRoot;
        // --campaign-play=id: straight into the campaign's next mission (for screenshots and checks).
        if (firstStart && _launch is null && LaunchArgs.CampaignPlay(OS.GetCmdlineUserArgs()) is { } id)
        {
            try
            {
                var spec = CampaignLoader.Load(Path.Combine(contentRoot, "core", "campaigns", id));
                var state = LoadCampaignState(spec);
                if (state.Completed || !CampaignMission.CanPlay(state))
                    _toCampaign = id; // over, or nobody left: the campaign view says so
                else
                {
                    _launch = new Launch(spec.Chapters[state.Chapter].Mission, Language(), id);
                    _launchFromCommandLine = true; // its screenshot and demo options still apply
                }
            }
            catch (ContentLoadException ex)
            {
                GD.PushError($"[NMF] {ex.Message}");
            }
        }
        // --resume: straight into the saved mission.
        if (firstStart && _launch is null && OS.GetCmdlineUserArgs().Contains("--resume")
            && SaveChoice.Of(SaveFiles.LoadAuto(), SaveFiles.LoadOwn(), new MissionProgress()) is { } kept)
        {
            _resume = kept;
            _launch = new Launch(kept.Mission, Language(), kept.Campaign, kept.Fixed ? kept.Seed : null);
            _launchFromCommandLine = true;
        }
        var resume = _resume; // once: trying again after it starts afresh
        _resume = null;
        if (ShowsMenu())
        {
            if (CampaignToShow() is { } campaignId)
                ShowCampaign(contentRoot, campaignId);
            else
                ShowMenu(contentRoot);
            return;
        }

        MissionSpec? mission = null;
        GridMap map;
        try
        {
            if (MissionId() is { } missionId)
                mission = MissionLoader.Load(Path.Combine(contentRoot, "core", "missions", missionId));
            // A campaign mission: its slots filled with the platoon's men, as campaign.json has them now.
            if (_launch is { Campaign: { } campaignId } && mission is not null)
            {
                var campaign = CampaignLoader.Load(Path.Combine(contentRoot, "core", "campaigns", campaignId));
                var state = LoadCampaignState(campaign);
                if (resume is not null && !resume.FitsCampaign(state.ToJson()))
                {
                    CannotResume();
                    return;
                }
                try
                {
                    mission = CampaignMission.Apply(mission, state);
                }
                catch (CampaignException)
                {
                    // Not while the scene is still being readied: the reload waits for the end of the frame.
                    string why = CampaignMission.CanPlay(state) ? CampaignText.NobodyGoes(Language()) : CampaignText.NobodyLeft(Language());
                    Callable.From(() => ShowCampaignScreen(campaignId, why)).CallDeferred();
                    return;
                }
                _campaign = (campaign, state);
            }
            map = TmxMapLoader.Load(Path.Combine(contentRoot, "core", "maps", (mission?.Map ?? MapName()) + ".tmx"));
        }
        catch (Exception ex) when (ex is MapLoadException or ContentLoadException)
        {
            Fail(ex.Message);
            return;
        }

        System.Collections.Generic.IReadOnlyDictionary<string, Nmf.Sim.Combat.WeaponDef> weapons;
        System.Collections.Generic.IReadOnlyDictionary<string, Nmf.Sim.Combat.GrenadeDef> grenades;
        System.Collections.Generic.IReadOnlyList<Nmf.Sim.Tactics.TacticDef> tactics;
        try
        {
            _art = ArtLibrary.Load(contentRoot, Settings.Outfit);
            weapons = WeaponLoader.LoadDirectory(Path.Combine(contentRoot, "core", "weapons"));
            grenades = GrenadeLoader.LoadDirectory(Path.Combine(contentRoot, "core", "grenades"));
            tactics = Nmf.Content.Tactics.TacticLoader.LoadDirectory(Path.Combine(contentRoot, "core", "tactics"));
        }
        catch (Exception ex) when (ex is IOException or FormatException or ContentLoadException)
        {
            Fail(ex.Message);
            return;
        }

        // The mission may favour or rule out ways of attacking; a name no tactic has is a content error.
        var tacticRules = mission?.Tactics ?? Nmf.Sim.Mission.MissionTactics.None;
        if (Nmf.Sim.Tactics.TacticChoice.Unknown(tactics, tacticRules) is { Count: > 0 } unknown)
        {
            Fail($"mission '{mission!.Id}': unknown tactics {string.Join(", ", unknown)}");
            return;
        }

        // Each game its own (spec 2026-12-24-variation-design); a saved one as it was.
        ulong seed = resume?.Seed ?? _launch?.Seed ?? LaunchArgs.Seed(Args(), Automated, () => (ulong)Random.Shared.NextInt64(1, (long)ChallengeCode.MaxSeed + 1));
        GameSession session;
        try
        {
            if (mission is not null)
                mission = MissionVariation.Roll(mission, map, seed);
            session = mission is null
                ? new GameSession(SkirmishScenario.Create(map, seed, weapons, grenades))
                : new GameSession(MissionScenario.Create(map, mission, weapons, grenades, seed, tactics), mission, Language());
        }
        catch (ArgumentException ex)
        {
            Fail(ex.Message);
            return;
        }
        _weapons = weapons;
        if (_campaign is not null)
            session.Tally = CampaignTally.For(session.Sim, session.PlayerSide);
        if (resume is not null && !await PlayAgain(resume, session))
            return;
        _session = session;
        if (_campaign is { } started)
            GD.Print($"[NMF] campaign {started.Spec.Id}: {mission!.Id} with {string.Join(", ", mission.Player.Where(p => !p.Stranded).Select(p => p.Name))}");
        if (OS.GetCmdlineUserArgs().Contains("--open=settings"))
            CallDeferred(MethodName.OpenSettings);
        session.Tactics = Nmf.Sim.Tactics.TacticChoice.For(tactics, tacticRules);
        session.PreviewAttacks = Settings.PreviewAttacks;
        _openPlanPending = OS.GetCmdlineUserArgs().Contains("--open=plan");

        map = session.Sim.Map; // with the mission's things on it, and their clearings
        // World draw order: ground, rocks and bushes, soldiers, tree canopies, fog.
        var relief = Relief.Of(map);
        bool winter = session.Sim.Winter is not null;
        _ground = GroundView.Create(session.PlayerMap, _art, relief, winter);
        AddChild(_ground);
        _decorations = new DecorationView();
        _decorations.Build(session.PlayerMap, _art, relief, winter);
        AddChild(_decorations.LowLayer);
        _units = new UnitView { Session = session, Art = _art, Animator = new UnitAnimator(), Effects = new CombatEffects() };
        AddChild(_units);
        AddChild(_decorations.CanopyLayer);
        AddChild(new SmokeView { Effects = _units.Effects, Winter = winter });
        _fog = new FogView { Session = session };
        AddChild(_fog);
        AddChild(new NightView { Session = session, WorldSize = new Vector2(map.Width, map.Height) * Coords.PixelsPerCell });
        _weather = new WeatherView { Weather = WeatherChoice.For(session.Mission?.Start, winter, session.Sim.Fog), WorldSize = new Vector2(map.Width, map.Height) * Coords.PixelsPerCell };
        AddChild(_weather);
        ShowWeather();
        _camera = new CameraController { WorldSize = new Vector2(map.Width, map.Height) * Coords.PixelsPerCell, BottomOverscroll = CardSizes.Layout(Hud.CardSizeChoice).BarHeightPx };
        AddChild(_camera);
        _camera.MakeCurrent();
        _camera.Zoom = new Vector2(0.7f, 0.7f) / TouchScale.WorldFactor; // a Close Combat-like overview to start with
        _camera.MaxZoom /= TouchScale.WorldFactor;
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--cards=", StringComparison.Ordinal) && Enum.TryParse<CardSize>(arg["--cards=".Length..], ignoreCase: true, out var cardSize))
                Hud.CardSizeChoice = cardSize; // --cards=large|small|icon
            else if (arg == "--outlines=strong")
                UnitView.OutlineChoice = OutlineStrength.Strong;
            else if (arg == "--follow")
                FollowOn = true;
        _hud = TouchScale.On ? new TouchHud() : new Hud
        {
            CardClicked = (id, additive) =>
            {
                if (!additive)
                    session.Selection.Clear();
                SelectMan(session, id);
            },
            CardDoubleClicked = id =>
            {
                if (session.Sim.FindUnit(id) is { } unit)
                    _camera.CenterOn(Coords.ToPixels(unit.Position));
            },
            CardBarHeightChanged = height => _camera.BottomOverscroll = height,
        };
        _hud.Session = session;
        _hud.Art = _art;
        _hud.CampaignPressed = _campaign is { } playing ? () => ShowCampaignScreen(playing.Spec.Id) : null;
        _hud.LessonsSkipped = () => (_lessonsSkipped, _lessonWait) = (true, 0);
        AddChild(_hud);

        var firstOwn = session.CardUnits.FirstOrDefault();
        if (firstOwn is not null)
            _camera.CenterOn(Coords.ToPixels(firstOwn.Position) + new Vector2(0, -200));

        _orders = new OrdersView { Session = session };
        _hud.AddOverlay(_orders);
        _mapView = new MapView
        {
            Session = session,
            ViewRect = () =>
            {
                var size = GetViewportRect().Size / _camera.Zoom;
                return new Rect2(_camera.Position - size / 2, size);
            },
            LookAt = point =>
            {
                LetGoOfMen(session); // looking elsewhere on the map
                _camera.CenterOn(point);
            },
            Signals = () => _units.Effects.Signals,
        };
        _hud.AddOverlay(_mapView);
        // Any open paper stops the war; the game resumes as it was when the last one closes.
        var pause = new OverlayPause(session.Clock);
        _overlayPause = pause;
        _orders.VisibilityChanged += () => { if (_orders.Visible) pause.Opened("orders"); else pause.Closed("orders"); };
        _mapView.VisibilityChanged += () => { if (_mapView.Visible) pause.Opened("map"); else pause.Closed("map"); };
        _hud.OrdersPressed = () => { _hud.HideMenu(); _mapView.Visible = false; _orders.Toggle(); };
        _hud.MapPressed = () => { _hud.HideMenu(); _orders.Close(); _mapView.Toggle(); };
        // While a paper is open the war stays stopped; the buttons then choose how it resumes when the paper closes.
        _hud.PausePressed = pause.TogglePause;
        _hud.SpeedPressed = speed =>
        {
            session.SetSpeed(speed);
            pause.Resume();
        };
        _hud.PausedAfter = () => pause.PausedAfter;
        _hud.PlanSelected = index => { session.Preview?.Select(index); _hud.ShowPlanPanel(session.Preview); };
        _hud.PlanStart = () => ConfirmPlan(session);
        _hud.PlanReset = () => { session.Preview?.Reset(); _hud.ShowPlanPanel(session.Preview); };
        _hud.PlanCancel = session.ClosePreview;
        _hud.RetryPressed = Retry;
        _hud.SavePressed = () => { _hud.HideMenu(); SaveGame(session); };
        _hud.SettingsPressed = OpenSettings;
        _hud.MenuPressed = () => Relaunch(null);
        _hud.QuitPressed = () => GetTree().Quit();
        _hud.MenuOpening = () => { _orders.Close(); _mapView.Visible = false; };
        _hud.GameMenu.VisibilityChanged += () => { if (_hud.GameMenu.Visible) pause.Opened("menu"); else pause.Closed("menu"); };
        _hud.SquadPressed = squad => session.SelectSquad(squad);
        _hud.FollowPressed = () => ToggleFollow(session);
        _hud.ShowFollow(FollowOn);
        if (_hud is TouchHud touchHud)
            SetUpTouch(session, touchHud, pause, resumed: resume is not null);

        var args = Args();
        bool automated = args.Any(a => a.StartsWith("--demo", StringComparison.Ordinal) || a.StartsWith("--screenshot", StringComparison.Ordinal));
        _automated = automated;
        // The hearing always runs (sounds can be shown as marks); demos, screenshots and --mute silence the master bus.
        _audio = AudioView.Create(contentRoot);
        if (_audio is not null)
            AddChild(_audio);
        _audio?.PlayAmbience(Ambience.CueFor(session.Sim.Winter is not null, session.Mission?.Light ?? Nmf.Sim.World.LightLevel.Day));
        if (automated)
            AudioServer.SetBusMute(0, true);
        if (args.Contains("--mute"))
        {
            AudioServer.SetBusMute(0, true);
            UnitView.SoundMarksOn = true;
        }
        if (args.Contains("--sound-marks"))
            UnitView.SoundMarksOn = true;
        ParseScreenshotArgs(args);
        _frame = 0; // playing a save again took frames too
        StartTouchScript(session, args);
        _mapView.Visible = args.Contains("--open=map");
        if (mission?.Debug == true)
        {
            _units.RevealAll = true; // a testbed is shown whole
            _fog.Visible = false;
        }
        if (resume is not null)
        {
            if (resume.View is { Zoom: > 0 } view)
            {
                _camera.Zoom = new Vector2(view.Zoom, view.Zoom);
                _camera.CenterOn(new Vector2(view.X, view.Y));
            }
            _hud.ShowToast((session.Language == "fi", TouchScale.On) switch
            {
                (true, true) => "Jatketaan tallennuksesta. Peli on tauolla: ▶ jatkaa.",
                (true, false) => "Jatketaan tallennuksesta. Peli on tauolla: välilyönti jatkaa.",
                (false, true) => "Going on from the save. The game is paused: ▶ goes on.",
                (false, false) => "Going on from the save. The game is paused: Space goes on.",
            }, seconds: 8);
        }
        else if ((mission is not null && !automated && _saveAtSeconds is null) || args.Contains("--open=orders"))
            _orders.Open(); // every mission starts with its orders, the game paused while they are read

        foreach (var arg in args)
        {
            if (arg == "--demo")
                StartDemo(session);
            else if (arg == "--demo=attack")
                StartAttackDemo(session);
            else if (arg == "--demo=tactic")
                _demoTacticPending = true; // a double click on the first enemy known (seen first), done for the screenshots
            else if (arg == "--reveal")
            {
                _units.RevealAll = true;
                _fog.Visible = false;
            }
            else if (arg.StartsWith("--look=", StringComparison.Ordinal) && arg["--look=".Length..].Split(',') is [var lx, var ly]
                     && int.TryParse(lx, out int lookX) && int.TryParse(ly, out int lookY))
            {
                _camera.CenterOn(Coords.ToPixels(new CellCoord(lookX, lookY).CenterCm)); // metres from the top left
                FollowOn = false; // a shot of that spot: the camera does not go back to the men
            }
            else if (arg.StartsWith("--zoom=", StringComparison.Ordinal)
                     && float.TryParse(arg["--zoom=".Length..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float zoom) && zoom > 0)
            {
                _camera.Zoom = new Vector2(zoom, zoom);
                _camera.CenterOn(_camera.Position); // re-clamp: zoomed far out, a big map is centred in the view
            }
        }

        GD.Print($"[NMF] ready seed={session.Sim.Seed} map={map.Width}x{map.Height} units={session.Sim.Units.Count} content={contentRoot}");
    }

    public override void _Process(double delta)
    {
        if (_session is null)
        {
            TakeScreenshotWhenDue(); // the menu
            return;
        }
        int steps = _session.Update(delta);
        if (_demoRunning)
            UpdateAttackDemo(_session);
        if (_demoTacticPending && _session.Sim.Units.Where(u => u.Side != _session.PlayerSide && !u.IsOutOfAction
                && _session.Knowledge.LevelOf(u.Id) != Nmf.Sim.Vision.ContactLevel.Unknown)
                .OrderByDescending(u => _session.Knowledge.LevelOf(u.Id)).ThenBy(u => u.Id.Value).FirstOrDefault() is { } seenEnemy)
        {
            _demoTacticPending = false;
            _session.Selection.Clear();
            _session.OrderAttack(seenEnemy.Id);
            ShowOutcome(new ClickOutcome(ClickResult.AttackOrdered, seenEnemy.Position));
        }
        if (_openPlanPending && _session.Sim.Units.Where(u => u.Side != _session.PlayerSide && !u.IsOutOfAction
                && _session.Knowledge.LevelOf(u.Id) != Nmf.Sim.Vision.ContactLevel.Unknown)
                .OrderByDescending(u => _session.Knowledge.LevelOf(u.Id)).ThenBy(u => u.Id.Value).FirstOrDefault() is { } previewed)
        {
            _openPlanPending = false; // the preview on the first enemy known, for the screenshots
            _session.Selection.Clear();
            _session.OpenPreview(previewed.Id);
            // --plan-tactic=<id>: that tactic chosen in it.
            if (OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--plan-tactic=", StringComparison.Ordinal)) is { } chosen
                && _session.Preview is { } shown)
                shown.Select(shown.Options.ToList().FindIndex(o => o.Id == chosen["--plan-tactic=".Length..]));
        }
        SyncPlanPreview(_session);
        // Not while paused: that is when the player looks around, and the men stand still.
        if (FollowOn && !_demoFollow && !_session.Clock.Paused && CommandedBox(_session) is { } men)
            _camera.Follow(men, _hud.TopInset, delta);
        DragMap(_session);
        var events = _session.TakeEvents();
        if (_endedByScript is { } ended)
            events = [.. events, ended];
        _endedByScript = null;
        UpdateQueue(_session, events);
        if (_audio is not null)
        {
            var seen = GetViewportRect().Size / _camera.Zoom;
            var listener = new Nmf.Client.Audio.AudioListener(Coords.ToCm(_camera.GetScreenCenterPosition()),
                (long)(seen.Length() / 2 / Coords.PixelsPerCm), _camera.Zoom.X * TouchScale.WorldFactor, _session.Clock.TimeScale);
            _audio.Frame(_session, events, _units.RevealAll, listener, delta);
            _units.SoundMarks.Add(_audio.LastHeard);
            bool paperOpen = _orders.Visible || _mapView.Visible;
            if (paperOpen != _paperOpen)
                _audio.PlayUi("ui.paper");
            _paperOpen = paperOpen;
        }
        _units.Effects.Add(events, id => _session.Sim.FindUnit(id) is { } shooter && _session.IsShownToPlayer(shooter, _units.RevealAll),
            looted => LootText.Describe(looted, id => _weapons.TryGetValue(id, out var w) ? w.NameIn(_session.Language) : id, _session.Language,
                item => _session.Mission?.Items.TryGetValue(item.Id, out var name) == true ? name!.In(_session.Language) : item.Name));
        _units.Effects.AddSignals(events, id => _session.Sim.FindUnit(id) is { } who
            ? new Nmf.Client.Effects.SignalUnit(who.Position, who.Side == _session.PlayerSide && _session.IsShownToPlayer(who, _units.RevealAll),
                _session.IsShownToPlayer(who, _units.RevealAll))
            : null, _session.CardUnits.Where(u => !u.IsOutOfAction).Select(u => u.Position).ToList());
        _units.Effects.UpdateSignals(steps / (double)Nmf.Sim.SimConstants.TicksPerSecond);
        _units.Effects.UpdateSmoke(steps / (double)Nmf.Sim.SimConstants.TicksPerSecond);
        _units.SoundMarks.Update(steps / (double)Nmf.Sim.SimConstants.TicksPerSecond);
        // A mission over: what came of it is shown, and kept for the menu (not for demos and screenshots).
        var result = _session.Mission is not null && events.Any(e => e is Nmf.Sim.Events.MissionEnded) ? MissionResult.From(_session) : null;
        _hud.OnEvents(events, result);
        if (result is not null && !_automated)
            SaveFiles.DeleteAuto(); // over: nothing to go on with
        // The first victory of all is thanked with one word of how the game can be supported.
        string[] mention = result is { Success: true } && Shop.Here && !Shop.Supporter && !LoadProgress().AnyWon ? [SupportText.Mention(_session.Language)] : [];
        if (result is not null && _campaign is { } c && !_campaignRecorded && _session.Tally is { } tally)
        {
            // The campaign takes what the mission left on the platoon (not for demos and screenshots).
            _campaignRecorded = true;
            var outcome = CampaignOutcome.From(_session, tally);
            var reports = c.State.Record(c.Spec, outcome);
            if (!_automated)
            {
                SaveCampaignState(c.State);
                SaveFiles.DeleteOf(c.Spec.Id); // the losses stay: no going back to before them
            }
            bool fi = _session.Language == "fi";
            var lines = CampaignText.Report(reports, _session.Language).ToList();
            if (outcome.Success && CampaignText.Captured(outcome.Captured ?? [], id => _session.Sim.Units.FirstOrDefault(u => u.Weapon?.Id == id)?.Weapon!.NameIn(_session.Language) ?? id, _session.Language) is { } spoils)
                lines.Add(spoils);
            lines.AddRange(mention);
            _hud.ShowReport(c.State.Completed ? fi ? "Kampanja on päättynyt. Joukkue:" : "The campaign is over. The platoon:"
                : fi ? "Joukkue:" : "The platoon:", lines);
        }
        if (result is not null && _session.Mission?.Debug != true) // a testbed leaves no record
        {
            var progress = LoadProgress();
            progress.Record(_session.Mission!.Id, result, DateTime.Now);
            if (_campaign is null)
                ShowShare(_session, result, progress, mention);
            if (!_automated)
                SaveProgress(progress);
        }
        UpdateTouch(_session);
        _hud.Tick(delta);
        _units.Effects.Update(_heldAt is null ? delta : 0);
        var ownPixels = new System.Collections.Generic.List<Vector2>();
        foreach (var unit in _session.Sim.Units)
        {
            if (!_session.IsShownToPlayer(unit, _units.RevealAll))
                continue;
            var (x, y) = _session.InterpolatedPositionCm(unit);
            ownPixels.Add(Coords.ToPixels(x, y));
        }
        var view = GetViewportRect().Size;
        _camera.MinZoom = ViewScale.MinZoomToFit(view.X, view.Y, _camera.WorldSize.X, _camera.WorldSize.Y);
        if (_session.TakeUncovered() is { Count: > 0 } uncovered)
        {
            _ground.Repaint(_session.PlayerMap, uncovered);
            _decorations.Fell(uncovered);
        }
        bool decorations = ViewScale.ShowsDecorations(_camera.Zoom.X * TouchScale.WorldFactor);
        _decorations.LowLayer.Visible = decorations;
        _decorations.CanopyLayer.Visible = decorations;
        if (decorations)
            _decorations.UpdateCanopyFade(ownPixels, (float)delta);
        _units.DragRect = _dragStart is { } start && _leftDrag.Kind == LeftDragKind.Box ? new Rect2(start, GetGlobalMousePosition() - start).Abs() : null;
        _units.Animate();
        _units.HoverCm = Coords.ToCm(GetGlobalMousePosition());
        if (_touch is null) // a finger points at nothing until it touches
        {
            UpdateHoverTip(delta);
            UpdateCursor(delta);
        }
        UpdateGuide(_session, events, delta);
        _units.Zoom = _camera.Zoom.X;
        _units.PickRadiusCm = PickRadiusCm();
        _units.QueueRedraw();
        _fog.Refresh();
        _hud.Refresh();

        TakeScreenshotWhenDue();
        if (_saveAtSeconds is { } at && _session.GameTime.TotalSeconds >= at)
        {
            _saveAtSeconds = null;
            GD.Print($"[NMF] saved: {SaveGame(_session)} at tick {_session.Sim.Tick}, hash {StateHash.Compute(_session.Sim):x}");
            GetTree().Quit();
        }
    }

    private void TakeScreenshotWhenDue()
    {
        ++_frame;
        if (_heldAt is { } held)
        {
            _camera.CenterOn(held);
            _camera.ForceUpdateScroll();
        }
        bool due = _screenshotAtSeconds is { } at ? _session is not null && _session.GameTime.TotalSeconds >= at : _frame == _screenshotFrame;
        // --screenshot-on=Explosion|MuzzleFlash|…: the first moment one is on the screen (after --screenshot-at, if given); the camera goes there.
        if (_screenshotOn is { } kind && _session is not null)
        {
            var seen = due || (_screenshotAtSeconds is null && _frame > 5) ? _units.Effects.Active.FirstOrDefault(e => e.Kind == kind && e.Progress > 0.12) : null;
            due = false;
            if (seen is not null)
            {
                // Hold everything as it is for the frames it takes to be drawn.
                _heldAt = Coords.ToPixels(seen.From);
                _screenshotOn = null;
                _screenshotAtSeconds = null;
                _screenshotFrame = _frame + 3;
                _session.Clock.Paused = true;
            }
        }
        if (_screenshotPath is not null && due)
        {
            // Draw this very frame first: a window hidden behind others is not redrawn, and its last picture may be
            // minutes old.
            RenderingServer.ForceDraw(swapBuffers: false);
            GetViewport().GetTexture().GetImage().SavePng(_screenshotPath);
            GD.Print($"[NMF] screenshot saved to {_screenshotPath} at {_session?.GameTime.TotalSeconds:F1} s");
            _screenshotPath = null;
            GetTree().Quit();
        }
    }

    private readonly GuideFade _guideFade = new();
    private Nmf.Sim.Mission.LessonSpec? _lesson;
    private double _lessonWait;
    private bool _lessonsSkipped;
    private readonly System.Collections.Generic.HashSet<Nmf.Sim.Mission.LessonSpec> _placesShown = [];
    private int _ordersSeen;
    private const int GuideNearCm = 6000;

    /// <summary>
    /// The arrow to the next objective, with its name and how far it is from the platoon — out of the way while the
    /// men move or fight or once they are near it, back when all has been quiet a while.
    /// </summary>
    private void UpdateGuide(GameSession session, System.Collections.Generic.IReadOnlyList<Nmf.Sim.Events.SimEvent> events, double delta)
    {
        // The tip is looked up a few times a second: it goes through the orders given.
        if ((_lessonWait -= delta) <= 0)
        {
            _lessonWait = 0.15;
            var lesson = _lessonsSkipped ? null : Lessons.Current(session);
            // A new tip about a place: the men and the place come into sight together, once.
            if (lesson is not null && lesson != _lesson && !_placesShown.Contains(lesson) && (lesson.At is null || lesson.At != _lesson?.At)
                && Lessons.Place(session, lesson) is { } there && Lessons.MenAt(session, lesson) is { } menAt)
            {
                _placesShown.Add(lesson); // a tip that comes back leaves the view as the player has it
                _camera.Show(Coords.ToPixels(menAt), Coords.ToPixels(there), TouchScale.On ? 180 : 150, TouchScale.On ? 125 : _camera.BottomOverscroll);
            }
            _lesson = lesson;
            _hud.ShowLesson(_lesson is { } tip ? Lessons.Text(tip, TouchScale.On, session.Language) : null, Lessons.SquadToSelect(session, _lesson));
        }
        var target = _overlayPause?.AnyOpen == true ? null : ObjectiveGuide.Next(session, _lesson);
        var log = session.Sim.OrderLog;
        bool ordered = false;
        for (int i = _ordersSeen; i < log.Count; i++)
            ordered |= log[i].Issuer == session.PlayerSide;
        _ordersSeen = log.Count;
        var own = session.CardUnits.Where(u => !u.IsOutOfAction).ToList();
        bool activity = ordered || own.Any(u => u.MoveTarget is not null)
                        || events.Any(e => e is Nmf.Sim.Events.ShotFired or Nmf.Sim.Events.GrenadeExploded or Nmf.Sim.Events.ShellExploded or Nmf.Sim.Events.UnitWounded);
        bool near = target is { } t0 && own.Any(u => t0.Zone is { } z
            ? u.Position.X >= z.Min.X - GuideNearCm / 2 && u.Position.X <= z.Max.X + GuideNearCm / 2 && u.Position.Y >= z.Min.Y - GuideNearCm / 2 && u.Position.Y <= z.Max.Y + GuideNearCm / 2
            : (u.Position - t0.At).LengthSquared <= (long)GuideNearCm * GuideNearCm);
        _guideFade.Update(delta, activity, near);
        float alpha = Lessons.Place(session, _lesson) is null ? (float)_guideFade.Alpha : 1; // a tip that says "here" shows where
        _units.GuideAlpha = alpha;
        _hud.GuideAlpha = alpha;
        _units.GuideZone = target?.Zone;
        _units.GuideLabel = target?.Label ?? "";
        if (target is not { } t)
        {
            _hud.ShowGuide(null, "");
            return;
        }
        var men = session.CardUnits.Where(u => !u.IsOutOfAction).ToList();
        string distance = "";
        if (men.Count > 0)
        {
            var centre = new Vec2((int)men.Average(u => u.Position.X), (int)men.Average(u => u.Position.Y));
            distance = $"  {(t.At - centre).Length / 100} m";
        }
        var screen = GetViewport().GetCanvasTransform() * Coords.ToPixels(t.At);
        _hud.ShowGuide(new Vector2(Mathf.Round(screen.X), Mathf.Round(screen.Y)), t.Label + distance);
    }

    private const double HoverDelaySeconds = 0.35;
    private UnitId? _hoverId;
    private double _hoverSeconds;
    private bool _mouseInWindow = true;
    private bool _focused = true;

    /// <summary>How far from a man a click or the pointer still picks him: far out a man is a dot, so the reach grows.</summary>
    private int PickRadiusCm() => Math.Max(GameSession.ClickRadiusCm, (int)(14f / _camera.Zoom.X / Coords.PixelsPerCm));

    public override void _Notification(int what)
    {
        if (what == (int)NotificationWMMouseExit)
            _mouseInWindow = false;
        else if (what == (int)NotificationWMMouseEnter)
            _mouseInWindow = true;
        else if (what == (int)NotificationApplicationFocusOut)
            _focused = false;
        else if (what == (int)NotificationApplicationFocusIn)
            _focused = true;
        else if (what == (int)NotificationApplicationPaused)
        {
            if (TouchScale.On && !_automated)
                SaveSettings(Settings); // the settings page may be open, and nobody comes back to close it
            LeftTheScreen();
        }
    }

    private Vector2 _cursorAt;
    private double _cursorStill;
    private const double CursorHintDelaySeconds = 0.3;

    /// <summary>The cursor's shape and note say what a click and a double click would do (spec 2026-10-10-controls-design §2).</summary>
    private void UpdateCursor(double delta)
    {
        if (_session is null)
            return;
        var mouse = GetViewport().GetMousePosition();
        _cursorStill = mouse == _cursorAt ? _cursorStill + delta : 0;
        _cursorAt = mouse;
        if (_session.Preview is { } plan)
        {
            // Over the plan: a hand on what can be dragged, nothing else to click.
            bool overMap = _mouseInWindow && _focused && GetViewport().GuiGetHoveredControl() is null;
            var at = Coords.ToCm(GetGlobalMousePosition());
            _units.PlanHot = overMap && _planDrag is null ? plan.HandleAt(at, PlanPickRadiusCm()) : null;
            bool onWay = overMap && _units.PlanHot is null && plan.ViaSlotAt(at, PlanPickRadiusCm()) is not null;
            Input.SetDefaultCursorShape(_planDrag is not null || _leftDrag.Kind == LeftDragKind.Pan ? Input.CursorShape.Drag
                : _units.PlanHot is not null || onWay ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
            _hud.ShowCursorHint(null, mouse);
            return;
        }
        _units.PlanHot = null;
        bool pointing = _mouseInWindow && _focused && _overlayPause?.AnyOpen != true && !_hud.HelpVisible && _dragStart is null
                        && GetViewport().GuiGetHoveredControl() is null;
        if (!pointing)
        {
            Input.SetDefaultCursorShape(_leftDrag.Kind == LeftDragKind.Pan ? Input.CursorShape.Drag : Input.CursorShape.Arrow);
            _hud.ShowCursorHint(null, mouse);
            return;
        }
        var mods = new Modifiers(Input.IsKeyPressed(Key.Shift), Input.IsKeyPressed(Key.Alt),
            Input.IsKeyPressed(Key.Ctrl) || Input.IsKeyPressed(Key.Meta), Input.IsKeyPressed(Key.E));
        var preview = ClickPreview.Describe(_session, Coords.ToCm(GetGlobalMousePosition()), mods, PickRadiusCm(), _session.Language);
        Input.SetDefaultCursorShape(preview.Cursor switch
        {
            CursorKind.Move => Input.CursorShape.Move,
            CursorKind.Cross => Input.CursorShape.Cross,
            CursorKind.Select => Input.CursorShape.PointingHand,
            CursorKind.Search => Input.CursorShape.Help,
            _ => Input.CursorShape.Arrow,
        });
        string? hint = Settings.CursorHints && _cursorStill >= CursorHintDelaySeconds && preview.Click.Length > 0
            ? preview.Double is { } twice ? $"{preview.Click} · {(_session.Language == "fi" ? "tupla" : "double")}: {twice}" : preview.Click
            : null;
        _hud.ShowCursorHint(hint, mouse);
    }

    /// <summary>
    /// Held on a seen enemy (alive or fallen), or on a heard "?" or a last-seen mark, for a moment, the cursor shows what
    /// our men can tell about him.
    /// </summary>
    private void UpdateHoverTip(double delta)
    {
        Nmf.Sim.Units.Unit? under = null;
        Nmf.Sim.Vision.Contact? mark = null;
        bool buttonHeld = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsMouseButtonPressed(MouseButton.Middle)
                          || Input.IsMouseButtonPressed(MouseButton.Right);
        bool pointing = _mouseInWindow && _focused && !buttonHeld && _overlayPause?.AnyOpen != true && !_hud.HelpVisible
                        && _dragStart is null && GetViewport().GuiGetHoveredControl() is null;
        _units.HoverActive = pointing;
        if (pointing)
        {
            var point = Coords.ToCm(GetGlobalMousePosition());
            int radius = PickRadiusCm();
            under = _session!.InspectAt(point, radius);
            if (under is null)
                mark = _session.ContactAt(point, radius); // a seen man goes before a mark
            // Stay with the man already pointed at while he is still in reach, so two men close together don't flicker.
        }
        var pointed = under?.Id ?? mark?.Target;
        if (pointed != _hoverId)
        {
            // Between two men close together the tip follows the nearer (the one the ring marks and a click picks)
            // without starting its delay over, so it does not flicker.
            bool stillPointing = under is not null && _hoverId is { } held && _session!.Sim.FindUnit(held) is { } previous
                                 && _session.IsShownToPlayer(previous, false)
                                 && (previous.Position - Coords.ToCm(GetGlobalMousePosition())).LengthSquared <= (long)PickRadiusCm() * PickRadiusCm();
            _hoverId = pointed;
            if (!stillPointing)
                _hoverSeconds = 0;
        }
        else
        {
            _hoverSeconds += delta;
        }
        string? text = _hoverSeconds < HoverDelaySeconds ? null
            : DescribeEnemy(under, mark);
        _hud.ShowTip(text, GetViewport().GetMousePosition());
    }

    /// <summary>What our men can tell about an enemy they see, or about a mark on the ground.</summary>
    private string? DescribeEnemy(Nmf.Sim.Units.Unit? seen, Nmf.Sim.Vision.Contact? mark)
    {
        var session = _session!;
        if (seen is not null)
            return string.Join("\n", EnemyInfo.Describe(seen, session.OwnUnits, session.Language, session.Fog.IsVisible(seen.Position), session.Sim));
        return mark is not null && ContactInfo.Describe(mark, session.OwnUnits, session.Sim.Tick, session.Language) is { Count: > 0 } lines
            ? string.Join("\n", lines) : null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session is null)
            return;
        if (_touch is not null && @event is InputEventMouse)
            return; // the engine's own copy of a touch (or with --touch the mouse that is the finger): TouchInput has it
        if (_session.Preview is { } preview && HandlePlanInput(_session, preview, @event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                HandleLeftClick(_session, click);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                OpenContextMenu(_session);
                break;
            case InputEventKey { Pressed: true, Echo: false } key:
                // Digits and the Z/X/C row by where the key sits, so other keyboard layouts work too; with Ctrl/Cmd they
                // are the system's (undo, cut, copy), not stance orders.
                var code = key.PhysicalKeycode is (>= Key.Key0 and <= Key.Key9) or Key.Z or Key.X or Key.C ? key.PhysicalKeycode : key.Keycode;
                if ((key.CtrlPressed || key.MetaPressed) && code is Key.Z or Key.X or Key.C)
                    break;
                HandleKey(_session, code);
                break;
        }
    }

    /// <summary>A preview handle being dragged, or a new point of the way (Handle null, in the slot).</summary>
    private (PlanHandle? Handle, int Slot)? _planDrag;
    private AttackPreview? _shownPreview;
    private ulong _previewOpenedMs;
    private Vec2? _planDragFrom;

    /// <summary>Handles are picked a little more generously than men: they are what the player came to move.</summary>
    private int PlanPickRadiusCm() => PickRadiusCm() * 3 / 2;

    /// <summary>The preview opened or closed (by a click, the menu, a key): the war waits, the panel shows it.</summary>
    private void SyncPlanPreview(GameSession session)
    {
        if (ReferenceEquals(session.Preview, _shownPreview))
            return;
        if (_shownPreview is null)
            _overlayPause?.Opened("plan");
        else if (session.Preview is null)
            _overlayPause?.Closed("plan");
        _shownPreview = session.Preview;
        _previewOpenedMs = Time.GetTicksMsec();
        // The opening double click's release went to the plan: nothing of it may linger for the next click on the map.
        _dragStart = null;
        _leftDrag.Cancel();
        _ignoreNextRelease = false;
        if (session.Preview is { } opened)
            LookAtPlan(session, opened);
        _planDrag = null;
        _units.PlanDrag = null;
        _hud.ShowPlanPanel(session.Preview);
    }

    /// <summary>The whole plan in view: the men, the target, the fire base, the way; zoomed out if need be, never in.</summary>
    private void LookAtPlan(GameSession session, AttackPreview preview)
    {
        var points = preview.Men.Select(session.Sim.FindUnit).Where(u => u is { IsOutOfAction: false }).Select(u => u!.Position).ToList();
        if (Nmf.Sim.Tactics.TacticPlanner.AimOf(session.Sim, session.PlayerSide, preview.Target) is { } aim)
            points.Add(aim);
        if (preview.Plan is { } plan)
        {
            points.AddRange(plan.FireTeam.Select(p => p.At));
            points.AddRange(plan.FormUp.Select(p => p.At));
            points.AddRange(plan.Route);
        }
        if (points.Count == 0)
            return;
        var pixels = points.Select(Coords.ToPixels).ToList();
        var min = pixels.Aggregate((a, b) => new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)));
        var max = pixels.Aggregate((a, b) => new Vector2(Mathf.Max(a.X, b.X), Mathf.Max(a.Y, b.Y)));
        // Between the panel above and the cards below.
        var view = GetViewportRect().Size;
        var room = _hud.PlanRoom(view);
        var size = (max - min) + new Vector2(80, 80);
        float fit = Mathf.Min(room.Size.X / Mathf.Max(size.X, 1), room.Size.Y / Mathf.Max(size.Y, 1));
        float zoom = Mathf.Clamp(Mathf.Min(fit, _camera.Zoom.X), _camera.MinZoom, _camera.Zoom.X);
        _camera.Zoom = new Vector2(zoom, zoom);
        _camera.CenterOn((min + max) / 2 - (room.GetCenter() - view / 2) / zoom);
    }

    private void ConfirmPlan(GameSession session)
    {
        var men = session.Preview?.Men ?? [];
        var target = session.Preview?.Target;
        bool started = session.ConfirmPreview();
        if (!started)
        {
            _hud.ShowToast(session.Language == "fi" ? "Hyökkäys ei alkanut: kohde on poissa." : "The attack did not start: the target is gone.");
            return;
        }
        if (session.LastPlan is { } plan && session.Tactics.FirstOrDefault(t => t.Id == plan.TacticId) is { } tactic)
            _hud.ShowToast(Nmf.Client.Mission.Alerts.PlanSummary(plan, tactic, session.Language));
        var at = target is { } id && Nmf.Sim.Tactics.TacticPlanner.AimOf(session.Sim, session.PlayerSide, id) is { } aim ? aim : (Vec2?)null;
        if (at is { } point)
            _units.Effects.AddMarker(EffectKind.FireMarker, point);
        FlashOrder(men, at, OrderFlashKind.Fire);
    }

    /// <summary>
    /// While the attack is shown before it starts, the mouse and keys work on it (spec 2026-10-10-plan-preview-design §2–3):
    /// drag the handles or the way, right click removes a point, double click on the target or Enter starts, 1–4 choose,
    /// R resets, Esc cancels. Returns whether the event was the plan's (everything but the camera and help keys is).
    /// </summary>
    private bool HandlePlanInput(GameSession session, AttackPreview preview, InputEvent @event)
    {
        var at = Coords.ToCm(GetGlobalMousePosition());
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true }:
                _planDrag = null;
                _units.PlanDrag = null;
                if (session.Resolve(at, PickRadiusCm(), doubleClick: true) is { } target
                    && (target.Unit?.Id ?? target.Contact?.Target) == preview.Target)
                    ConfirmPlan(session);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                if (preview.HandleAt(at, PlanPickRadiusCm()) is { } handle)
                    _planDrag = (handle, 0);
                else if (preview.ViaSlotAt(at, PlanPickRadiusCm()) is { } slot)
                    _planDrag = (null, slot);
                else
                    PressLeft(ClickTargetKind.Ground, false); // nothing of the plan here: the map moves
                _planDragFrom = at;
                _units.PlanDrag = _planDrag is { } d ? (d.Handle, at) : null;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                _leftDrag.Cancel();
                if (_planDrag is { } drag)
                {
                    _planDrag = null;
                    _units.PlanDrag = null;
                    if (drag.Handle is { } moved)
                    {
                        if ((moved.At - at).LengthSquared > 100L * 100)
                            preview.Drag(moved, at);
                    }
                    else if (_planDragFrom is { } from && (from - at).LengthSquared > 100L * 100)
                    {
                        preview.AddVia(at, drag.Slot); // dragged off the way: a new point (a mere click on it adds none)
                    }
                    _hud.ShowPlanPanel(preview);
                }
                return true;
            case InputEventMouseMotion when _planDrag is { } dragging:
                _units.PlanDrag = (dragging.Handle, at);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                if (preview.HandleAt(at, PlanPickRadiusCm()) is { Kind: PlanHandleKind.Via } via)
                {
                    preview.RemoveVia(via.Index);
                    _hud.ShowPlanPanel(preview);
                }
                return true;
            case InputEventKey { Pressed: true, Echo: false } key:
                var code = key.PhysicalKeycode is >= Key.Key1 and <= Key.Key9 ? key.PhysicalKeycode : key.Keycode;
                switch (code)
                {
                    case >= Key.Key1 and <= Key.Key9 or >= Key.Kp1 and <= Key.Kp9:
                        int index = code >= Key.Kp1 ? (int)(code - Key.Kp1) : (int)(code - Key.Key1);
                        if (preview.Select(index))
                            _hud.ShowPlanPanel(preview);
                        return true;
                    case Key.Enter or Key.KpEnter:
                        if (Time.GetTicksMsec() - _previewOpenedMs >= 300)
                            ConfirmPlan(session); // not the key that was still down when it opened
                        return true;
                    case Key.R:
                        preview.Reset();
                        _hud.ShowPlanPanel(preview);
                        return true;
                    case Key.Escape:
                        session.ClosePreview();
                        return true;
                    case Key.F1 or Key.F11 or Key.Plus or Key.Equal or Key.KpAdd or Key.Minus or Key.KpSubtract:
                        return false;
                    default:
                        return true;
                }
        }
        return false;
    }

    /// <summary>
    /// Moves the map with the hand that took hold of it (<see cref="LeftDrag"/>). Read every frame, not from the events:
    /// over the cards and buttons those go to them, and the map would stop there.
    /// </summary>
    private void DragMap(GameSession session)
    {
        if (_leftDrag.Kind == LeftDragKind.None)
            return;
        if (!Input.IsMouseButtonPressed(MouseButton.Left))
        {
            _leftDrag.Cancel(); // let go over a card or a button: the map never heard of it
            _dragStart = null;
            return;
        }
        var mouse = GetViewport().GetMousePosition();
        var (x, y) = _leftDrag.Move(mouse.X, mouse.Y);
        if (_leftDrag.Kind != LeftDragKind.Pan)
            return;
        LetGoOfMen(session);
        _camera.Drag(new Vector2(x, y));
    }

    private void PressLeft(ClickTargetKind target, bool shift)
    {
        var mouse = GetViewport().GetMousePosition();
        _leftDrag.Press(mouse.X, mouse.Y, target, shift);
    }

    /// <summary>
    /// A click acts on release (so a drag can move the map or select in a box); the second press of a double click acts at once
    /// and upgrades the first click's order (walk → run, one man → the squad).
    /// </summary>
    private void HandleLeftClick(GameSession session, InputEventMouseButton click)
    {
        if (click.Pressed)
        {
            if (click.DoubleClick)
            {
                ShowOutcome(session.HandleLeftClick(Coords.ToCm(GetGlobalMousePosition()), true, click.ShiftPressed, click.AltPressed, PickRadiusCm(),
                    click.CtrlPressed || click.MetaPressed, Input.IsKeyPressed(Key.E)));
                _dragStart = null;
                _leftDrag.Cancel();
                _ignoreNextRelease = true;
                return;
            }
            _dragStart = GetGlobalMousePosition();
            PressLeft(session.Resolve(Coords.ToCm(_dragStart.Value), PickRadiusCm(), doubleClick: false).Kind, click.ShiftPressed);
            return;
        }
        if (_ignoreNextRelease)
        {
            _ignoreNextRelease = false;
            return;
        }
        var mouse = GetViewport().GetMousePosition();
        var kind = _leftDrag.Release(mouse.X, mouse.Y);
        if (_dragStart is not { } start)
            return;
        var end = GetGlobalMousePosition();
        _dragStart = null;
        if (kind == LeftDragKind.Click)
            ShowOutcome(session.HandleLeftClick(Coords.ToCm(end), false, click.ShiftPressed, click.AltPressed, PickRadiusCm(),
                click.CtrlPressed || click.MetaPressed, Input.IsKeyPressed(Key.E)));
        else if (kind == LeftDragKind.Box)
            session.Selection.SelectInBox(session.Sim.Units.Where(u => !u.IsOutOfAction && !u.Stranded), session.PlayerSide, Coords.ToCm(start), Coords.ToCm(end), click.ShiftPressed);
    }

    private System.Collections.Generic.IReadOnlyDictionary<string, Nmf.Sim.Combat.WeaponDef> _weapons = new System.Collections.Generic.Dictionary<string, Nmf.Sim.Combat.WeaponDef>();

    /// <summary>What to start after a scene reload (a mission chosen in the menu, or tried again); survives the reload.</summary>
    private static Launch? _launch;

    /// <summary>A mission to start.</summary>
    /// <param name="Seed">The battle was chosen (the day's, a friend's challenge): trying again is the same one. Null: a new one is drawn.</param>
    internal sealed record Launch(string Mission, string Language, string? Campaign = null, ulong? Seed = null);
    /// <summary>The campaign view to show after a scene reload (a campaign id), with why its mission could not start.</summary>
    private static string? _toCampaign, _campaignError;
    /// <summary>The campaign this mission is played in, and whether its end has been taken into it already.</summary>
    private (CampaignSpec Spec, CampaignState State)? _campaign;
    private bool _campaignRecorded;
    /// <summary>Back to the menu even if the command line named a mission.</summary>
    private static bool _backToMenu;
    private string _contentRoot = "";

    private static string ProgressPath => ProjectSettings.GlobalizePath("user://progress.json");
    private static bool _windowSetUp;
    /// <summary>Why the last chosen mission could not start, shown in the menu.</summary>
    private static string? _menuError;

    /// <summary>A mission chosen in the menu that cannot start goes back to the menu with the reason; otherwise the game quits.</summary>
    private void Fail(string message)
    {
        GD.PushError($"[NMF] {message}");
        if (_launch is null)
        {
            GetTree().Quit(1);
            return;
        }
        _menuError = message;
        Callable.From(() => Relaunch(null)).CallDeferred();
    }

    /// <summary>The command line; after a relaunch from the menu only the window and language options still apply.</summary>
    private static string[] Args() =>
        LaunchArgs.Effective(OS.GetCmdlineUserArgs(), _launch is null || _launchFromCommandLine ? LaunchSource.CommandLine : LaunchSource.InGame);

    /// <summary>The mission in <see cref="_launch"/> came from the command line (<c>--campaign-play</c>), not from the game.</summary>
    private static bool _launchFromCommandLine;

    private void ParseScreenshotArgs(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith("--screenshot=", StringComparison.Ordinal))
                _screenshotPath = arg["--screenshot=".Length..];
            else if (arg.StartsWith("--screenshot-frame=", StringComparison.Ordinal) && int.TryParse(arg["--screenshot-frame=".Length..], out int frame) && frame > 0)
                _screenshotFrame = frame;
            else if (arg.StartsWith("--screenshot-at=", StringComparison.Ordinal)
                     && double.TryParse(arg["--screenshot-at=".Length..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double seconds) && seconds >= 0)
                _screenshotAtSeconds = seconds;
            else if (arg.StartsWith("--screenshot-on=", StringComparison.Ordinal) && Enum.TryParse<EffectKind>(arg["--screenshot-on=".Length..], true, out var kind))
                _screenshotOn = kind;
            else if (arg.StartsWith("--save-at=", StringComparison.Ordinal)
                     && double.TryParse(arg["--save-at=".Length..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double saveAt) && saveAt >= 0)
                _saveAtSeconds = saveAt;
        }
    }

    /// <summary>For checks: save at this many game seconds and quit (<c>--save-at=</c>).</summary>
    private double? _saveAtSeconds;

    private static MissionProgress LoadProgress()
    {
        try
        {
            return File.Exists(ProgressPath) ? MissionProgress.FromJson(File.ReadAllText(ProgressPath)) : new MissionProgress();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] progress not read: {ex.Message}");
            return new MissionProgress();
        }
    }

    private static void SaveProgress(MissionProgress progress)
    {
        try
        {
            // Written aside and moved into place, so a crash mid-write cannot lose what was kept before.
            string temporary = ProgressPath + ".tmp";
            File.WriteAllText(temporary, progress.ToJson());
            File.Move(temporary, ProgressPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] progress not saved: {ex.Message}");
        }
    }

    /// <summary>The menu opens unless a mission was chosen, or the command line asks for a mission, a map, a demo or a screenshot.</summary>
    private static bool ShowsMenu()
    {
        if (_launch is not null)
            return false;
        if (CampaignToShow() is not null)
            return true;
        if (_backToMenu || OS.GetCmdlineUserArgs().Contains("--menu"))
            return true;
        return !OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--mission=", StringComparison.Ordinal) || a.StartsWith("--map=", StringComparison.Ordinal)
                                                  || a.StartsWith("--demo", StringComparison.Ordinal) || a.StartsWith("--screenshot", StringComparison.Ordinal)
                                                  || a.StartsWith("--open=", StringComparison.Ordinal));
    }

    /// <summary>The campaign view to open: one chosen in the menu or returned to, or <c>--campaign[=id]</c> on the command line.</summary>
    private static string? CampaignToShow()
    {
        if (_launch is not null)
            return null;
        if (_toCampaign is not null)
            return _toCampaign;
        if (_backToMenu)
            return null;
        return OS.GetCmdlineUserArgs().Where(a => a == "--campaign" || a.StartsWith("--campaign=", StringComparison.Ordinal))
            .Select(a => a.Length > "--campaign=".Length ? a["--campaign=".Length..] : "jatkosota").FirstOrDefault();
    }

    /// <summary>To the campaign view by reloading the scene; <paramref name="error"/>: why its mission could not start.</summary>
    private void ShowCampaignScreen(string campaignId, string? error = null)
    {
        _launch = null;
        _launchFromCommandLine = false;
        _backToMenu = false;
        _toCampaign = campaignId;
        _campaignError = error;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>The campaign's next mission, its slots filled from campaign.json as it is now.</summary>
    private void LaunchCampaign(string campaignId)
    {
        string language = Language();
        try
        {
            var spec = CampaignLoader.Load(Path.Combine(_contentRoot, "core", "campaigns", campaignId));
            var state = LoadCampaignState(spec);
            if (state.Completed || !CampaignMission.CanPlay(state))
            {
                ShowCampaignScreen(campaignId);
                return;
            }
            Relaunch(new Launch(spec.Chapters[state.Chapter].Mission, language, campaignId));
        }
        catch (ContentLoadException ex)
        {
            _menuError = ex.Message;
            Relaunch(null);
        }
    }

    private void ShowCampaign(string contentRoot, string campaignId)
    {
        ParseScreenshotArgs(OS.GetCmdlineUserArgs());
        string language = Language();
        CampaignSpec spec;
        try
        {
            spec = CampaignLoader.Load(Path.Combine(contentRoot, "core", "campaigns", campaignId));
        }
        catch (ContentLoadException ex)
        {
            _toCampaign = null;
            _menuError = ex.Message;
            ShowMenu(contentRoot);
            return;
        }
        var state = LoadCampaignState(spec);
        string? error = _campaignError;
        _campaignError = null;
        var missions = MissionLoader.LoadAll(Path.Combine(contentRoot, "core", "missions"));
        var next = missions.FirstOrDefault(m => m.Id == spec.Chapters[state.Chapter].Mission);
        if (next?.Error is { } broken)
            error = broken;
        System.Collections.Generic.IReadOnlyDictionary<string, Nmf.Sim.Combat.WeaponDef> weapons;
        try
        {
            weapons = WeaponLoader.LoadDirectory(Path.Combine(contentRoot, "core", "weapons"));
        }
        catch (Exception ex) when (ex is IOException or FormatException or ContentLoadException)
        {
            weapons = new System.Collections.Generic.Dictionary<string, Nmf.Sim.Combat.WeaponDef>();
            error ??= ex.Message;
        }
        AddChild(new CampaignView
        {
            Spec = spec,
            State = state,
            Mission = next?.Spec,
            MissionTitle = id => missions.FirstOrDefault(m => m.Id == id)?.Spec?.Title,
            WeaponName = id => weapons.TryGetValue(id, out var weapon) ? weapon.NameIn(language) : id,
            Language = language,
            Error = error,
            StartPressed = () => LaunchCampaign(campaignId),
            RestartPressed = () =>
            {
                SaveCampaignState(CampaignState.New(spec));
                SaveFiles.DeleteOf(campaignId);
                ShowCampaignScreen(campaignId);
            },
            BackPressed = () =>
            {
                _openMissions = true;
                Relaunch(null);
            },
            Changed = () => SaveCampaignState(state),
            SpecialisePressed = (name, specialty) =>
            {
                if (state.Specialise(name, specialty))
                    SaveCampaignState(state);
                ShowCampaignScreen(campaignId);
            },
        });
        StartTouchScript(null, OS.GetCmdlineUserArgs());
        GD.Print($"[NMF] campaign {campaignId}, chapter {state.Chapter + 1}{(state.Completed ? " (over)" : "")}");
    }

    /// <summary>Each campaign with what is saved of it (null: not started).</summary>
    private static System.Collections.Generic.IReadOnlyList<(CampaignSpec Spec, CampaignState? Saved)> LoadCampaigns(string contentRoot)
    {
        try
        {
            return CampaignLoader.LoadAll(Path.Combine(contentRoot, "core", "campaigns"))
                .Select(spec => (spec, File.Exists(CampaignPath(spec.Id)) ? LoadCampaignState(spec) : null)).ToList();
        }
        catch (ContentLoadException ex)
        {
            _menuError ??= ex.Message;
            return [];
        }
    }

    /// <summary>One file per campaign, so a second campaign does not overwrite the first.</summary>
    private static string CampaignPath(string campaignId) => ProjectSettings.GlobalizePath($"user://campaign-{campaignId}.json");

    private static CampaignState LoadCampaignState(CampaignSpec spec)
    {
        try
        {
            string path = CampaignPath(spec.Id);
            return CampaignState.Load(File.Exists(path) ? File.ReadAllText(path) : null, spec);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] campaign not read: {ex.Message}");
            return CampaignState.New(spec);
        }
    }

    private static void SaveCampaignState(CampaignState state)
    {
        try
        {
            // Written aside and moved into place, so a crash mid-write cannot lose the platoon.
            string path = CampaignPath(state.Campaign);
            File.WriteAllText(path + ".tmp", state.ToJson());
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] campaign not saved: {ex.Message}");
        }
    }

    /// <summary>Start a mission afresh (or go to the menu with none) by reloading the scene.</summary>
    private void Relaunch(Launch? launch)
    {
        if (launch is not null && (_resume is null || SaveFiles.LoadAuto()?.SavedAt != _resume.SavedAt))
            SaveFiles.DeleteAuto(); // another mission, or the same afresh
        _launch = launch;
        _launchFromCommandLine = false;
        _backToMenu = launch is null;
        _toCampaign = null;
        if (launch is { } l)
            _menuLanguage = l.Language;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>The same mission again from the start (a bare map: the same map).</summary>
    private void Retry()
    {
        // In a campaign: before the end, the same mission afresh from campaign.json (nothing was taken into it);
        // after it, back to the campaign, which has moved on or plays the chapter again.
        if (_campaign is { } c)
        {
            if (_campaignRecorded)
                ShowCampaignScreen(c.Spec.Id);
            else
                LaunchCampaign(c.Spec.Id);
        }
        else if (_session?.Mission is { } mission)
            Relaunch(new Launch(mission.Id, _session.Language, Seed: _launch?.Seed));
        else
        {
            _backToMenu = false;
            GetTree().ReloadCurrentScene();
        }
    }

    private bool _automated;
    private AudioView? _audio;
    private bool _paperOpen;

    /// <summary>The mission to play: <c>--mission=id</c>; by default Iskuosasto, unless a bare <c>--map=</c> is asked for.</summary>
    private static string? MissionId()
    {
        if (_launch is { } launch)
            return launch.Mission;
        string? id = "iskuosasto";
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--mission=", StringComparison.Ordinal))
                return arg["--mission=".Length..];
            if (arg.StartsWith("--map=", StringComparison.Ordinal))
                id = null;
        }
        return id;
    }

    /// <summary>
    /// Mission texts: the language chosen in the menu, else <c>--lang=</c>, else the settings, else the system's (Finnish
    /// or English).
    /// </summary>
    private static string Language() =>
        _launch?.Language ?? _menuLanguage
        ?? OS.GetCmdlineUserArgs().Where(a => a.StartsWith("--lang=", StringComparison.Ordinal)).Select(a => a["--lang=".Length..] == "fi" ? "fi" : "en").FirstOrDefault()
        ?? Settings.Language
        ?? (OS.GetLocaleLanguage() == "fi" ? "fi" : "en");

    /// <summary>The player's settings (spec 2026-10-10-settings-hints-design §3), read once at start.</summary>
    private static GameSettings Settings { get; set; } = new();

    private static bool MuteArg => OS.GetCmdlineUserArgs().Contains("--mute");

    private static bool Automated => OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--demo", StringComparison.Ordinal) || a.StartsWith("--screenshot", StringComparison.Ordinal));

    private static string SettingsPath => ProjectSettings.GlobalizePath("user://settings.json");

    private static GameSettings LoadSettings()
    {
        try
        {
            return File.Exists(SettingsPath) ? GameSettings.FromJson(File.ReadAllText(SettingsPath)) : new GameSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] settings not read: {ex.Message}");
            return new GameSettings();
        }
    }

    private static void SaveSettings(GameSettings settings)
    {
        if (Automated)
            return; // demos and screenshots leave the player's settings alone
        try
        {
            string temporary = SettingsPath + ".tmp";
            File.WriteAllText(temporary, settings.ToJson());
            File.Move(temporary, SettingsPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] settings not saved: {ex.Message}");
        }
    }

    private static CardSize CardSizeOf(string name) => name switch
    {
        "large" => CardSize.Large,
        "icon" => CardSize.Icon,
        _ => CardSize.Small,
    };

    /// <summary>
    /// Volumes, mute and interface size; full screen too when <paramref name="windowMode"/> (the first start, and the
    /// settings window), so a scene reload keeps the window as F11 left it.
    /// </summary>
    private void ApplySettings(GameSettings settings, bool windowMode)
    {
        ShowWeather();
        AudioView.EnsureBuses();
        foreach (var (bus, pct) in new[] { ("Master", settings.Master), ("Sfx", settings.Sfx), ("Voice", settings.Voice), ("Ambience", settings.Ambience), ("Music", settings.Music) })
        {
            int index = AudioServer.GetBusIndex(bus);
            AudioServer.SetBusVolumeDb(index, (float)GameSettings.VolumeDb(pct));
            AudioServer.SetBusMute(index, pct == 0);
        }
        AudioServer.SetBusMute(0, settings.Mute || settings.Master == 0 || MuteArg || Automated);
        _uiScale = settings.UiScalePct / 100f;
        ScaleInterface();
        if (windowMode && !Automated && DisplayServer.GetName() != "headless")
        {
            var mode = settings.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
            if (DisplayServer.WindowGetMode() != mode)
                DisplayServer.WindowSetMode(mode);
        }
    }

    private static float _uiScale = 1;
    private static bool _followsWindow;

    /// <summary>The settings' size of the interface; in the touch view a unit is a point, and it is measured again when the screen turns.</summary>
    private void ScaleInterface()
    {
        var root = GetTree().Root;
        if (TouchScale.On && !_followsWindow)
        {
            _followsWindow = true;
            // On a computer the mouse is the finger, for the lists that scroll too.
            Input.EmulateTouchFromMouse = !OS.HasFeature("mobile");
            root.SizeChanged += () => Measure(root);
        }
        Measure(root);
    }

    private static void Measure(Window root)
    {
        float factor = TouchScale.On ? TouchScale.FactorFor(root) : _uiScale;
        if (!Mathf.IsEqualApprox(root.ContentScaleFactor, factor))
            root.ContentScaleFactor = factor;
    }

    private PopupMenu? _contextMenu;

    /// <summary>The right-click menu: the alternatives for what is under the cursor (spec 2026-10-10-controls-design §3).</summary>
    private void OpenContextMenu(GameSession session)
    {
        var point = Coords.ToCm(GetGlobalMousePosition());
        var items = ContextMenu.Items(session, point, PickRadiusCm(), session.Language);
        _contextMenu?.QueueFree();
        _contextMenu = new PopupMenu { Theme = Hud.BuildTheme() };
        for (int i = 0; i < items.Count; i++)
            _contextMenu.AddItem(items[i].Text, i);
        _contextMenu.IdPressed += id =>
        {
            RunMenuItem(session, items[(int)id]);
        };
        AddChild(_contextMenu);
        _contextMenu.Position = (Vector2I)GetViewport().GetMousePosition(); // an embedded window: viewport coordinates
        _contextMenu.Popup();
    }

    /// <summary>A row of the right-click menu, or the touch button made of it: the order, its mark and its flash.</summary>
    private void RunMenuItem(GameSession session, MenuItem item)
    {
        ContextMenu.Run(session, item);
        if (item.Order is { } order)
        {
            _units.Effects.AddMarker(order.Kind is QueuedKind.Move or QueuedKind.AttackForward or QueuedKind.TakePosition or QueuedKind.Loot
                ? EffectKind.MoveMarker : EffectKind.FireMarker, order.Point);
            if (item.Queue)
                _audio?.PlayUi("ui.click");
            else
                FlashOrder(session.CommandedIds, order.Point, order.Kind is QueuedKind.Move or QueuedKind.AttackForward or QueuedKind.TakePosition
                    ? OrderFlashKind.Move : OrderFlashKind.Fire);
        }
        if (item.Order is { Kind: QueuedKind.Attack } && !item.Queue)
            ShowOutcome(new ClickOutcome(ClickResult.AttackOrdered, item.Order.Point));
    }

    private Nmf.Client.OrderGroup? _askedAbout;

    /// <summary>Queued orders go on after the frame's steps; one that stopped asks the player (spec 2026-10-10-controls-design §4).</summary>
    private void UpdateQueue(GameSession session, System.Collections.Generic.IReadOnlyList<Nmf.Sim.Events.SimEvent> events)
    {
        session.Queue.Update(session, events);
        var stopped = session.Queue.Groups.FirstOrDefault(g => g.Paused);
        if (stopped is null)
        {
            if (_askedAbout is not null)
                _hud.HideQueuePrompt();
            _askedAbout = null;
            return;
        }
        if (stopped == _askedAbout)
            return;
        _askedAbout = stopped;
        _hud.AskAboutQueue(Nmf.Client.Mission.Alerts.QueueStopped(stopped, session.Language),
            () => { session.Queue.Continue(session, stopped); _askedAbout = null; },
            () => { session.Queue.Cancel(stopped); _askedAbout = null; });
    }

    /// <summary>The settings window, from the main menu or the game menu.</summary>
    private void OpenSettings()
    {
        string before = Language();
        var view = new SettingsView
        {
            Settings = Settings,
            Language = before,
            Catalog = _contentRoot is null ? AudioCatalog.Empty : AudioView.Catalog(_contentRoot) ?? AudioCatalog.Empty,
            Changed = s =>
            {
                Settings = s;
                ApplySettings(s, windowMode: true);
                UnitView.SoundMarksOn = s.SoundMarksEffective(MuteArg);
                if (_session is not null)
                    _session.PreviewAttacks = s.PreviewAttacks;
                _hud?.SetCardSize(CardSizeOf(s.CardSize));
                if (_hud is null)
                    Hud.CardSizeChoice = CardSizeOf(s.CardSize);
            },
            Closed = s =>
            {
                Settings = s;
                SaveSettings(s);
                if (s.Language is { } language && language != before)
                {
                    _menuLanguage = language;
                    if (_session is null)
                        Relaunch(null); // the menu again, in the new language
                }
            },
        };
        AddChild(view);
    }

    private static string? _menuLanguage;

    /// <summary>The map to play: <c>--map=name</c> (a file in content/core/maps), by default the 1 km Karhumäki map.</summary>
    private static string MapName()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--map=", StringComparison.Ordinal) && arg.Length > "--map=".Length)
                return Path.GetFileNameWithoutExtension(arg["--map=".Length..]);
        return "karhumaki";
    }

    private void ShowOutcome(ClickOutcome outcome)
    {
        if (outcome.Result == ClickResult.AttackOrdered && _session is { } attacking)
        {
            // What the men made of it: the tactic, how far the fire base, which way round.
            if (attacking.LastPlan is { } plan && attacking.Tactics.FirstOrDefault(t => t.Id == plan.TacticId) is { } tactic)
                _hud.ShowToast(Nmf.Client.Mission.Alerts.PlanSummary(plan, tactic, attacking.Language));
            else if (attacking.LastPlanFailed)
                _hud.ShowToast(Nmf.Client.Mission.Alerts.NoPlan(attacking.Language));
        }
        if (outcome.Result is ClickResult.MoveOrdered or ClickResult.LootOrdered)
            _units.Effects.AddMarker(EffectKind.MoveMarker, outcome.Point);
        else if (outcome.Result is ClickResult.FireOrdered or ClickResult.AssaultOrdered or ClickResult.AttackOrdered or ClickResult.AreaFireOrdered)
            _units.Effects.AddMarker(EffectKind.FireMarker, outcome.Point);
        // The men who got the order flash, with a line to where it sends them (easy to follow when zoomed far out).
        var ordered = outcome.Result == ClickResult.LootOrdered && _session!.LastLooter is { } looter ? [looter] : _session!.CommandedIds;
        switch (outcome.Result)
        {
            case ClickResult.MoveOrdered or ClickResult.LootOrdered:
                FlashOrder(ordered, outcome.Point, OrderFlashKind.Move);
                break;
            case ClickResult.FireOrdered or ClickResult.AssaultOrdered or ClickResult.AttackOrdered or ClickResult.AreaFireOrdered:
                FlashOrder(ordered, outcome.Point, OrderFlashKind.Fire);
                break;
        }
    }

    private void SelectMan(GameSession session, UnitId id)
    {
        if (session.Sim.FindUnit(id) is { IsOutOfAction: false } unit)
            session.Selection.SelectAt([unit], session.PlayerSide, unit.Position, 1, additive: true);
    }

    private void LookAtSquad(GameSession session, int squad)
    {
        var men = session.CardUnits.Where(u => u.Squad == squad && !u.IsOutOfAction).ToList();
        if (men.Count > 0)
            _camera.CenterOn(Coords.ToPixels(new Vec2((int)men.Average(u => u.Position.X), (int)men.Average(u => u.Position.Y))));
    }

    private int _lastSquadKey = -1;
    private ulong _lastSquadKeyMs;

    /// <summary>1, 2, …: select that squad; the same key again at once: look at it.</summary>
    private void SquadKey(GameSession session, int squad)
    {
        if (squad >= session.SquadCount)
            return;
        ulong now = Time.GetTicksMsec();
        bool again = squad == _lastSquadKey && now - _lastSquadKeyMs < 400;
        _lastSquadKey = squad;
        _lastSquadKeyMs = now;
        session.SelectSquad(squad);
        if (again)
            LookAtSquad(session, squad);
    }

    private static string SoundMarkToast(bool on, string language) => language == "fi"
        ? $"Äänet kuvina: {(on ? "päällä" : "pois")} (V)"
        : $"Sounds as marks: {(on ? "on" : "off")} (V)";

    private void FlashStanceOrder(GameSession session) =>
        FlashOrder(session.CommandedIds, null, OrderFlashKind.Stance);

    /// <summary>The men who got an order flash, and a pencil tick says it was given.</summary>
    private void FlashOrder(System.Collections.Generic.IReadOnlyList<UnitId> units, Vec2? target, OrderFlashKind kind)
    {
        _units.Effects.AddOrderFlash(units, target, kind);
        _audio?.PlayUi("ui.click");
    }

    private void HandleKey(GameSession session, Key key)
    {
        if (_touch?.Close() == true && key is (Key.Escape or Key.Space))
            return; // an iPad's keyboard: the order buttons away first
        if (_hud is TouchHud { SquadOpen: true } touchHud && key is Key.Escape or Key.Space)
        {
            touchHud.CloseSquad();
            return;
        }
        // Over the orders or the map only the paper keys and the speed work; Space closes the paper and lets the war go on.
        if (_overlayPause?.AnyOpen == true
            && key is not (Key.B or Key.M or Key.F5 or Key.Escape or Key.F11 or Key.F1 or Key.Plus or Key.Equal or Key.KpAdd or Key.Minus or Key.KpSubtract))
        {
            if (key == Key.Space)
            {
                _orders.Close();
                _mapView.Visible = false;
            }
            return;
        }
        switch (key)
        {
            case Key.Space:
                session.Clock.Paused = !session.Clock.Paused;
                break;
            case Key.Z:
                session.OrderStance(Stance.Standing);
                FlashStanceOrder(session);
                break;
            case Key.X:
                session.OrderStance(Stance.Crouching);
                FlashStanceOrder(session);
                break;
            case Key.C:
                session.OrderStance(Stance.Prone);
                FlashStanceOrder(session);
                break;
            case Key.Key0 or Key.Kp0:
                session.Selection.Clear(); // the whole platoon
                break;
            case >= Key.Key1 and <= Key.Key9:
                SquadKey(session, (int)(key - Key.Key1));
                break;
            case >= Key.Kp1 and <= Key.Kp9:
                SquadKey(session, (int)(key - Key.Kp1));
                break;
            case Key.F5:
                SaveGame(session);
                break;
            case Key.P:
                session.CycleFirePolicy();
                break;
            case Key.K:
                _hud.CycleCardSize();
                break;
            case Key.V:
                UnitView.SoundMarksOn = !UnitView.SoundMarksOn;
                _hud.ShowToast(SoundMarkToast(UnitView.SoundMarksOn, session.Language));
                break;
            case Key.L:
                ToggleFollow(session);
                break;
            case Key.O:
                UnitView.OutlineChoice = UnitOutlines.Next(UnitView.OutlineChoice);
                _hud.ShowToast(UnitOutlines.Toast(UnitView.OutlineChoice, session.Language));
                break;
            case Key.H:
                session.OrderStop();
                FlashStanceOrder(session);
                break;
            case Key.Plus or Key.Equal or Key.KpAdd:
                session.SpeedUp();
                break;
            case Key.Minus or Key.KpSubtract:
                session.SlowDown();
                break;
            case Key.Tab:
                SelectAll(session);
                break;
            case Key.Escape:
                if (_orders.Visible || _mapView.Visible)
                {
                    _orders.Close();
                    _mapView.Visible = false;
                }
                else if (_hud.GameMenu.Visible)
                {
                    _hud.ToggleMenu();
                }
                else if (_hud.EndPanelVisible)
                {
                    _hud.HideEndPanel();
                }
                else if (session.Selection.Count > 0)
                {
                    session.Selection.Clear();
                }
                else
                {
                    _hud.ToggleMenu(); // nothing to clear: the game menu
                }
                break;
            case Key.B:
                _hud.HideMenu();
                _mapView.Visible = false;
                _orders.Toggle();
                break;
            case Key.M:
                _hud.HideMenu();
                _orders.Close();
                _mapView.Toggle();
                break;
            case Key.Enter or Key.KpEnter:
                _hud.HideEndPanel();
                break;
            case Key.F1:
                _hud.ToggleHelp();
                break;
            case Key.F11:
                bool full = DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Fullscreen;
                DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
                Settings = Settings with { Fullscreen = full }; // F11 is the same setting, kept
                SaveSettings(Settings);
                break;
            case Key.F:
                _units.RevealAll = !_units.RevealAll;
                _fog.Visible = !_units.RevealAll;
                break;
        }
    }

    /// <summary>Opens the window at 90 % of the usable screen, or at the size given with the user arg --window=WxH.</summary>
    private static void SetupWindow()
    {
        if (DisplayServer.GetName() == "headless" || OS.HasFeature("mobile"))
            return;
        int screen = DisplayServer.WindowGetCurrentScreen();
        var usable = DisplayServer.ScreenGetUsableRect(screen);
        var size = new Vector2I((int)(usable.Size.X * 0.9f), (int)(usable.Size.Y * 0.9f));
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            var parts = arg.StartsWith("--window=", StringComparison.Ordinal) ? arg["--window=".Length..].Split('x') : [];
            if (parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w > 0 && h > 0)
                size = new Vector2I(w, h);
        }
        if (TouchScale.Points is { } points)
            size = TouchScale.WindowFor(points, usable.Size, DisplayServer.ScreenGetScale(screen));
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(usable.Position + (usable.Size - size) / 2);
    }

    private static void SelectAll(GameSession session) =>
        session.Selection.SelectInBox(session.Sim.Units, session.PlayerSide, Vec2.Zero,
            new Vec2(session.Sim.Map.WidthCm, session.Sim.Map.HeightCm), additive: false);

    /// <summary>For screenshots: the platoon heads for the enemy post, attacks the first enemy it sees; the camera follows.</summary>
    private bool _demoAttackPending;
    private bool _demoTacticPending;
    private bool _openPlanPending;
    private bool _demoFollow;
    private bool _demoRunning;

    private void StartAttackDemo(GameSession session)
    {
        session.Selection.Clear();
        var post = session.Sim.Units.First(u => u.Side != session.PlayerSide).Position;
        session.OrderMove(post, MoveMode.Auto);
        session.Clock.TimeScale = 8;
        _demoAttackPending = true;
        _demoRunning = true;
        _demoFollow = !FollowOn; // with follow on (L), the demo shows it instead of its own camera
    }

    private void UpdateAttackDemo(GameSession session)
    {
        var own = session.CardUnits.Where(u => !u.IsOutOfAction).ToList();
        if (_demoFollow && own.Count > 0)
            _camera.CenterOn(Coords.ToPixels(new Vec2((int)own.Average(u => u.Position.X), (int)own.Average(u => u.Position.Y))));
        if (!_demoAttackPending)
        {
            DemoCarryOn(session);
            return;
        }
        var seen = session.Sim.Units.FirstOrDefault(u => u.Side != session.PlayerSide && !u.IsOutOfAction
                                                         && session.Knowledge.LevelOf(u.Id) == Nmf.Sim.Vision.ContactLevel.Visible);
        if (seen is null)
            return;
        session.Selection.Clear();
        session.OrderAttack(seen.Id);
        FlashOrder(session.CommandedIds, seen.Position, OrderFlashKind.Fire);
        session.Clock.TimeScale = 2;
        _demoAttackPending = false;
    }

    /// <summary>
    /// Once a fight dies down with no enemy in sight: the men go on towards the nearest enemy still standing (the demo
    /// knows where he is) and attack him when they see him; with none left, the nearest man searches a fallen one.
    /// </summary>
    private void DemoCarryOn(GameSession session)
    {
        bool fighting = session.Sim.Units.Any(u => u.Side != session.PlayerSide && !u.IsOutOfAction
                                                   && session.Knowledge.LevelOf(u.Id) == Nmf.Sim.Vision.ContactLevel.Visible);
        var own = session.CardUnits.Where(u => !u.IsOutOfAction).ToList();
        if (fighting || own.Count == 0 || own.Any(u => u.LootTarget is not null || u.MoveTarget is not null) || session.Sim.PlannedAttacks.Any(a => !a.Ended && a.Side == session.PlayerSide))
            return;
        var centre = new Vec2((int)own.Average(u => u.Position.X), (int)own.Average(u => u.Position.Y));
        var standing = session.Sim.Units.Where(u => u.Side != session.PlayerSide && !u.IsOutOfAction)
            .OrderBy(u => (u.Position - centre).LengthSquared).FirstOrDefault();
        if (standing is not null)
        {
            session.Selection.Clear();
            session.OrderMove(standing.Position, MoveMode.Auto);
            _demoAttackPending = true;
            return;
        }
        var body = session.Sim.Units.FirstOrDefault(u => u.Side != session.PlayerSide && u.IsOutOfAction && !u.IsCaptured
                                                         && !u.WasSearchedBy(session.PlayerSide) && !_demoSearchTried.Contains(u.Id)
                                                         && session.IsShownToPlayer(u, revealAll: false));
        if (body is not null)
        {
            _demoSearchTried.Add(body.Id); // one try each: a refused order is not sent again every frame
            session.Selection.Clear();
            session.OrderLoot(body);
        }
    }

    private readonly System.Collections.Generic.HashSet<UnitId> _demoSearchTried = [];

    /// <summary>Whether the camera follows the men in command (L); kept over a restart of the mission.</summary>
    private static bool FollowOn { get; set; }

    /// <summary>The camera goes where the player takes it: it no longer follows the men (L starts it again).</summary>
    private void LetGoOfMen(GameSession session)
    {
        if (FollowOn)
            ToggleFollow(session);
    }

    private void ToggleFollow(GameSession session)
    {
        FollowOn = !FollowOn;
        _hud.ShowFollow(FollowOn);
        _hud.ShowToast(FollowLeash.ButtonText(FollowOn, session.Language));
    }

    /// <summary>The men in command (all of them when none is picked), still in the fight, as a box in world pixels.</summary>
    private static Rect2? CommandedBox(GameSession session)
    {
        var at = session.CommandedIds.Select(session.Sim.FindUnit).Where(u => u is { IsOutOfAction: false })
            .Select(u => session.InterpolatedPositionCm(u!)).Select(p => Coords.ToPixels(p.X, p.Y)).ToList();
        if (at.Count == 0)
            return null;
        var box = new Rect2(at[0], Vector2.Zero);
        foreach (var point in at)
            box = box.Expand(point);
        return box.Grow(Coords.PixelsPerCell * 2); // a little room round them
    }

    private void StartDemo(GameSession session)
    {
        session.Selection.Clear(); // the whole squad
        var centre = new Vec2(session.Sim.Map.WidthCm / 2, session.Sim.Map.HeightCm / 2);
        session.OrderMove(centre, MoveMode.Auto);
        FlashOrder(session.CommandedIds, centre, OrderFlashKind.Move);
        session.Clock.TimeScale = 4;
    }
}
