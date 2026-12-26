using Nmf.Client.Mission;
using Nmf.Client.Saves;
using Nmf.Content.Missions;

namespace Nmf.Client;

public enum StartAction { Resume, StartOver, Play, Daily, Campaign, Missions, Settings, Support, Quit }

/// <summary>Whether the save can be gone on with, and if not, why.</summary>
public enum SaveState { Fits, OtherVersion, OtherPlatoon }

/// <summary>One button of the start page; the detail is the smaller line under the title.</summary>
/// <param name="Id">The mission or the campaign it is about.</param>
public sealed record StartButton(StartAction Action, string Title, string Detail, bool Primary = false, string? Id = null);

/// <summary>
/// What the start page offers (spec 2026-12-25-touch-ui-tips-design §7): one highlighted button that gets the player into the
/// forest, whatever has been played, and the rest. Nothing is shown greyed: what cannot be done has no button.
/// </summary>
public static class StartPage
{
    /// <param name="save">The save to go on with (<see cref="SaveChoice"/>).</param>
    /// <param name="campaign">The campaign to play when every mission is won.</param>
    /// <param name="today">For the battle of the day; it waits until some mission is won, so that a new player has one clear way in.</param>
    /// <param name="shop">The package has a shop: the game can be supported.</param>
    /// <param name="computer">Not a phone or a tablet: there the system closes the game.</param>
    public static IReadOnlyList<StartButton> Buttons(SavedGame? save, SaveState state, IReadOnlyList<MissionLoader.Entry> missions, MissionProgress progress,
        (string Id, string Title)? campaign, string language, bool computer, DateOnly today, bool shop = false)
    {
        bool fi = language == "fi";
        var buttons = new List<StartButton>();
        if (First(save, state, missions, progress, campaign, fi, language) is { } first)
            buttons.Add(first);
        if (progress.AnyWon && DailyBattle.On(today, missions) is { } daily)
            buttons.Add(new StartButton(StartAction.Daily, fi ? "Päivän taistelu" : "Battle of the day", DailyDetail(daily, progress.DailyOf(today), missions, language), buttons.Count == 0));
        buttons.Add(new StartButton(StartAction.Missions, fi ? "Kampanja ja tehtävät" : "Campaign and missions", "", buttons.Count == 0));
        buttons.Add(new StartButton(StartAction.Settings, fi ? "Asetukset" : "Settings", ""));
        if (shop)
            buttons.Add(new StartButton(StartAction.Support, fi ? "Tue peliä" : "Support", ""));
        if (computer)
            buttons.Add(new StartButton(StartAction.Quit, fi ? "Lopeta" : "Quit", ""));
        return buttons;
    }

    private static string DailyDetail(DailyBattle battle, DailyResult? done, IReadOnlyList<MissionLoader.Entry> missions, string language)
    {
        string mission = done?.Mission ?? battle.Mission;
        string title = missions.FirstOrDefault(m => m.Id == mission)?.Spec?.Title.In(language) ?? mission;
        return $"{title} · {(done is null ? language == "fi" ? "ei vielä pelattu" : "not played yet" : ResultText.Outcome(done.Result, language))}";
    }

    /// <summary>Why a save can no longer be gone on with; null when it can.</summary>
    public static string? Unfit(SaveState state, string language) => (state, language == "fi") switch
    {
        (SaveState.Fits, _) => null,
        (SaveState.OtherVersion, true) => "Peli on päivittynyt: tallennus ei enää kelpaa",
        (SaveState.OtherVersion, false) => "The game has been updated: the save no longer fits",
        (_, true) => "Joukkue on muuttunut tallennuksen jälkeen",
        (_, false) => "The platoon has changed since the save",
    };

    private static StartButton? First(SavedGame? save, SaveState state, IReadOnlyList<MissionLoader.Entry> missions, MissionProgress progress,
        (string Id, string Title)? campaign, bool fi, string language)
    {
        if (save is not null && missions.FirstOrDefault(m => m.Id == save.Mission)?.Spec is { } spec)
        {
            string title = spec.Title.In(language);
            if (state == SaveState.Fits)
                return new StartButton(StartAction.Resume, fi ? "Jatka" : "Continue", $"{title} · {save.TimeText}", true, save.Mission);
            return new StartButton(StartAction.StartOver, fi ? $"Aloita {title} alusta" : $"Start {title} over", Unfit(state, language)!, true, save.Mission);
        }
        var next = MissionMenu.Groups(missions, debug: false, language).SelectMany(g => g.Missions)
            .FirstOrDefault(m => m.Spec is not null && progress.Of(m.Id)?.Completed != true);
        if (next?.Spec is { } mission)
            return new StartButton(StartAction.Play, fi ? "Pelaa" : "Play", mission.Title.In(language), true, next.Id);
        return campaign is { } c ? new StartButton(StartAction.Campaign, fi ? "Pelaa" : "Play", c.Title, true, c.Id) : null;
    }
}
