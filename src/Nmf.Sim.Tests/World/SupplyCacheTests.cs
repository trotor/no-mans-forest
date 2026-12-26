using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Events;
using Nmf.Sim.Tests.Combat;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;
using Nmf.Sim.World;

namespace Nmf.Sim.Tests.World;

/// <summary>Spec 2026-12-26-surprises-design §1 and §3.</summary>
public class SupplyCacheTests
{
    private static Vec2 M(int x, int y) => new(x * 100 + 50, y * 100 + 50);

    private static List<SimEvent> Run(Simulation sim, int ticks = 10) => Enumerable.Range(0, ticks).SelectMany(_ => sim.Step()).ToList();

    [Fact]
    public void Each_man_takes_his_share_once_and_the_first_gets_the_mortar_its_shells()
    {
        var sim = new Simulation(new GridMap(60, 60, ["none"]), 1);
        var grenade = new GrenadeDef("m32", "M/32", 2, 0, 0, 3_000, 500, 900, 80);
        var first = sim.SpawnUnit(Side.Blue, M(12, 10), 8, TestWeapons.Rifle(), grenade: grenade);
        var second = sim.SpawnUnit(Side.Blue, M(40, 10), 8, TestWeapons.Rifle());
        var enemy = sim.SpawnUnit(Side.Red, M(10, 14), 8);
        enemy.FirePolicy = FirePolicy.HoldFire;
        first.FirePolicy = FirePolicy.HoldFire;
        second.FirePolicy = FirePolicy.HoldFire;
        var mortar = sim.AddMortarSupport(new MortarSupport(Side.Blue, first.Id, 5, 0, 0));
        first.Magazines = second.Magazines = 1;
        first.Grenades = 0;
        var cache = sim.AddCache(new SupplyCache("cache", Side.Blue, M(10, 10), 2, 1, 4, []));
        ulong before = StateHash.Compute(sim);
        var opened = Assert.Single(Run(sim).OfType<CacheOpened>());
        Assert.Equal((first.Id, 4), (opened.Finder, opened.Shells));
        Assert.Equal((3, 1, 9), (first.Magazines, first.Grenades, mortar.Rounds));
        Assert.Equal(1, second.Magazines); // too far off
        Assert.Equal(0, enemy.Magazines); // not his
        Assert.NotEqual(before, StateHash.Compute(sim));
        second.Position = M(8, 10);
        Assert.Empty(Run(sim, 40).OfType<CacheOpened>());
        Assert.Equal((3, 3, 9), (first.Magazines, second.Magazines, mortar.Rounds)); // no second helping
        Assert.Equal(2, cache.Served.Count);
    }

    [Fact]
    public void A_sketch_marks_the_enemy_where_he_is_now_but_does_not_show_him()
    {
        var map = new GridMap(120, 60, ["none"]);
        for (int y = 0; y < 60; y++)
            map[new CellCoord(60, y)] = new CellData(0, 400, 255, 255, 0, CellData.Impassable);
        var sim = new Simulation(map, 1);
        sim.SpawnUnit(Side.Blue, M(10, 10), 8, TestWeapons.Rifle());
        var enemy = sim.SpawnUnit(Side.Red, M(100, 30), 8);
        var fallen = sim.SpawnUnit(Side.Red, M(100, 34), 8);
        fallen.Wound = WoundLevel.Dead;
        sim.AddCache(new SupplyCache("camp", Side.Blue, M(10, 10), 0, 0, 0, [enemy.Id, fallen.Id]));
        Assert.Equal(1, Assert.Single(Run(sim).OfType<CacheOpened>()).Marked);
        var contact = sim.Knowledge(Side.Blue).Get(enemy.Id)!;
        Assert.Equal((ContactLevel.LastKnown, M(100, 30)), (contact.Level, contact.Position));
        Assert.Equal(ContactLevel.Unknown, sim.Knowledge(Side.Blue).LevelOf(fallen.Id));
    }

    [Fact]
    public void Fog_dims_day_night_and_flares()
    {
        var sim = new Simulation(new GridMap(60, 60, ["none"]), 1);
        ulong clear = StateHash.Compute(sim);
        sim.SetFog(true);
        Assert.Equal(60, sim.LightAt(M(10, 10)));
        Assert.Equal(100, sim.LightPct); // no darker to look at
        Assert.NotEqual(clear, StateHash.Compute(sim));
        sim.SetLight(LightLevel.Night);
        Assert.Equal(15, sim.LightAt(M(10, 10)));
    }
}
