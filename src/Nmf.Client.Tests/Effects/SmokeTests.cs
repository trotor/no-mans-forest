using Nmf.Client;
using Nmf.Client.Effects;
using Nmf.Sim.Core;
using Nmf.Sim.Events;
using Nmf.Sim.Units;

namespace Nmf.Client.Tests.Effects;

/// <summary>Spec 2026-12-24-graphics-design §3–5.</summary>
public class SmokeTests
{
    private static GrenadeExploded Blast(int x) => new(0, 1, new Vec2(x, 500));
    private static ShotFired Shot(int shooter) => new(0, new UnitId(shooter), new Vec2(0, 0), new Vec2(3000, 0), null);

    [Fact]
    public void AnExplosion_LeavesSmoke_ThatOutlastsItsFlash_AndDriftsAway()
    {
        var fx = new CombatEffects();
        fx.Add([Blast(500)], _ => false);
        Assert.True(fx.Smoke.Count >= 4);
        double before = fx.Smoke.Average(p => p.X);
        fx.Update(CombatEffects.ExplosionSeconds + 0.1);
        fx.UpdateSmoke(2);
        Assert.Empty(fx.Active);
        Assert.NotEmpty(fx.Smoke);
        Assert.True(fx.Smoke.Average(p => p.X) > before, "the smoke does not drift downwind");
        fx.UpdateSmoke(20);
        Assert.Empty(fx.Smoke);
    }

    [Fact]
    public void Paused_TheSmokeStands()
    {
        var fx = new CombatEffects();
        fx.Add([Blast(500)], _ => false);
        var before = fx.Smoke.Select(p => (p.X, p.Y, p.Progress)).ToList();
        fx.Update(5); // real time goes on, game time does not
        fx.UpdateSmoke(0);
        Assert.Equal(before, fx.Smoke.Select(p => (p.X, p.Y, p.Progress)));
    }

    [Fact]
    public void AHiddenShootersSmoke_IsNotShown()
    {
        var fx = new CombatEffects();
        fx.Add([Shot(1)], _ => false);
        Assert.All(fx.Smoke, p => Assert.True(p.Dust && p.X == 3000, "only dust where the bullet struck"));
        fx.Add([Shot(1)], _ => true);
        Assert.Contains(fx.Smoke, p => !p.Dust && p.X == 0);
    }

    [Fact]
    public void ALongFight_KeepsTheSmokeInBounds()
    {
        var fx = new CombatEffects();
        fx.Add(Enumerable.Range(0, 2_000).Select(i => (SimEvent)Blast(i)), _ => true);
        Assert.Equal(CombatEffects.MaxSmoke, fx.Smoke.Count);
    }

    [Theory]
    [InlineData("1942-07-14 03:10", false, Weather.Mist)]
    [InlineData("1942-07-14 13:00", false, Weather.Clear)]
    [InlineData("1943-01-27 15:40", true, Weather.Snowfall)]
    [InlineData("1943-01-27 05:00", true, Weather.Snowfall)]
    [InlineData(null, false, Weather.Clear)]
    public void TheWeather_IsOfTheSeasonAndTheHour(string? start, bool winter, Weather expected) =>
        Assert.Equal(expected, WeatherChoice.For(start is null ? null : DateTime.Parse(start, System.Globalization.CultureInfo.InvariantCulture), winter));

    [Fact]
    public void Fog_IsDrawnInAnySeason() =>
        Assert.All([true, false], winter => Assert.Equal(Weather.Fog, WeatherChoice.For(new DateTime(1942, 7, 14, 3, 10, 0), winter, fog: true)));

    [Fact]
    public void WeatherAndWind_AreOnUnlessTurnedOff()
    {
        Assert.True(GameSettings.FromJson("{}").Weather);
        Assert.False(GameSettings.FromJson((new GameSettings() with { Weather = false }).ToJson()).Weather);
    }
}
