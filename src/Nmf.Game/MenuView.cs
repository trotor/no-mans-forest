using System;
using System.Collections.Generic;
using Godot;
using Nmf.Client.Mission;
using Nmf.Content.Missions;

namespace Nmf.Game;

/// <summary>The mission menu (spec 2026-09-26-mission-menu-design §3): the missions with what has been done in each, the language, quit.</summary>
public partial class MenuView : CanvasLayer
{
    public IReadOnlyList<MissionLoader.Entry> Missions { get; set; } = [];
    /// <summary>The testbeds too, in a group of their own (--debug).</summary>
    public bool Debug { get; set; }
    public MissionProgress Progress { get; set; } = new();
    public string Language { get; set; } = "en";
    public Action<string, string>? MissionChosen { get; set; }
    public Action? SettingsPressed { get; set; }
    public Action<string>? LanguageChosen { get; set; }
    /// <summary>The campaigns, each with its saved state (null: never started).</summary>
    public IReadOnlyList<(Nmf.Content.Campaigns.CampaignSpec Spec, Nmf.Client.Campaign.CampaignState? Saved)> Campaigns { get; set; } = [];
    public Action<string, string>? CampaignChosen { get; set; }
    /// <summary>The mission left half-way, if there is one (spec 2026-12-24-save-design), and why it cannot be gone on with, if so.</summary>
    public Nmf.Client.Saves.SavedGame? Saved { get; set; }
    public bool SavedStale { get; set; }
    public Action? ResumePressed { get; set; }
    /// <summary>Why the last chosen mission could not start, if it could not.</summary>
    public string? Error { get; set; }

    private VBoxContainer _list = null!, _campaigns = null!;
    private Label _title = null!, _subtitle = null!, _missionsHeading = null!;
    private Button _quit = null!, _fi = null!, _en = null!, _settings = null!;

    public override void _Ready()
    {
        var root = new Control { Theme = Hud.BuildTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        var background = new ColorRect { Color = new Color(0.09f, 0.1f, 0.07f) };
        background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(background);

        var paper = new PanelContainer();
        paper.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.93f, 0.9f, 0.8f), BorderColor = new Color(0.35f, 0.3f, 0.2f),
            BorderWidthLeft = 3, BorderWidthTop = 3, BorderWidthRight = 3, BorderWidthBottom = 3,
            ContentMarginLeft = 36, ContentMarginRight = 36, ContentMarginTop = 28, ContentMarginBottom = 28,
        });
        paper.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        paper.GrowHorizontal = Control.GrowDirection.Both;
        paper.GrowVertical = Control.GrowDirection.Both;
        paper.CustomMinimumSize = new Vector2(720, 0);
        root.AddChild(paper);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        paper.AddChild(column);
        _title = Ink(column, 44);
        _subtitle = Ink(column, 18);
        column.AddChild(new HSeparator());
        if (Error is { } error)
        {
            var problem = Ink(column, 16);
            problem.AddThemeColorOverride("font_color", new Color(0.6f, 0.12f, 0.08f));
            problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            problem.CustomMinimumSize = new Vector2(640, 0);
            problem.Text = error;
        }
        _campaigns = new VBoxContainer();
        _campaigns.AddThemeConstantOverride("separation", 8);
        column.AddChild(_campaigns);
        _missionsHeading = Ink(column, 22);
        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", 8);
        column.AddChild(_list);
        column.AddChild(new HSeparator());

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _fi = new Button { Text = "Suomi", ToggleMode = true, FocusMode = Control.FocusModeEnum.None };
        _en = new Button { Text = "English", ToggleMode = true, FocusMode = Control.FocusModeEnum.None };
        _fi.Pressed += () => SetLanguage("fi");
        _en.Pressed += () => SetLanguage("en");
        row.AddChild(_fi);
        row.AddChild(_en);
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _settings = new Button { FocusMode = Control.FocusModeEnum.None };
        _settings.Pressed += () => SettingsPressed?.Invoke();
        row.AddChild(_settings);
        _quit = new Button { FocusMode = Control.FocusModeEnum.None };
        _quit.Pressed += () => GetTree().Quit();
        row.AddChild(_quit);
        column.AddChild(row);
        Fill();
    }

    private void SetLanguage(string language)
    {
        Language = language;
        LanguageChosen?.Invoke(language);
        Fill();
    }

    private void Fill()
    {
        bool fi = Language == "fi";
        _title.Text = "No Man's Forest";
        _subtitle.Text = fi ? "Jatkosota — ryhmätaktiikkaa Karjalan metsissä" : "Continuation War — squad tactics in the Karelian forest";
        _missionsHeading.Text = fi ? "Tehtävät" : "Missions";
        _quit.Text = fi ? "Lopeta" : "Quit";
        _settings.Text = fi ? "Asetukset" : "Settings";
        _fi.SetPressedNoSignal(fi);
        _en.SetPressedNoSignal(!fi);
        foreach (var list in new[] { _list, _campaigns })
            foreach (var child in list.GetChildren())
            {
                list.RemoveChild(child); // gone from the layout at once, freed at the end of the frame
                child.QueueFree();
            }
        if (Saved is { } saved0 && MissionTitle(saved0.Mission) is { } savedTitle)
        {
            var resume = new Button
            {
                FocusMode = Control.FocusModeEnum.None, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(640, 58), Disabled = SavedStale,
                Text = saved0.MenuText(savedTitle, Language) + (!SavedStale ? "" : fi ? " · joukkue on muuttunut, ei voi jatkaa" : " · the platoon has changed, cannot go on"),
            };
            resume.Pressed += () => ResumePressed?.Invoke();
            _campaigns.AddChild(resume);
        }
        if (Campaigns.Count > 0)
        {
            Ink(_campaigns, 22).Text = fi ? "Kampanja" : "Campaign";
            foreach (var (spec, saved) in Campaigns)
            {
                string id = spec.Id;
                var button = new Button
                {
                    FocusMode = Control.FocusModeEnum.None, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(640, 54),
                    Text = Nmf.Client.Campaign.CampaignText.MenuButton(spec, saved, MissionTitle, Language),
                };
                button.Pressed += () => CampaignChosen?.Invoke(id, Language);
                _campaigns.AddChild(button);
            }
        }
        foreach (var group in Nmf.Client.Mission.MissionMenu.Groups(Missions, Debug, Language))
        {
            var heading = Ink(_list, 20);
            heading.Text = group.Heading;
            foreach (var entry in group.Missions)
                AddMission(entry, fi);
        }
        if (Missions.Count == 0)
            Ink(_list, 18).Text = fi ? "Tehtäviä ei löytynyt (content/core/missions)." : "No missions found (content/core/missions).";
    }

    private void AddMission(MissionLoader.Entry entry, bool fi)
    {
        {
            string id = entry.Id;
            var button = new Button
            {
                FocusMode = Control.FocusModeEnum.None, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(640, 70),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            if (entry.Spec is { } spec)
            {
                button.Text = $"{spec.Title.In(Language)}\n{spec.Date.In(Language)}\n{Progress.StatusText(id, Language)}";
                button.Pressed += () => MissionChosen?.Invoke(id, Language);
            }
            else
            {
                button.Text = $"{id}\n{(fi ? "Tehtävää ei voi ladata: " : "Cannot load: ")}{entry.Error}";
                button.Disabled = true;
            }
            _list.AddChild(button);
        }
    }

    private Nmf.Sim.Mission.Localized? MissionTitle(string id)
    {
        foreach (var entry in Missions)
            if (entry.Id == id)
                return entry.Spec?.Title;
        return null;
    }

    private static Label Ink(Container parent, int size)
    {
        var label = new Label();
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(0.15f, 0.12f, 0.08f));
        label.AddThemeConstantOverride("outline_size", 0);
        parent.AddChild(label);
        return label;
    }
}
