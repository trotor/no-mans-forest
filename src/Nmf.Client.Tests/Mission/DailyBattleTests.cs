using Nmf.Client.Mission;
using Nmf.Client.Saves;
using Nmf.Content.Missions;

namespace Nmf.Client.Tests.Mission;

/// <summary>Spec 2026-12-26-daily-battle-design, by the missions the game ships.</summary>
public class DailyBattleTests
{
    private static readonly IReadOnlyList<MissionLoader.Entry> Missions = MissionLoader.LoadAll(Folder());
    private static readonly DateOnly Day = new(2026, 12, 27);
    private const string Build = "0123456789abcdef-aaaa-bbbb";

    private static string Folder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "core", "missions")))
                return Path.Combine(dir.FullName, "content", "core", "missions");
        throw new DirectoryNotFoundException("content/core/missions");
    }

    private static MissionResult Result(bool success = true, int seconds = 552) => new(success, seconds, 1, 2, 5, 2, 2);

    [Fact]
    public void The_same_day_is_the_same_battle_and_each_day_another()
    {
        var year = Enumerable.Range(0, 365).Select(i => DailyBattle.On(Day.AddDays(i), Missions)!).ToList();
        Assert.Equal(year[0], DailyBattle.On(Day, Missions.Reverse().ToList()));
        Assert.All(year, d => Assert.InRange(d.Seed, 1ul, ChallengeCode.MaxSeed));
        Assert.Equal(365, year.Select(d => d.Seed).Distinct().Count());
        Assert.Equal(["hylky", "iskuosasto", "latu", "vastaisku"], year.Select(d => d.Mission).Distinct().Order()); // not the taught battle, nor a testbed
        Assert.NotEqual(year[0].Mission, year[1].Mission);
        Assert.Null(DailyBattle.On(Day, []));
        // What players have been given stays: a change here is a change of the day's battle for everybody.
        Assert.Equal(new DailyBattle(Day, "hylky", 677108), year[0]);
    }

    [Fact]
    public void A_battle_is_known_as_the_days_also_past_midnight()
    {
        var battle = DailyBattle.On(Day, Missions)!;
        Assert.Equal(battle, DailyBattle.Of(battle.Mission, battle.Seed, Day, Missions));
        Assert.Equal(battle, DailyBattle.Of(battle.Mission, battle.Seed, Day.AddDays(1), Missions));
        Assert.Null(DailyBattle.Of(battle.Mission, battle.Seed, Day.AddDays(2), Missions));
        Assert.Null(DailyBattle.Of(battle.Mission, battle.Seed + 1, Day, Missions));
    }

    [Fact]
    public void The_first_battle_fought_out_is_the_days_result_and_is_kept()
    {
        var battle = DailyBattle.On(Day, Missions)!;
        var progress = new MissionProgress();
        Assert.True(progress.RecordDaily(battle, Result(false)));
        Assert.False(progress.RecordDaily(battle, Result(true)));
        var back = MissionProgress.FromJson(progress.ToJson());
        Assert.Equal(new DailyResult(battle.Mission, battle.Seed, Result(false)), back.DailyOf(Day));
        Assert.Null(back.DailyOf(Day.AddDays(1)));
        Assert.Empty(MissionProgress.FromJson("""{"Missions": {}}""").Daily); // from before there were any
        Assert.Empty(MissionProgress.FromJson("""{"Missions": {}, "Daily": {"2026-12-27": null}}""").Daily);
        Assert.Empty(MissionProgress.FromJson("""{"Missions": {}, "Daily": null}""").Daily);
    }

    [Theory]
    [InlineData(1ul)]
    [InlineData(1942ul)]
    [InlineData(ChallengeCode.MaxSeed)]
    public void A_code_gives_the_same_battle_back(ulong seed)
    {
        string code = ChallengeCode.For("hylky", seed, Build)!;
        Assert.Matches("^[0-9A-HJKMNP-TV-Z]{5}-[0-9A-HJKMNP-TV-Z]{5}$", code);
        foreach (string written in new[] { code, code.ToLowerInvariant(), code.Replace("-", ""), code.Replace('-', ' '), $" {code}\n", code.Replace('0', 'O').Replace('1', 'l') })
        {
            var challenge = Challenge.Read(written, Missions, Build);
            Assert.Equal(("hylky", seed, false), (challenge.Mission?.Id, challenge.Code!.Seed, challenge.OtherVersion));
        }
    }

    [Fact]
    public void Every_mission_has_a_code_of_its_own() =>
        Assert.Equal(Missions.Count, Missions.Select(m => ChallengeCode.For(m.Id, 7, Build)).Distinct().Count());

    [Fact]
    public void A_slip_is_noticed()
    {
        string code = ChallengeCode.For("hylky", 123_456, Build)!;
        int taken = 0;
        for (int i = 0; i < code.Length; i++)
            foreach (char c in "0123456789ABCDEFGHJKMNPQRSTVWXYZ")
                if (code[i] != '-' && c != code[i] && Challenge.Read(code[..i] + c + code[(i + 1)..], Missions, Build).Mission is not null)
                    taken++;
        Assert.InRange(taken, 0, 2); // of 310
    }

    [Fact]
    public void Old_long_seeds_have_no_code()
    {
        Assert.Null(ChallengeCode.For("hylky", ChallengeCode.MaxSeed + 1, Build));
        Assert.Null(ChallengeCode.For("hylky", 0, Build));
    }

    [Theory]
    [InlineData("fi")]
    [InlineData("en")]
    public void The_whole_message_can_be_pasted(string language)
    {
        string code = ChallengeCode.For("iskuosasto", 99, Build)!;
        string message = ResultText.Message("Iskuosasto", Result(), Day, code, language);
        Assert.Equal(("iskuosasto", 99ul), (Challenge.Read(message, Missions, Build).Mission?.Id, Challenge.Read(message, Missions, Build).Code!.Seed));
        Assert.NotNull(Challenge.Read($"Kokee tätä {code} pelata, kaveri", Missions, Build).Mission);
    }

    [Fact]
    public void The_message_reads_as_agreed()
    {
        Assert.Equal("No Man's Forest – päivän taistelu 27.12.2026\nHylky: tehtävä suoritettu, 9:12\n1 kaatunut, 2 haavoittunutta\nHaaste: ABCDE-FGHJK",
            ResultText.Message("Hylky", Result(), Day, "ABCDE-FGHJK", "fi"));
        Assert.Equal("No Man's Forest\nThe Wreck: mission failed, 9:12\n1 killed, 2 wounded", ResultText.Message("The Wreck", Result(false), null, null, "en"));
    }

    [Fact]
    public void What_the_page_says_of_a_text()
    {
        string code = ChallengeCode.For("hylky", 5, Build)!;
        string Say(string text, IReadOnlyList<MissionLoader.Entry>? missions = null, string build = Build) => Challenge.Read(text, missions ?? Missions, build).Text(text, "fi");
        Assert.Equal("Hylky", Say(code));
        Assert.StartsWith("Hylky\nKaverin peli on eri versiota", Say(code, build: "another"));
        Assert.Equal("Tätä tehtävää ei ole pelissäsi. Päivitä peli.", Say(code, []));
        Assert.Equal("Tekstissä ei ole kelvollista koodia.", Say("moi"));
        Assert.Equal("", Say("  "));
    }

    [Fact]
    public void A_save_remembers_that_the_battle_was_chosen()
    {
        var save = new SavedGame(SavedGame.CurrentFormat, "hylky", 5, 10, "h", new DateTime(2026, 12, 27), [], [], [], 1, Fixed: true);
        Assert.True(SavedGame.FromJson(save.ToJson())!.Fixed);
        Assert.False(SavedGame.FromJson((save with { Fixed = false }).ToJson().Replace(",\"Fixed\":false", ""))!.Fixed);
    }
}
