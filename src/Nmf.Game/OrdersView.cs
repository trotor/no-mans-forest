using System.Linq;
using System.Text;
using Godot;
using Nmf.Client;
using Nmf.Client.Mission;

namespace Nmf.Game;

/// <summary>The mission orders on a sheet of paper: situation, task, the section with each man's qualities, objectives (B).</summary>
public partial class OrdersView : Control
{
    private static readonly Color Paper = new(0.92f, 0.88f, 0.77f);
    private static readonly Color Ink = new(0.16f, 0.12f, 0.08f);
    private static readonly Color PaperEdge = new(0.36f, 0.27f, 0.17f);

    private PanelContainer _sheet = null!;
    private ScrollContainer _scroll = null!;
    private RichTextLabel _text = null!;
    private MissionMapPanel? _missionMap;
    private double _refresh;

    public GameSession Session { get; set; } = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        OffsetTop = TouchScale.On ? 0 : Hud.TopBarHeight; // with the mouse the top bar stays usable over the paper
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        var sheet = _sheet = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        sheet.AddThemeStyleboxOverride("panel", Look.PaperSheet(Margin));
        // Scrolls when the orders are longer than the window is high.
        _scroll = Ui.Scroll();
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scroll.AddChild(_text);
        _text.AddThemeColorOverride("default_color", Ink);
        _text.AddThemeFontSizeOverride("normal_font_size", TouchScale.On ? 16 : 17);
        _text.AddThemeFontSizeOverride("bold_font_size", TouchScale.On ? 16 : 17);
        // The orders on the left, the mission map beside them.
        var columns = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        columns.AddThemeConstantOverride("separation", (int)Margin);
        columns.AddChild(_scroll);
        var side = Ui.Column(8);
        side.MouseFilter = MouseFilterEnum.Ignore;
        columns.AddChild(side);
        if (Session.Mission is not null)
        {
            _missionMap = new MissionMapPanel { Session = Session };
            side.AddChild(_missionMap);
        }
        bool fi = Session.Language == "fi";
        var close = Ui.TouchButton(TouchScale.On ? fi ? "Sulje" : "Close" : fi ? "Sulje (B)" : "Close (B)", Close);
        close.SizeFlagsVertical = SizeFlags.ShrinkEnd | SizeFlags.Expand;
        Ui.Highlight(close);
        side.AddChild(close);
        sheet.AddChild(columns);
        AddChild(sheet);
    }

    private static float Margin => TouchScale.On ? 14 : 30;

    /// <summary>The orders on the left, the mission map and the close button beside them, clear of the notch.</summary>
    private void Fit()
    {
        var safe = TouchScale.Screen(GetViewport()).Safe;
        var room = TouchScale.On ? new Vector2(safe.W, safe.H) : new Vector2(safe.W, Size.Y - 40);
        float height = room.Y - 2 * Margin;
        float mapSide = Mathf.Clamp(Mathf.Min(height - 40 - 56, room.X * 0.42f), 150, 640);
        float width = Mathf.Min(760, room.X - mapSide - 3 * Margin);
        _scroll.CustomMinimumSize = new Vector2(width, height);
        if (_missionMap is not null)
            _missionMap.CustomMinimumSize = new Vector2(mapSide, mapSide + 40);
        var size = new Vector2(width + mapSide + 3 * Margin, room.Y);
        _sheet.Size = size;
        _sheet.Position = new Vector2(safe.X + (safe.W - size.X) / 2, TouchScale.On ? safe.Y : 20);
    }

    public void Open()
    {
        if (Session.Mission is null)
            return;
        _text.Text = Build();
        _built = Signature();
        _scroll.ScrollVertical = 0;
        Visible = true;
        Fit();
    }

    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
    }

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        Fit();
        if ((_refresh -= delta) > 0)
            return;
        _refresh = 0.5;
        // Rebuilt only when something on it changed, so the reader's scroll position stays put.
        var signature = Signature();
        if (signature == _built)
            return;
        _built = signature;
        _text.Text = Build();
    }

    private string _built = "";

    private string Signature() =>
        $"{Session.Tracker?.DoneCount}/{Session.Tracker?.VisibleCount}/{Session.Tracker?.Result}/{Session.OwnUnits.Count(u => u.IsOutOfAction)}/{Session.Messages.Count}/{Session.CardUnits.Count()}";

    private string Build()
    {
        var mission = Session.Mission!;
        string lang = Session.Language;
        bool fi = lang == "fi";
        var sb = new StringBuilder();
        sb.Append("[font_size=32][b]").Append(Escape(mission.Title.In(lang))).Append("[/b][/font_size]\n");
        sb.Append("[i]").Append(Escape(mission.Date.In(lang))).Append("[/i]\n\n");
        sb.Append("[font_size=19][b]").Append(fi ? "Tavoitteet" : "Objectives").Append("[/b][/font_size]\n");
        foreach (var (text, done) in MissionPaper.Objectives(Session.Tracker!, lang))
            sb.Append("  ").Append(done ? "☑ " : "☐ ").Append(Escape(text)).Append('\n');
        if (Session.Tracker!.Result is { } success)
            sb.Append("[b]").Append(success ? (fi ? "TEHTÄVÄ SUORITETTU" : "MISSION ACCOMPLISHED") : (fi ? "TEHTÄVÄ EPÄONNISTUI" : "MISSION FAILED")).Append("[/b]\n");
        sb.Append('\n').Append(MarkdownLite.ToBbcode(mission.Briefing.In(lang))).Append("\n\n");
        if (Session.Messages.Count > 0)
        {
            // What has come in since: the mission's messages, with the game time they came.
            sb.Append("[font_size=19][b]").Append(fi ? "Viestit" : "Messages").Append("[/b][/font_size]\n");
            foreach (var message in Session.Messages)
            {
                long seconds = message.Tick / Nmf.Sim.SimConstants.TicksPerSecond;
                sb.Append("  ").Append($"{seconds / 60}:{seconds % 60:00} ").Append(Escape(message.Text.In(lang))).Append('\n');
            }
            sb.Append('\n');
        }
        sb.Append("[font_size=19][b]").Append(fi ? "Joukkue" : "Platoon").Append("[/b][/font_size]\n");
        foreach (var squad in Session.CardUnits.GroupBy(u => u.Squad).OrderBy(g => g.Key))
        {
            sb.Append("[b]").Append(Escape(Session.SquadName(squad.Key, lang))).Append("[/b]\n");
            foreach (var unit in squad)
            {
                string line = Escape(MissionPaper.RosterLine(unit, w => w.NameIn(lang), lang));
                sb.Append("  ").Append(unit.IsOutOfAction ? "[s]" + line + "[/s]" : line).Append('\n');
            }
        }
        if (!TouchScale.On)
            sb.Append("\n[right][i]").Append(fi ? "B / Esc — sulje" : "B / Esc — close").Append("[/i][/right]");
        return sb.ToString();
    }

    private static string Escape(string text) => text.Replace("[", "[lb]");
}
