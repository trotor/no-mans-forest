using System;
using System.Collections.Generic;
using Godot;
using Nmf.Client.Mission;
using Nmf.Content.Missions;

namespace Nmf.Game;

/// <summary>The campaigns and the missions with what has been done in each (spec 2026-09-26-mission-menu-design §3), behind the start page.</summary>
public partial class MenuView : CanvasLayer
{
    public IReadOnlyList<MissionLoader.Entry> Missions { get; set; } = [];
    /// <summary>The testbeds too, in a group of their own (--debug).</summary>
    public bool Debug { get; set; }
    public MissionProgress Progress { get; set; } = new();
    public string Language { get; set; } = "en";
    public Action<string>? MissionChosen { get; set; }
    /// <summary>The campaigns, each with its saved state (null: never started).</summary>
    public IReadOnlyList<(Nmf.Content.Campaigns.CampaignSpec Spec, Nmf.Client.Campaign.CampaignState? Saved)> Campaigns { get; set; } = [];
    public Action<string>? CampaignChosen { get; set; }
    /// <summary>The player's own save, if there is one (spec 2026-12-24-save-design), and why it cannot be gone on with, if so.</summary>
    public Nmf.Client.Saves.SavedGame? Saved { get; set; }
    public string? SavedUnfit { get; set; }
    public Action? ResumePressed { get; set; }
    public Action? ChallengePressed { get; set; }
    public Action? BackPressed { get; set; }

    public override void _Ready()
    {
        Layer = 10;
        bool fi = Language == "fi";
        var sheet = new Sheet { Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Heading = fi ? "Kampanja ja tehtävät" : "Campaign and missions", CloseText = fi ? "Takaisin" : "Back", Closed = () => BackPressed?.Invoke() };
        AddChild(sheet);
        var body = sheet.Body;
        if (Saved is { } saved && MissionTitle(saved.Mission) is { } savedTitle)
        {
            string[] lines = saved.MenuText(savedTitle, Language).Split('\n', 2);
            Sheet.Item(body, lines[0], lines[1] + (SavedUnfit is { } why ? $"\n{why}" : ""), () => ResumePressed?.Invoke(), disabled: SavedUnfit is not null);
        }
        if (Campaigns.Count > 0)
        {
            Sheet.Text(body, fi ? "Kampanja" : "Campaign", 20);
            foreach (var (spec, state) in Campaigns)
            {
                string[] lines = Nmf.Client.Campaign.CampaignText.MenuButton(spec, state, MissionTitle, Language).Split('\n', 2);
                Sheet.Item(body, lines[0], lines[1], () => CampaignChosen?.Invoke(spec.Id));
            }
        }
        foreach (var group in MissionMenu.Groups(Missions, Debug, Language))
        {
            Sheet.Text(body, group.Heading, 20);
            foreach (var entry in group.Missions)
            {
                if (entry.Spec is { } spec)
                    Sheet.Item(body, spec.Title.In(Language), $"{spec.Date.In(Language)}\n{Progress.StatusText(entry.Id, Language)}", () => MissionChosen?.Invoke(entry.Id));
                else
                    Sheet.Item(body, entry.Id, (fi ? "Tehtävää ei voi ladata: " : "Cannot load: ") + entry.Error, () => { }, disabled: true);
            }
        }
        if (Missions.Count > 0)
        {
            Sheet.Text(body, fi ? "Kaverin haaste" : "A friend's challenge", 20);
            Sheet.Item(body, fi ? "Syötä haastekoodi" : "Enter a challenge code", fi ? "Sama taistelu, jonka kaverisi pelasi" : "The same battle your friend fought", () => ChallengePressed?.Invoke());
        }
        if (Missions.Count == 0)
            Sheet.Text(body, fi ? "Tehtäviä ei löytynyt (content/core/missions)." : "No missions found (content/core/missions).");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        BackPressed?.Invoke();
    }

    private Nmf.Sim.Mission.Localized? MissionTitle(string id)
    {
        foreach (var entry in Missions)
            if (entry.Id == id)
                return entry.Spec?.Title;
        return null;
    }
}
