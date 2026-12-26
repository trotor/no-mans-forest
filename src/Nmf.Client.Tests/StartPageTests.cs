using Nmf.Client.Mission;
using Nmf.Client.Saves;
using Nmf.Content.Missions;

namespace Nmf.Client.Tests;

/// <summary>Spec 2026-12-25-touch-ui-tips-design §7, by the missions the game ships.</summary>
public class StartPageTests
{
    private static readonly IReadOnlyList<MissionLoader.Entry> Missions = MissionLoader.LoadAll(Folder());

    private static string Folder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "core", "missions")))
                return Path.Combine(dir.FullName, "content", "core", "missions");
        throw new DirectoryNotFoundException("content/core/missions");
    }

    private static readonly SavedGame Save = new(SavedGame.CurrentFormat, "hylky", 1, 10_000, "h", new DateTime(2026, 12, 25), [], [], [], 1);

    private static MissionProgress Won(params string[] missions)
    {
        var progress = new MissionProgress();
        foreach (string mission in missions)
            progress.Record(mission, new MissionResult(true, 60, 0, 0, 1, 1, 1));
        return progress;
    }

    private static IReadOnlyList<StartButton> Buttons(SavedGame? save = null, SaveState state = SaveState.Fits, MissionProgress? progress = null, string language = "fi", bool computer = false) =>
        StartPage.Buttons(save, state, Missions, progress ?? new MissionProgress(), ("jatkosota", "Jatkosota"), language, computer);

    [Fact]
    public void The_first_time_play_is_the_first_mission()
    {
        var buttons = Buttons();
        Assert.Equal([StartAction.Play, StartAction.Missions, StartAction.Settings], buttons.Select(b => b.Action));
        Assert.Equal(new StartButton(StartAction.Play, "Pelaa", "Ensimmäinen taistelu", true, "ensitaistelu"), buttons[0]);
        Assert.Equal("iskuosasto", Buttons(progress: Won("ensitaistelu"))[0].Id);
        Assert.Equal("hylky", Buttons(progress: Won("ensitaistelu", "iskuosasto"))[0].Id);
    }

    [Fact]
    public void With_every_mission_won_play_is_the_campaign()
    {
        var real = Missions.Where(m => m.Spec is { Debug: false }).Select(m => m.Id).ToArray();
        Assert.Equal(new StartButton(StartAction.Campaign, "Pelaa", "Jatkosota", true, "jatkosota"), Buttons(progress: Won(real))[0]);
        var none = StartPage.Buttons(null, SaveState.Fits, Missions, Won(real), null, "fi", computer: false);
        Assert.Equal((StartAction.Missions, true), (none[0].Action, none[0].Primary));
    }

    [Fact]
    public void A_mission_left_half_way_is_gone_on_with()
    {
        var buttons = Buttons(Save);
        Assert.Equal(new StartButton(StartAction.Resume, "Jatka", "Hylky · 8:20", true, "hylky"), buttons[0]);
        Assert.DoesNotContain(buttons, b => b.Action == StartAction.Play);
        Assert.Equal("Continue", Buttons(Save, language: "en")[0].Title);
    }

    /// <summary>The app updates itself while a mission is saved: it can be started over, and the page says why.</summary>
    [Theory]
    [InlineData(SaveState.OtherVersion, "Peli on päivittynyt: tallennus ei enää kelpaa")]
    [InlineData(SaveState.OtherPlatoon, "Joukkue on muuttunut tallennuksen jälkeen")]
    public void A_save_that_no_longer_fits_starts_the_mission_over(SaveState state, string why) =>
        Assert.Equal(new StartButton(StartAction.StartOver, "Aloita Hylky alusta", why, true, "hylky"), Buttons(Save, state)[0]);

    [Fact]
    public void A_save_of_a_mission_no_longer_there_is_passed_by() => Assert.Equal(StartAction.Play, Buttons(Save with { Mission = "gone" })[0].Action);

    [Fact]
    public void Only_a_computer_has_quit_and_one_button_is_highlighted()
    {
        Assert.Contains(Buttons(computer: true), b => b.Action == StartAction.Quit);
        Assert.Single(Buttons(Save, computer: true), b => b.Primary);
        Assert.Single(Buttons(), b => b.Primary);
    }

    [Fact]
    public void The_testbeds_are_never_what_play_starts() =>
        Assert.Contains(Buttons()[0].Id, Missions.Where(m => m.Spec is { Debug: false }).Select(m => m.Id));
}
