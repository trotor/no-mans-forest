using Nmf.Cli;

namespace Nmf.Content.Tests;

/// <summary>The plain player's battles on the shipped missions (spec 2026-12-26-campaign-initiative-design §3).</summary>
public class MissionProbeTests
{
    [Theory]
    [InlineData("vastaisku", null, null)]
    [InlineData("latu", 536, 490)]
    public void The_new_missions_play_to_their_end_and_the_same_each_time(string mission, int? x, int? y)
    {
        MissionRun Play() => Assert.Single(MissionProbe.Run(Path.Combine(CoreContentTests.RepoRoot(), "content"), mission, 1, 20, new StringWriter(),
            x is { } gx && y is { } gy ? (gx, gy) : null, vary: true));
        var run = Play();
        Assert.NotNull(run.Result); // won or lost is for the probe over many seeds to tell
        Assert.InRange(run.RedOut, 3, run.RedCount); // there was a fight
        Assert.Equal(run, Play());
    }
}
