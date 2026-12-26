namespace Nmf.Client;

/// <summary>Where the mission being started was chosen.</summary>
public enum LaunchSource
{
    /// <summary>The command line (also <c>--campaign-play</c>): all its options apply, screenshots and demos too.</summary>
    CommandLine,
    /// <summary>The menu, the campaign view or a restart: of the command line only the window, the touch view and the language still apply.</summary>
    InGame,
}

public static class LaunchArgs
{
    public static string[] Effective(string[] commandLine, LaunchSource source) => source == LaunchSource.CommandLine
        ? commandLine
        : commandLine.Where(a => a.StartsWith("--window=", StringComparison.Ordinal) || a.StartsWith("--lang=", StringComparison.Ordinal)
                                 || a.StartsWith("--touch", StringComparison.Ordinal) || a.StartsWith("--safe=", StringComparison.Ordinal)).ToArray();

    /// <summary><c>--campaign-play=id</c>: straight into that campaign's next mission.</summary>
    public static string? CampaignPlay(string[] commandLine) =>
        commandLine.Where(a => a.StartsWith("--campaign-play=", StringComparison.Ordinal)).Select(a => a["--campaign-play=".Length..]).FirstOrDefault();

    /// <summary>The seed of demos and screenshots: the same picture every time.</summary>
    public const ulong FixedSeed = 1942;

    /// <summary>Each game its own seed (spec 2026-12-24-variation-design §1), unless <c>--seed=n</c> gives one or it is for a picture.</summary>
    public static ulong Seed(string[] commandLine, bool automated, Func<ulong> draw)
    {
        foreach (var arg in commandLine)
            if (arg.StartsWith("--seed=", StringComparison.Ordinal) && ulong.TryParse(arg["--seed=".Length..], out ulong seed))
                return seed;
        return automated ? FixedSeed : draw();
    }
}
