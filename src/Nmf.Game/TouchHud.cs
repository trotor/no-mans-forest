using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Touch;
using Nmf.Sim.Units;

namespace Nmf.Game;

/// <summary>
/// The battle view for fingers (spec 2026-12-25-touch-ui-tips-design §4, §6): few and large buttons at the edges, the order
/// buttons round what was tapped. <see cref="TouchLayout"/> says where everything goes.
/// </summary>
public partial class TouchHud : BattleHud
{
    private static readonly Color Ink = Look.Ink;
    private static readonly Color Warning = new(1f, 0.55f, 0.45f);

    private Control _root = null!, _menu = null!, _orders = null!;
    private Button _pause = null!, _speed = null!, _objective = null!, _map = null!, _menuButton = null!, _all = null!, _stop = null!, _fire = null!;
    private Label _objectiveText = null!, _toastText = null!, _menuTitle = null!, _menuCounters = null!, _endText = null!, _endReport = null!, _tipText = null!, _queueText = null!;
    private PanelContainer _toast = null!, _end = null!, _tip = null!, _queue = null!;
    private readonly List<SquadCard> _cards = [];
    private readonly List<Button> _modes = [];
    private GuideView _guide = null!;
    private TouchTarget _target = null!;
    private double _toastLeft;
    private bool _follow;
    private Action? _queueGo, _queueStop;

    private TouchScreen _screen = null!;
    private BattleRects _rects = null!;
    private IReadOnlyList<int> _squads = [];

    public Action? StopPressed { get; set; }
    public Action? FirePressed { get; set; }
    public Action? EverybodyPressed { get; set; }
    /// <summary>The card of the squad already selected was tapped: look at it.</summary>
    public Action<int>? SquadLookedAt { get; set; }
    public Action<UnitId>? ManPressed { get; set; }
    public Action<Stance>? StancePressed { get; set; }
    public Action<MenuItem>? OrderPressed { get; set; }
    /// <summary>What a tap on the map means from now on.</summary>
    public Action<TouchMode>? ModePressed { get; set; }
    /// <summary>The "to the queue" switch on the list of more orders.</summary>
    public Action<bool>? QueueSwitched { get; set; }
    /// <summary>A panel over the battlefield opened (true) or closed, by its name: the war waits.</summary>
    public Action<string, bool>? PanelOpen { get; set; }

    private bool Fi => Session.Language == "fi";

    public override float TopInset => _rects.Pause.Bottom;
    public override Control GameMenu => _menu;
    public override bool EndPanelVisible => _end.Visible;
    public override bool HelpVisible => false;
    public override float GuideAlpha { set => _guide.Modulate = new Color(1, 1, 1, value); }

    /// <summary>What the bottom bar covers, so the camera lets the south edge be seen above it.</summary>
    public float BottomInset => _screen.H - _rects.Stop.Y + TouchLayout.Gap;

    public override Rect2 PlanRoom(Vector2 view)
    {
        float top = PlanTextRect().Bottom + 24, bottom = _rects.Stop.Y - 24;
        return new Rect2(_screen.Safe.X + 24, top, _screen.Safe.W - 48, Mathf.Max(80, bottom - top));
    }

    public override void _Ready()
    {
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.TouchTheme() };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        _root.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        _root.AddChild(Look.Vignette());
        _guide = new GuideView { MouseFilter = Control.MouseFilterEnum.Ignore };
        _guide.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_guide);
        _target = new TouchTarget { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _root.AddChild(_target);

        _pause = Add(new IconButton(Glyph.Pause), () => PausePressed?.Invoke());
        _speed = Add(new Button(), () => SpeedPressed?.Invoke(TouchText.NextSpeed(Session.Clock.TimeScale)));
        _objective = Add(new Button(), () => OrdersPressed?.Invoke());
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            _objective.AddThemeStyleboxOverride(state, Look.PaperSheet(4));
        _objective.AddChild(new TextureRect
        {
            Texture = Glyphs.Of(Glyph.Flag), Modulate = Look.Alarm, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(12, 11), Size = new Vector2(24, 24),
        });
        _objectiveText = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2, TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis, ClipText = true,
        };
        Ui.InkOn(_objectiveText, Ink, 15);
        _objectiveText.AddThemeFontOverride("font", Look.Bold);
        _objectiveText.AddThemeConstantOverride("line_spacing", -3);
        _objectiveText.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (_objectiveText.OffsetLeft, _objectiveText.OffsetRight, _objectiveText.OffsetTop, _objectiveText.OffsetBottom) = (40, -14, 1, -4);
        _objective.AddChild(_objectiveText);
        _map = Add(Ui.Signed(new Button { Text = Fi ? "Kartta" : "Map" }, Glyph.Map, beside: true), () => MapPressed?.Invoke());
        _menuButton = Add(new IconButton(Glyph.Menu), ToggleMenu);
        _all = Add(Ui.Signed(new Button { Text = Fi ? "Kaikki" : "All", ToggleMode = true }, Glyph.Everyone), () => EverybodyPressed?.Invoke());
        _stop = Add(Ui.Signed(new Button { Text = Fi ? "Seis" : "Halt" }, Glyph.Halt), () => StopPressed?.Invoke());
        _fire = Add(Ui.Signed(new Button(), Glyph.FireFree), () => FirePressed?.Invoke());

        foreach (var mode in TouchModes.All)
        {
            var button = new ModeButton(Glyphs.For(TouchModes.Slot(mode))) { Text = TouchModes.Name(mode, Session.Language) };
            Add(button, () => ModePressed?.Invoke(mode));
            _modes.Add(button);
        }

        (_toast, _toastText) = Note(paper: false, 15);
        _toastText.HorizontalAlignment = HorizontalAlignment.Center;
        _orders = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _orders.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_orders);
        BuildPlan();

        (_tip, _tipText) = Note(paper: true, 15);
        BuildLesson();
        BuildQueuePrompt();
        BuildEnd();
        _menu = BuildMenu();
        _root.AddChild(_menu);

        GetViewport().SizeChanged += Turned;
        Arrange();
        Refresh();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Turned;

    private Button Add(Button button, Action pressed)
    {
        button.FocusMode = Control.FocusModeEnum.None;
        button.ClipText = true;
        button.Pressed += pressed;
        _root.AddChild(button);
        return button;
    }

    /// <summary>A small sheet with text that takes no touches.</summary>
    private (PanelContainer Panel, Label Text) Note(bool paper, int size)
    {
        var panel = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", paper ? Look.PaperSheet(9) : Look.Panel(8));
        var text = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        Ui.InkOn(text, paper ? Ink : Look.Chalk, size);
        panel.AddChild(text);
        _root.AddChild(panel);
        return (panel, text);
    }

    private static void Place(Control control, UiRect at)
    {
        control.Position = new Vector2(at.X, at.Y);
        control.Size = new Vector2(at.W, at.H);
    }

    /// <summary>Another size of screen: what was laid out for the old one is put away or placed again.</summary>
    private void Turned()
    {
        CloseSquad();
        _more?.QueueFree();
        _more = null;
        foreach (var button in _orderButtons)
            button.Visible = true; // the list had taken their place
        Arrange();
        if (_end.Visible)
            PlaceEnd();
    }

    public bool SquadOpen => _squadPanel is not null;

    /// <summary>Everything to its place: at the start, when the screen turns, and when a squad's card comes or goes.</summary>
    private void Arrange()
    {
        if (!IsInsideTree())
            return;
        _screen = TouchScale.Screen(GetViewport());
        _squads = TouchSquads.Shown(Session);
        _rects = TouchLayout.Battle(_screen, Math.Max(1, _squads.Count));
        Place(_pause, _rects.Pause);
        Place(_speed, _rects.Speed);
        Place(_objective, _rects.Objective);
        Place(_map, _rects.Map);
        Place(_menuButton, _rects.Menu);
        Place(_stop, _rects.Stop);
        Place(_fire, _rects.Fire);
        for (int i = 0; i < _modes.Count; i++)
            Place(_modes[i], _rects.Modes[i]);
        _all.Visible = _rects.All is not null && !_planShown;
        if (_rects.All is { } all)
            Place(_all, all);
        foreach (var card in _cards)
            card.QueueFree();
        _cards.Clear();
        for (int i = 0; i < _squads.Count; i++)
        {
            int squad = _squads[i];
            var card = new SquadCard { Session = Session, Art = Art, Squad = squad, Visible = !_planShown };
            Add(card, () =>
            {
                if (TouchSquads.Lit(Session, squad))
                    SquadLookedAt?.Invoke(squad);
                else
                    SquadPressed?.Invoke(squad);
            });
            card.Held = () => ShowSquad(squad);
            _root.MoveChild(card, _all.GetIndex());
            Place(card, _rects.Squads[i]);
            _cards.Add(card);
        }
        (_guide.TopMargin, _guide.BottomMargin) = (_rects.Pause.Bottom + 28, BottomInset + 24);
        (_guide.LeftMargin, _guide.RightMargin) = (_screen.Left + 28, _screen.Right + 28 + _rects.Modes[0].W);
        _guide.RightCover = _screen.W - _rects.Modes[0].X + 6;
        PlaceNotes();
        if (_buttons is not null)
            PlaceButtons(_buttonsAt, again: true);
        PlacePlan();
        FitMenu();
    }

    private void PlaceNotes()
    {
        float top = _rects.Objective.Bottom + TouchLayout.Gap;
        if (_planShown)
            top = PlanTextRect().Bottom + TouchLayout.Gap;
        foreach (var (panel, text, beside) in new[] { (_lesson, _lessonText, 84f), (_toast, _toastText, 0f), (_queue, _queueText, 0f) })
        {
            if (!panel.Visible)
                continue;
            // On a phone the modes reach up beside the notes: those stand in the middle of what is left.
            float right = _planShown || _screen.IsPad ? _screen.Safe.Right : _rects.Modes[0].X - TouchLayout.Gap;
            float middle = _planShown || _screen.IsPad ? _screen.W / 2 : Mathf.Min(_screen.W / 2, (_screen.Safe.X + right) / 2);
            float widest = Mathf.Min(beside > 0 ? 680 : 520, 2 * Mathf.Min(middle - _screen.Safe.X, right - middle)) - beside;
            text.AutowrapMode = TextServer.AutowrapMode.Off;
            text.CustomMinimumSize = Vector2.Zero;
            if (text.GetMinimumSize().X > widest - 24)
            {
                text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                text.CustomMinimumSize = new Vector2(widest - 24, 0);
            }
            panel.ResetSize();
            var size = panel.GetCombinedMinimumSize();
            panel.Position = new Vector2(middle - size.X / 2, top);
            top += size.Y + TouchLayout.Gap;
        }
    }

    public override void AddOverlay(Control overlay) => _root.AddChild(overlay);

    public override void ShowToast(string text, double seconds = 4)
    {
        // The keys a mouse player reads in brackets are of no use here.
        _toastText.Text = Ui.WithoutKeys(text);
        _toast.Visible = true;
        _toastLeft = Math.Max(seconds, 2 + text.Length / 18.0); // long enough to read
        PlaceNotes();
    }

    public override void Tick(double delta)
    {
        if (_toast.Visible && (_toastLeft -= delta) <= 0)
            _toast.Visible = false;
    }

    public override void Refresh()
    {
        if (!TouchSquads.Shown(Session).SequenceEqual(_squads))
            Arrange();
        bool paused = PausedAfter?.Invoke() ?? Session.Clock.Paused;
        var pause = (IconButton)_pause;
        pause.Show(paused ? Glyph.Play : Glyph.Pause, lit: paused);
        _speed.Text = $"×{Session.Clock.TimeScale:0.##}";
        string next = TouchText.Objective(Session, Session.Language);
        _objective.Visible = next.Length > 0 && !_planShown;
        if (_objectiveText.Text != next)
            _objectiveText.Text = next;
        _fire.Text = TouchText.Fire(Session, Session.Language);
        _fire.Icon = Glyphs.Of(Glyphs.For(Session.OrderedFirePolicy));
        _all.SetPressedNoSignal(TouchSquads.EverybodyLit(Session));
        foreach (var card in _cards)
            card.Refresh();
        RefreshSquad();
    }

    public override void ShowGuide(Vector2? screen, string text)
    {
        if (_guide.Target == screen && _guide.Text == text)
            return;
        (_guide.Target, _guide.Text) = (screen, text);
        _guide.QueueRedraw();
    }

    /// <summary>Lights the mode in force.</summary>
    public void ShowMode(TouchMode mode)
    {
        for (int i = 0; i < _modes.Count; i++)
            _modes[i].SetPressedNoSignal(TouchModes.All[i] == mode);
    }

    /// <summary>What our men can tell about the enemy under the finger; stays until the next touch.</summary>
    public override void ShowTip(string? text, Vector2 at)
    {
        _tip.Visible = text is not null;
        if (text is null)
            return;
        _tipText.Text = text;
        _tip.ResetSize();
        var size = _tip.GetCombinedMinimumSize();
        var safe = _screen.Safe;
        float x = at.X - size.X / 2, y = at.Y - size.Y - 28; // above the finger, or the hand would cover it
        float top = _rects.Pause.Bottom + TouchLayout.Gap, bottom = _rects.Stop.Y - TouchLayout.Gap;
        if (y < top)
        {
            // No room above: beside it, on the side with more.
            x = at.X < _screen.W / 2 ? at.X + 40 : at.X - 40 - size.X;
            y = Mathf.Clamp(at.Y - size.Y / 2, top, Mathf.Max(top, bottom - size.Y));
        }
        _tip.Position = new Vector2(Mathf.Clamp(x, safe.X, Mathf.Max(safe.X, safe.Right - size.X)), y);
    }

    public override void ShowFollow(bool on)
    {
        _follow = on;
        RefreshSquad();
    }

    private PanelContainer _lesson = null!;
    private Label _lessonText = null!;
    private Button _lessonSkip = null!;

    private void BuildLesson()
    {
        _lesson = new PanelContainer { Visible = false };
        _lesson.AddThemeStyleboxOverride("panel", Look.PaperSheet(8));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _lessonText = new Label { VerticalAlignment = VerticalAlignment.Center, SizeFlagsVertical = Control.SizeFlags.Fill };
        Ui.InkOn(_lessonText, Ink, 16);
        _lessonSkip = Ui.TouchButton(Fi ? "Ohita" : "Skip", () => LessonsSkipped?.Invoke());
        _lessonSkip.CustomMinimumSize = new Vector2(72, 44);
        _lessonSkip.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(_lessonText);
        row.AddChild(_lessonSkip);
        _lesson.AddChild(row);
        _root.AddChild(_lesson);
    }

    public override void ShowLesson(string? text, int? squad)
    {
        foreach (var card in _cards)
            card.Wanted = card.Squad == squad;
        bool shown = text is not null && !_planShown;
        if (_lesson.Visible == shown && (text is null || _lessonText.Text == text))
            return;
        _lesson.Visible = shown;
        _lessonText.Text = text ?? "";
        PlaceNotes();
    }

    private void BuildQueuePrompt()
    {
        _queue = new PanelContainer { Visible = false };
        _queue.AddThemeStyleboxOverride("panel", Look.Panel(10));
        var column = Ui.Column(8);
        _queueText = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        column.AddChild(_queueText);
        column.AddChild(Ui.Row(
            Ui.TouchButton(Fi ? "Jatka jonoa" : "Go on", () => { _queue.Visible = false; _queueGo?.Invoke(); }),
            Ui.TouchButton(Fi ? "Peru jono" : "Call it off", () => { _queue.Visible = false; _queueStop?.Invoke(); })));
        _queue.AddChild(column);
        _root.AddChild(_queue);
    }

    public override void AskAboutQueue(string text, Action goOn, Action callOff)
    {
        (_queueText.Text, _queueGo, _queueStop) = (text, goOn, callOff);
        _queue.Visible = true;
        PlaceNotes();
    }

    public override void HideQueuePrompt() => _queue.Visible = false;

    // The end of the mission.

    private void BuildEnd()
    {
        _end = new PanelContainer { Visible = false };
        var column = Ui.Column(10);
        var scroll = Ui.Scroll();
        var texts = Ui.Column(8);
        texts.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _endText = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _endText.AddThemeFontSizeOverride("font_size", 18);
        _endText.AddThemeFontOverride("font", Look.Bold);
        _endReport = new Label { Visible = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = CampaignPressed is null ? HorizontalAlignment.Center : HorizontalAlignment.Left };
        texts.AddChild(_endText);
        texts.AddChild(_endReport);
        scroll.AddChild(texts);
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        column.AddChild(scroll);
        CopyButton = Ui.TouchButton(Fi ? "Kopioi tulos" : "Copy the result", () => { });
        CopyButton.Visible = false;
        column.AddChild(CopyButton);
        var watch = Ui.TouchButton(Fi ? "Katsele" : "Look round", () => _end.Visible = false);
        column.AddChild(CampaignPressed is { } toCampaign
            ? Ui.Row(watch, Ui.TouchButton(Fi ? "Kampanjaan" : "To the campaign", toCampaign))
            : Ui.Row(watch, Ui.TouchButton(Fi ? "Uudelleen" : "Try again", () => RetryPressed?.Invoke()),
                Ui.TouchButton(Fi ? "Aloitussivulle" : "To the start", () => MenuPressed?.Invoke())));
        _end.AddChild(column);
        _root.AddChild(_end);
    }

    protected override void ShowEnd(string head, string stats)
    {
        _endText.Text = $"{head}\n\n{stats}";
        _end.Visible = true;
        PlaceEnd();
    }

    private void PlaceEnd()
    {
        var safe = _screen.Safe;
        float w = Mathf.Min(520, safe.W), h = Mathf.Min(CampaignPressed is not null && _endReport.Visible ? 460 : _endReport.Visible ? 380 : CopyButton.Visible ? 350 : 280, safe.H);
        Place(_end, new UiRect((_screen.W - w) / 2, safe.Y + (safe.H - h) / 2, w, h));
    }

    public override void ShowReport(string heading, IReadOnlyList<string> lines)
    {
        _endReport.Text = heading + "\n" + string.Join("\n", lines);
        _endReport.Visible = true;
        PlaceEnd();
    }

    public override void HideEndPanel() => _end.Visible = false;

    // The game menu.

    private PanelContainer _menuPanel = null!;

    private Control BuildMenu()
    {
        var menu = Ui.Dim();
        _menuPanel = new PanelContainer();
        var column = Ui.Column(8);
        _menuTitle = new Label { Text = Session.Mission?.Title.In(Session.Language) ?? "No Man's Forest", HorizontalAlignment = HorizontalAlignment.Center };
        _menuTitle.AddThemeFontSizeOverride("font_size", 22);
        _menuTitle.AddThemeFontOverride("font", Look.Bold);
        _menuCounters = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _menuCounters.AddThemeFontSizeOverride("font_size", 14);
        column.AddChild(_menuTitle);
        column.AddChild(_menuCounters);
        // Two columns: a phone held sideways has the width, not the height.
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        foreach (var (text, glyph, action) in new (string, Glyph, Action)[]
                 {
                     (Fi ? "Jatka" : "Resume", Glyph.Play, HideMenu),
                     (Fi ? "Tallenna ja lopeta" : "Save and quit", Glyph.Save, () => SavePressed?.Invoke()),
                     (Fi ? "Tehtävän käsky" : "Mission orders", Glyph.Orders, () => { HideMenu(); OrdersPressed?.Invoke(); }),
                     (Fi ? "Asetukset" : "Settings", Glyph.Settings, () => SettingsPressed?.Invoke()),
                     (Fi ? "Aloita alusta" : "Restart", Glyph.Restart, () => RetryPressed?.Invoke()),
                 })
        {
            var button = Ui.TouchButton(text, action);
            Ui.Signed(button, glyph, beside: true).Alignment = HorizontalAlignment.Left;
            button.CustomMinimumSize = new Vector2(212, 52);
            grid.AddChild(button);
        }
        column.AddChild(grid);
        _menuPanel.AddChild(column);
        menu.AddChild(_menuPanel);
        menu.VisibilityChanged += FitMenu;
        return menu;
    }

    private void FitMenu()
    {
        if (!_menu.Visible || !IsInsideTree())
            return;
        _menuCounters.Text = TouchText.Counters(Session, Session.Language);
        _menuPanel.ResetSize();
        _menuPanel.Position = (GetViewport().GetVisibleRect().Size - _menuPanel.GetCombinedMinimumSize()) / 2;
    }

    public override void ToggleMenu()
    {
        if (_menu.Visible)
        {
            _menu.Visible = false;
            return;
        }
        MenuOpening?.Invoke();
        _end.Visible = false;
        CloseSquad();
        _menu.MoveToFront();
        _menu.Visible = true;
    }

    public override void HideMenu() => _menu.Visible = false;

    // The buttons round the target.

    private TouchMenu? _buttons;
    private Vector2 _buttonsAt;
    private readonly List<Button> _orderButtons = [];
    private Control? _more;
    private bool _queueing;

    /// <summary>The orders for what was tapped; <paramref name="queueing"/>: they go to the queue.</summary>
    public void ShowButtons(TouchMenu menu, Vector2 at, bool queueing, bool keepList)
    {
        bool list = keepList && _more is not null;
        HideButtons();
        (_buttons, _queueing, _marked) = (menu, queueing, false);
        _target.Modulate = Colors.White;
        _target.Fires = menu.Kind is ClickTargetKind.Enemy or ClickTargetKind.Mark;
        foreach (var order in menu.Buttons)
        {
            _orderButtons.Add(Ui.Signed(Ui.TouchButton((queueing ? "+ " : "") + order.Text, () => OrderPressed?.Invoke(order.Item)), Glyphs.For(order.Item.Slot)));
        }
        if (HasMore(menu))
            _orderButtons.Add(Ui.Signed(Ui.TouchButton(Fi ? "Lisää" : "More", ShowMore), Glyph.More));
        foreach (var button in _orderButtons)
        {
            // The layout says how large it is.
            button.CustomMinimumSize = Vector2.Zero;
            button.ClipText = true;
            if (button.Text.Length > 11)
                button.AddThemeFontSizeOverride("font_size", 11);
            _orders.AddChild(button);
        }
        _said = 0;
        _target.Say("", default);
        _orders.Visible = _target.Visible = true;
        PlaceButtons(at, again: true);
        if (list)
            ShowMore();
    }

    /// <summary>On ground and targets always, for the queue switch on the list; an own man's few buttons have no more.</summary>
    private static bool HasMore(TouchMenu menu) => menu.Kind != ClickTargetKind.Own;

    // The order given, over the mark.

    private Nmf.Sim.Core.Vec2 _markAt;
    private double _said;
    private bool _marked;

    /// <summary>The order given there: read for a moment, then gone.</summary>
    public void SayOrder(string order, MenuSlot slot, Nmf.Sim.Core.Vec2 at)
    {
        if (_buttons is not null)
            return;
        (_said, _markAt, _marked) = (1.1, at, true);
        _target.Fires = slot is MenuSlot.Fire or MenuSlot.AreaFire or MenuSlot.Assault or MenuSlot.PlanAttack or MenuSlot.AttackBest;
        _target.Modulate = Colors.White;
        _target.Say(order, Glyphs.For(slot));
        _target.Visible = true;
    }

    /// <summary>The mark stays on its place on the ground while the map moves.</summary>
    public void FollowMark(Func<Nmf.Sim.Core.Vec2, Vector2> onScreen)
    {
        if (!_marked || _buttons is not null)
            return;
        _target.Position = onScreen(_markAt);
        if (_said <= 0)
            return;
        _said -= GetProcessDeltaTime();
        _target.Modulate = new Color(1, 1, 1, Mathf.Clamp((float)_said * 3, 0, 1));
        if (_said <= 0)
            (_marked, _target.Visible) = (false, false);
    }

    /// <summary>The target moved on the screen: its buttons go with it.</summary>
    public void PlaceButtons(Vector2 at, bool again = false)
    {
        if (_buttons is not { } menu || (!again && at.DistanceSquaredTo(_buttonsAt) < 0.25f))
            return;
        _buttonsAt = at;
        UiRect? note = _lesson.Visible ? new UiRect(_lesson.Position.X, _lesson.Position.Y, _lesson.Size.X, _lesson.Size.Y) : null;
        var places = TouchLayout.Around(_screen, _rects, at.X, at.Y, menu.Buttons.Count, HasMore(menu), note);
        for (int i = 0; i < _orderButtons.Count; i++)
            Place(_orderButtons[i], places[i]);
        _target.Position = at;
    }

    public void HideButtons()
    {
        _buttons = null;
        foreach (var button in _orderButtons)
            button.QueueFree();
        _orderButtons.Clear();
        _more?.QueueFree();
        _more = null;
        _orders.Visible = _target.Visible = false;
    }

    private void ShowMore()
    {
        if (_buttons is not { } menu)
            return;
        _more?.QueueFree();
        foreach (var button in _orderButtons)
            button.Visible = false;
        var panel = new PanelContainer();
        var column = Ui.Column(8);
        var queue = new CheckButton { Text = Fi ? "Jonoon" : "To the queue", ButtonPressed = _queueing, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 48) };
        queue.Toggled += on => QueueSwitched?.Invoke(on);
        column.AddChild(queue);
        // While the queue is on, the round buttons' orders are listed too: the switch changed what they are.
        foreach (var order in _queueing ? menu.Buttons.Concat(menu.More) : menu.More)
        {
            var button = Ui.TouchButton((_queueing ? "+ " : "") + order.Text, () => OrderPressed?.Invoke(order.Item));
            button.Alignment = HorizontalAlignment.Left;
            Ui.Signed(button, Glyphs.For(order.Item.Slot), beside: true);
            column.AddChild(button);
        }
        column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var scroll = Ui.Scroll();
        scroll.AddChild(column);
        Ui.LetScroll(scroll);
        panel.AddChild(scroll);
        int rows = 1 + menu.More.Count + (_queueing ? menu.Buttons.Count : 0);
        _orders.AddChild(panel);
        var at = TouchLayout.List(_screen, _buttonsAt.X, _buttonsAt.Y, rows);
        Place(panel, at);
        _more = panel;
    }

    // The squad's panel: its men one by one.

    private Control? _squadPanel;
    private int _squadShown;
    private readonly List<(UnitId Id, Button Row, Label Text)> _squadRows = [];
    private CheckButton? _followSwitch;

    private void ShowSquad(int squad)
    {
        CloseSquad();
        _squadShown = squad;
        var cover = Ui.Dim();
        cover.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) CloseSquad(); };
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        var column = Ui.Column(8);
        var title = new Label { Text = Session.SquadName(squad, Session.Language), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 20);
        _followSwitch = new CheckButton { Text = Fi ? "Seuraa miehiä" : "Follow the men", ButtonPressed = _follow, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 48) };
        _followSwitch.Toggled += _ => FollowPressed?.Invoke();
        column.AddChild(Ui.Row(title, _followSwitch, Ui.TouchButton(Fi ? "Sulje" : "Close", CloseSquad)));
        var men = Ui.Column(8);
        men.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach (var unit in Session.CardUnits.Where(u => u.Squad == squad))
        {
            var id = unit.Id;
            var row = Ui.TouchButton("", () => { ManPressed?.Invoke(id); CloseSquad(); });
            row.CustomMinimumSize = new Vector2(0, 60);
            row.AddChild(new TextureRect
            {
                Texture = Art.Portrait(unit.Side, UnitNames.Face(unit, Math.Max(0, Session.OwnUnits.ToList().IndexOf(unit)))), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(6, 5), Size = new Vector2(47, 47),
            });
            var text = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center, ClipText = true };
            text.AddThemeFontSizeOverride("font_size", 15);
            text.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            text.OffsetLeft = 62;
            text.OffsetRight = -12;
            row.AddChild(text);
            men.AddChild(row);
            _squadRows.Add((id, row, text));
        }
        var scroll = Ui.Scroll();
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        scroll.AddChild(men);
        Ui.LetScroll(scroll);
        column.AddChild(scroll);
        Button StanceButton(string text, Glyph glyph, Stance stance) =>
            Ui.Signed(Ui.TouchButton(text, () => { SquadPressed?.Invoke(squad); StancePressed?.Invoke(stance); }), glyph, beside: true);
        column.AddChild(Ui.Row(StanceButton(Fi ? "Pystyyn" : "Stand", Glyph.Stand, Stance.Standing), StanceButton(Fi ? "Kyykkyyn" : "Crouch", Glyph.Crouch, Stance.Crouching),
            StanceButton(Fi ? "Maahan" : "Lie down", Glyph.Crawl, Stance.Prone)));
        panel.AddChild(column);
        cover.AddChild(panel);
        _root.AddChild(cover);
        var safe = _screen.Safe;
        float h = Mathf.Min(safe.H, 48 + 8 + _squadRows.Count * 68 + 48 + 40);
        Place(panel, new UiRect(safe.X, safe.Bottom - h, Mathf.Min(560, safe.W), h));
        _squadPanel = cover;
        cover.Visible = true;
        PanelOpen?.Invoke("squad", true);
        RefreshSquad();
    }

    /// <summary>For pictures: the panel of the first squad.</summary>
    public void OpenFirstSquad() => ShowSquad(_squads[0]);

    private void RefreshSquad()
    {
        if (_squadPanel is null)
            return;
        _followSwitch?.SetPressedNoSignal(_follow);
        foreach (var (id, row, text) in _squadRows)
        {
            if (Session.Sim.FindUnit(id) is not { } man)
                continue;
            var (name, state, kit) = TouchText.Man(Session, man, Session.OwnUnits.ToList().IndexOf(man), Session.Language);
            text.Text = $"{name}  ·  {state}\n{kit}";
            row.Disabled = man.IsOutOfAction;
        }
    }

    public void CloseSquad()
    {
        if (_squadPanel is null)
            return;
        _squadPanel.QueueFree();
        _squadPanel = null;
        _followSwitch = null;
        _squadRows.Clear();
        PanelOpen?.Invoke("squad", false);
    }

    // The attack plan: what it is at the top, the buttons at the bottom, the ground between free for the fingers.

    private PanelContainer _planText = null!;
    private Label _planTitle = null!, _planReason = null!, _planWarnings = null!;
    private Button _planCancel = null!, _planChange = null!, _planStart = null!;
    private bool _planShown;
    private AttackPreview? _plan;

    private void BuildPlan()
    {
        _planText = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, ClipContents = true };
        _planText.AddThemeStyleboxOverride("panel", Look.Panel(6));
        var column = Ui.Column(0);
        column.MouseFilter = Control.MouseFilterEnum.Ignore;
        Label Line(int size)
        {
            var line = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            Ui.InkOn(line, Colors.White, size);
            column.AddChild(line);
            return line;
        }
        _planTitle = Line(16);
        _planReason = Line(13);
        _planReason.MaxLinesVisible = 2;
        _planWarnings = Line(13);
        _planWarnings.AddThemeColorOverride("font_color", Warning);
        _planWarnings.MaxLinesVisible = 1;
        _planWarnings.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis;
        _planText.AddChild(column);
        _root.AddChild(_planText);
        _planCancel = Add(new Button { Text = Fi ? "Peru" : "Cancel", Visible = false }, () => PlanCancel?.Invoke());
        _planChange = Add(new Button { Text = Fi ? "Vaihda tapa" : "Another way", Visible = false }, NextWay);
        _planStart = Add(new Button { Text = Fi ? "Aloita" : "Start", Visible = false }, () => PlanStart?.Invoke());
        Ui.Highlight(_planStart);
    }

    private UiRect PlanTextRect()
    {
        float left = _rects.Speed.Right + TouchLayout.Gap, right = _rects.Map.X - TouchLayout.Gap;
        return new UiRect(left, _screen.Safe.Y, right - left, 84);
    }

    private void PlacePlan()
    {
        // As high as its lines are: they are told their width first.
        var text = PlanTextRect();
        foreach (var line in new[] { _planTitle, _planReason, _planWarnings })
            line.CustomMinimumSize = new Vector2(text.W - 12, 0);
        _planText.Position = new Vector2(text.X, text.Y);
        _planText.Size = new Vector2(text.W, 0);
        float y = _rects.Stop.Y, h = _rects.Stop.H, x = _screen.Safe.Right - 140;
        Place(_planStart, new UiRect(x, y, 140, h));
        Place(_planChange, new UiRect(x - TouchLayout.Gap - 140, y, 140, h));
        Place(_planCancel, new UiRect(_screen.Safe.X, y, 100, h));
    }

    /// <summary>The next way of attacking that is possible here.</summary>
    private void NextWay()
    {
        if (_plan is not { } plan)
            return;
        for (int step = 1; step < plan.Options.Count; step++)
        {
            int index = (plan.Selected + step) % plan.Options.Count;
            if (!plan.Options[index].Possible)
                continue;
            PlanSelected?.Invoke(index);
            return;
        }
    }

    public override void ShowPlanPanel(AttackPreview? preview)
    {
        _plan = preview;
        _planShown = preview is not null;
        foreach (Control part in new Control[] { _planText, _planCancel, _planChange, _planStart })
            part.Visible = _planShown;
        foreach (Control part in new Control[] { _stop, _fire }.Concat(_modes).Concat(_cards))
            part.Visible = !_planShown;
        _all.Visible = !_planShown && _rects.All is not null;
        PlaceNotes();
        if (preview is null)
            return;
        string lang = Session.Language;
        _planTitle.Text = PlanText.Title(preview, Session, lang);
        _planReason.Text = PlanText.Reason(preview.Option, lang);
        var warnings = PlanText.Warnings(preview, Session, lang);
        _planWarnings.Visible = warnings.Count > 0;
        _planWarnings.Text = string.Join(" ", warnings.Select(w => "! " + w));
        PlacePlan();
    }
}
