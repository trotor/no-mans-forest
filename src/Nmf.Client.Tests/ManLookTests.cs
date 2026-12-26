using Nmf.Client.Campaign;
using Nmf.Content.Campaigns;
using Nmf.Content.Missions;
using Nmf.Sim;
using Nmf.Sim.Core;
using Nmf.Sim.Units;
using Nmf.Sim.World;

namespace Nmf.Client.Tests;

/// <summary>Spec 2026-12-26-tips-design §2. The names here are nobody else's: the looks are shared by all the tests.</summary>
public class ManLookTests
{
    private static string Core()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "core", "missions")))
                return Path.Combine(dir.FullName, "content", "core");
        throw new DirectoryNotFoundException("content/core");
    }

    [Fact]
    public void A_given_name_is_shown_with_the_rank_and_changes_no_fight()
    {
        UnitNames.Looks = new Dictionary<string, ManLook> { ["Alik. Looktest"] = new("Väinölä", 5), ["Sotm. Facetest"] = new(null, 2) };
        try
        {
            var sim = new Simulation(new GridMap(20, 20, ["none"]), 1);
            var named = sim.SpawnUnit(Side.Blue, new Vec2(50, 50), 7);
            ulong plain = StateHash.Compute(sim);
            named.Name = "Alik. Looktest";
            ulong before = StateHash.Compute(sim);
            Assert.Equal("Alik. Väinölä", UnitNames.Of(named, 0));
            Assert.Equal(5, UnitNames.Face(named, 0));
            Assert.Equal("Alik. Looktest", named.Name);
            Assert.Equal(before, StateHash.Compute(sim));
            Assert.True(plain != 0);

            var faced = sim.SpawnUnit(Side.Blue, new Vec2(150, 50), 7);
            faced.Name = "Sotm. Facetest";
            Assert.Equal(("Sotm. Facetest", 2), (UnitNames.Of(faced, 9), UnitNames.Face(faced, 9)));
            var other = sim.SpawnUnit(Side.Blue, new Vec2(250, 50), 7);
            other.Name = "Sotm. Othertest";
            Assert.Equal(("Sotm. Othertest", 1), (UnitNames.Of(other, 9), UnitNames.Face(other, 9)));
            Assert.StartsWith("Alik. Väinölä:", CampaignText.Report([new ManReport("Alik. Looktest", 10, ManStatus.Fit, 1, 1, Nmf.Sim.Combat.WoundLevel.None, 1, 1)], "fi")[0]);
        }
        finally
        {
            UnitNames.Looks = new Dictionary<string, ManLook>();
        }
    }

    [Theory]
    [InlineData("  Väinölä ", "Väinölä")]
    [InlineData("von  Döbeln", "von\u00A0Döbeln")]
    [InlineData("Aa\nBb\t", "AaBb")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    [InlineData("Pitkänimismäki-Virtanen", "Pitkänimismäki")]
    public void What_is_typed_is_made_fit_to_show(string? typed, string? shown) => Assert.Equal(shown, new ManLook(typed).Cleaned().Name);

    [Fact]
    public void The_settings_keep_the_looks_and_drop_what_is_broken()
    {
        var kept = GameSettings.FromJson(new GameSettings { Men = { ["Sotm. Aho"] = new("Eetu", 3), ["Sotm. Laine"] = new(null, 99), ["Sotm. Mäki"] = new(" ") } }.ToJson());
        Assert.Equal(new ManLook("Eetu", 3), Assert.Single(kept.Men).Value);
        Assert.Empty(GameSettings.FromJson("""{"Men": null}""").Men);
        Assert.Empty(GameSettings.FromJson("""{"Men": {"Sotm. Aho": null}}""").Men);
        Assert.Empty(GameSettings.FromJson("{}").Men);
    }

    [Fact]
    public void The_men_are_the_platoon_and_those_of_the_missions_once_each()
    {
        var men = ManLook.Men([CampaignLoader.Load(Path.Combine(Core(), "campaigns", "jatkosota"))], MissionLoader.LoadAll(Path.Combine(Core(), "missions")));
        Assert.Equal("Kers. Lehto", men[0]);
        Assert.Contains("Sotm. Vainio", men);
        Assert.DoesNotContain("Luutn. Saarinen", men); // the pilot
        Assert.Equal(men.Count, men.Distinct().Count());
    }

    [Fact]
    public void The_support_button_is_only_where_there_is_a_shop()
    {
        IReadOnlyList<StartButton> Buttons(bool shop) => StartPage.Buttons(null, SaveState.Fits, [], new(), null, "fi", false, new DateOnly(2026, 12, 27), shop);
        Assert.DoesNotContain(Buttons(false), b => b.Action == StartAction.Support);
        Assert.Equal("Tue peliä", Buttons(true)[^1].Title);
    }

    [Theory]
    [InlineData("fi")]
    [InlineData("en")]
    public void The_credits_name_those_who_ask_for_it(string language)
    {
        string text = Credits.Text(language);
        foreach (string owed in new[] { "OpenStreetMap", "openstreetmap.org/copyright", "ODbL", "ASTER GDEM", "Copernicus Sentinel", "ESA WorldCover", "CC BY 4.0", "Free Firearm Sound Library" })
            Assert.Contains(owed, text);
        Assert.Contains("Antoine Aubry", Credits.Libraries);
        Assert.Contains("Permission is hereby granted", Credits.Libraries);
    }
}
