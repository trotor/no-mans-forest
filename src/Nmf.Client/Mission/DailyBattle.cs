using System.Globalization;
using Nmf.Content.Missions;

namespace Nmf.Client.Mission;

/// <summary>
/// The day's battle (spec 2026-12-26-daily-battle-design §2): worked out from the date alone, so that everybody with the same
/// version has the same one without a server.
/// </summary>
public sealed record DailyBattle(DateOnly Date, string Mission, ulong Seed)
{
    /// <summary>The missions that are never twice the same take turns; null when there are none.</summary>
    public static DailyBattle? On(DateOnly date, IReadOnlyList<MissionLoader.Entry> missions)
    {
        var turns = missions.Where(m => m.Spec is { Debug: false, Variation: not null }).Select(m => m.Id).Order(StringComparer.Ordinal).ToList();
        if (turns.Count == 0)
            return null;
        // The bits of the day well mixed (SplitMix64): neighbouring days have nothing in common.
        ulong z = unchecked((ulong)date.DayNumber * 0x9E3779B97F4A7C15UL);
        z = unchecked((z ^ z >> 30) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ z >> 27) * 0x94D049BB133111EBUL);
        return new DailyBattle(date, turns[date.DayNumber % turns.Count], (z ^ z >> 31) % ChallengeCode.MaxSeed + 1);
    }

    /// <summary>The day this battle is of: today, or yesterday when it went on past midnight; null for any other battle.</summary>
    public static DailyBattle? Of(string mission, ulong seed, DateOnly today, IReadOnlyList<MissionLoader.Entry> missions) =>
        new[] { today, today.AddDays(-1) }.Select(day => On(day, missions)).FirstOrDefault(d => d?.Mission == mission && d.Seed == seed);

    public static string DateText(DateOnly date, string language) =>
        date.ToString(language == "fi" ? "d.M.yyyy" : "d MMM yyyy", CultureInfo.InvariantCulture);
}

/// <summary>What became of a day's battle: the first one fought to its end.</summary>
public sealed record DailyResult(string Mission, ulong Seed, MissionResult Result);

/// <summary>A result as a message to a friend (spec 2026-12-26-daily-battle-design §4).</summary>
public static class ResultText
{
    /// <summary>"tehtävä suoritettu, 9:12".</summary>
    public static string Outcome(MissionResult result, string language) => language == "fi"
        ? $"{(result.Success ? "tehtävä suoritettu" : "tehtävä epäonnistui")}, {result.TimeText}"
        : $"mission {(result.Success ? "accomplished" : "failed")}, {result.TimeText}";

    /// <param name="day">The day whose battle it was; null for any other.</param>
    public static string Message(string title, MissionResult result, DateOnly? day, string? code, string language)
    {
        bool fi = language == "fi";
        string head = "No Man's Forest" + (day is not { } date ? "" : $" – {(fi ? "päivän taistelu" : "battle of the day")} {DailyBattle.DateText(date, language)}");
        string text = $"{head}\n{title}: {Outcome(result, language)}\n{MissionProgress.LossesText(result.OwnKilled, result.OwnWounded, language)}";
        return code is null ? text : $"{text}\n{(fi ? "Haaste" : "Challenge")}: {code}";
    }
}
