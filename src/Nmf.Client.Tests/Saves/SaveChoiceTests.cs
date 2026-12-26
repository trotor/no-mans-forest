using Nmf.Client.Mission;
using Nmf.Client.Saves;

namespace Nmf.Client.Tests.Saves;

/// <summary>Spec 2026-12-25-touch-ui-tips-design §8: which save "Jatka" goes on with, and whether it still can.</summary>
public class SaveChoiceTests
{
    private static readonly DateTime Noon = new(2026, 12, 25, 12, 0, 0);

    private static SavedGame Save(string mission, DateTime at, string? campaign = null, string? build = null) =>
        new(SavedGame.CurrentFormat, mission, 1, 10_000, "h", at, [], [], [], 1, campaign, Build: build);

    private static MissionProgress Won(string mission, DateTime at)
    {
        var progress = new MissionProgress();
        progress.Record(mission, new MissionResult(true, 60, 0, 0, 1, 1, 1), at);
        return progress;
    }

    [Fact]
    public void The_games_own_save_goes_first()
    {
        var auto = Save("hylky", Noon);
        var own = Save("iskuosasto", Noon.AddHours(1));
        Assert.Same(auto, SaveChoice.Of(auto, own, new MissionProgress()));
        Assert.Same(own, SaveChoice.Of(null, own, new MissionProgress()));
        Assert.Null(SaveChoice.Of(null, null, new MissionProgress()));
    }

    [Fact]
    public void A_mission_won_since_is_not_offered_again()
    {
        var own = Save("iskuosasto", Noon);
        Assert.Null(SaveChoice.Of(null, own, Won("iskuosasto", Noon.AddMinutes(5))));
        Assert.Same(own, SaveChoice.Of(null, own, Won("iskuosasto", Noon.AddMinutes(-5)))); // begun again after winning it
        Assert.Same(own, SaveChoice.Of(null, own, Won("hylky", Noon.AddMinutes(5))));
        var inCampaign = Save("iskuosasto", Noon, campaign: "jatkosota");
        Assert.Same(inCampaign, SaveChoice.Of(null, inCampaign, Won("iskuosasto", Noon.AddMinutes(5))));
    }

    [Fact]
    public void When_it_was_won_is_kept_in_the_file()
    {
        var back = MissionProgress.FromJson(Won("iskuosasto", Noon).ToJson());
        Assert.Equal(Noon, back.Of("iskuosasto")!.WonAt);
        back.Record("iskuosasto", new MissionResult(false, 60, 7, 0, 1, 0, 1), Noon.AddDays(1));
        Assert.Equal(Noon, back.Of("iskuosasto")!.WonAt); // lost later: still won then
    }

    [Fact]
    public void A_save_of_another_build_does_not_fit_and_one_without_a_build_may()
    {
        Assert.True(Save("m", Noon, build: "a").FitsBuild("a"));
        Assert.False(Save("m", Noon, build: "a").FitsBuild("b"));
        Assert.True(Save("m", Noon).FitsBuild("b"));
        Assert.Equal("a", SavedGame.FromJson(Save("m", Noon, build: "a").ToJson())!.Build);
        Assert.Equal("8:20", Save("m", Noon).TimeText);
    }
}
