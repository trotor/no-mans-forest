using System.Text.RegularExpressions;
using Nmf.Content.Missions;

namespace Nmf.Client.Mission;

/// <summary>
/// A battle in ten letters (spec 2026-12-26-daily-battle-design §3): the mission, the seed and the version of the game, with a
/// check against slips. A friend who types it in, or pastes the whole message, gets the same battle.
/// </summary>
/// <param name="Mission">Ten bits of the mission's id.</param>
/// <param name="Version">Ten bits of the rules and the content.</param>
public sealed partial record ChallengeCode(int Mission, ulong Seed, int Version)
{
    /// <summary>New battles are drawn from 1 to this, so that any of them fits a code.</summary>
    public const ulong MaxSeed = (1UL << 20) - 1;

    private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // no I, L, O or U: easily taken for others

    /// <summary>"ABCDE-FGHJK"; null when the seed is of the old, longer kind.</summary>
    public static string? For(string mission, ulong seed, string build) =>
        seed is 0 or > MaxSeed ? null : new ChallengeCode(Short(mission), seed, Short(build)).ToString();

    public override string ToString()
    {
        ulong body = (ulong)Mission << 30 | Seed << 10 | (uint)Version;
        ulong all = body << 10 | (uint)Check(body);
        var text = new char[10];
        for (int i = 9; i >= 0; i--, all >>= 5)
            text[i] = Letters[(int)(all & 31)];
        return $"{new string(text, 0, 5)}-{new string(text, 5, 5)}";
    }

    /// <summary>The codes in a text, whatever is written round them.</summary>
    public static IEnumerable<ChallengeCode> In(string text) =>
        Candidates().Matches(text).Select(m => Read(m.Groups[1].Value + m.Groups[2].Value)).OfType<ChallengeCode>();

    public bool IsOf(string mission) => Mission == Short(mission);
    public bool FitsBuild(string build) => Version == Short(build);

    private static ChallengeCode? Read(string ten)
    {
        ulong all = 0;
        foreach (char c in ten.ToUpperInvariant())
        {
            int value = Letters.IndexOf(c switch { 'I' or 'L' => '1', 'O' => '0', _ => c });
            if (value < 0)
                return null;
            all = all << 5 | (uint)value;
        }
        ulong body = all >> 10, seed = body >> 10 & MaxSeed;
        return (int)(all & 1023) == Check(body) && seed > 0 ? new ChallengeCode((int)(body >> 30), seed, (int)(body & 1023)) : null;
    }

    // Each place a code may begin, the next one also inside the last: a word before the code must not swallow its first half.
    [GeneratedRegex(@"(?<![0-9A-Za-z])(?=([0-9A-Za-z]{5})[-\u2010-\u2015\s]?([0-9A-Za-z]{5})(?![0-9A-Za-z]))")]
    private static partial Regex Candidates();

    private static int Check(ulong body)
    {
        uint hash = 2166136261;
        for (int i = 0; i < 5; i++, body >>= 8)
            hash = (hash ^ (byte)body) * 16777619;
        return Fold(hash);
    }

    private static int Short(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
            hash = (hash ^ c) * 16777619;
        return Fold(hash);
    }

    private static int Fold(uint hash) => (int)((hash ^ hash >> 10 ^ hash >> 20) & 1023);
}

/// <summary>What a text given as a challenge comes to.</summary>
/// <param name="Mission">Null: no code in it, or one of a mission this game does not have.</param>
public sealed record Challenge(ChallengeCode? Code, MissionLoader.Entry? Mission, bool OtherVersion)
{
    public static Challenge Read(string text, IReadOnlyList<MissionLoader.Entry> missions, string build)
    {
        var codes = ChallengeCode.In(text).Select(code => new Challenge(code, missions.FirstOrDefault(m => m.Spec is { Debug: false } && code.IsOf(m.Id)),
            !code.FitsBuild(build))).ToList();
        return codes.FirstOrDefault(c => c.Mission is not null) ?? codes.FirstOrDefault() ?? new Challenge(null, null, false);
    }

    /// <summary>What the page says of it; empty before anything is written.</summary>
    public string Text(string written, string language)
    {
        bool fi = language == "fi";
        if (Mission?.Spec is { } mission)
            return mission.Title.In(language) + (!OtherVersion ? "" : fi
                ? "\nKaverin peli on eri versiota: taistelu voi poiketa hänen taistelustaan."
                : "\nYour friend's game is of another version: the battle may differ from theirs.");
        if (Code is not null)
            return fi ? "Tätä tehtävää ei ole pelissäsi. Päivitä peli." : "Your game does not have this mission. Update the game.";
        return written.Trim().Length == 0 ? "" : fi ? "Tekstissä ei ole kelvollista koodia." : "There is no valid code in the text.";
    }
}
