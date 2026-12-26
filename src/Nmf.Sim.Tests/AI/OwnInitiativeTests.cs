using Nmf.Sim.AI;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Events;
using Nmf.Sim.Orders;
using Nmf.Sim.Tests.Combat;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;
using Nmf.Sim.World;

namespace Nmf.Sim.Tests.AI;

/// <summary>Spec 2026-12-26-campaign-initiative-design §2: what the player's men do without being told.</summary>
public class OwnInitiativeTests
{
    private const int Second = SimConstants.TicksPerSecond;

    private static Vec2 M(int x, int y) => new(x * 100 + 50, y * 100 + 50);

    private static Unit Man(Simulation sim, int x, int y, bool initiative = true, WeaponDef? weapon = null)
    {
        var man = sim.SpawnUnit(Side.Blue, M(x, y), 8, weapon ?? TestWeapons.Rifle());
        man.OwnInitiative = initiative;
        return man;
    }

    private static void Run(Simulation sim, int ticks, Func<bool>? until = null)
    {
        for (int i = 0; i < ticks && until?.Invoke() != true; i++)
            sim.Step();
    }

    private static void ShotAt(Simulation sim, Unit man) => MoraleSystem.AddSuppression(sim, man, 60, sim.Tick, [], M(100, 30));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_run_broken_off_goes_on_once_it_is_quiet(bool initiative)
    {
        var sim = new Simulation(new GridMap(120, 60, ["none"]), 3);
        var man = Man(sim, 10, 30, initiative);
        sim.Submit(Side.Blue, new MoveOrder(man.Id, M(60, 30), MoveMode.Run));
        Run(sim, 2 * Second);
        ShotAt(sim, man);
        Run(sim, 2 * Second);
        Assert.Null(man.MoveTarget); // down, and he stays there while it is fresh
        Run(sim, 60 * Second, () => (man.Position - M(60, 30)).LengthSquared < 200 * 200);
        Assert.Equal(initiative, (man.Position - M(60, 30)).LengthSquared < 200 * 200);
        Assert.Null(man.ResumeTo);
    }

    [Fact]
    public void From_the_cover_he_ran_to_he_goes_on_as_well()
    {
        var map = new GridMap(60, 20, ["none"]);
        map[new CellCoord(13, 10)] = new CellData(0, 120, 255, 255, 0, CellData.Impassable);
        var sim = new Simulation(map, 1);
        var man = Man(sim, 10, 10);
        sim.Submit(Side.Blue, new MoveOrder(man.Id, M(40, 14), MoveMode.Auto));
        sim.Step();
        MoraleSystem.AddSuppression(sim, man, 40, sim.Tick, [], M(38, 10));
        Run(sim, Second, () => man.TakingCover);
        Assert.True(man.TakingCover);
        Assert.Equal(M(40, 14), man.ResumeTo);
        Run(sim, 60 * Second, () => man.Position == M(40, 14));
        Assert.Equal(M(40, 14), man.Position);
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("stance")]
    [InlineData("fire")]
    [InlineData("area")]
    [InlineData("move")]
    public void Any_new_order_takes_the_place_of_going_on(string kind)
    {
        var sim = new Simulation(new GridMap(120, 60, ["none"]), 3);
        var man = Man(sim, 10, 30);
        var enemy = sim.SpawnUnit(Side.Red, M(100, 30), 8);
        sim.Submit(Side.Blue, new MoveOrder(man.Id, M(60, 30), MoveMode.Run));
        Run(sim, 2 * Second);
        ShotAt(sim, man);
        Run(sim, Second);
        Assert.NotNull(man.ResumeTo);
        sim.Submit(Side.Blue, kind switch
        {
            "stop" => new StopOrder(man.Id),
            "stance" => new SetStanceOrder(man.Id, Stance.Prone),
            "fire" => new FireAtOrder(man.Id, enemy.Id),
            "area" => new AreaFireOrder(man.Id, M(90, 30)),
            _ => new MoveOrder(man.Id, M(12, 40)),
        });
        sim.Step();
        Assert.Null(man.ResumeTo);
    }

    [Fact]
    public void Told_to_stop_he_does_not_go_on()
    {
        var sim = new Simulation(new GridMap(120, 60, ["none"]), 3);
        var man = Man(sim, 10, 30);
        sim.Submit(Side.Blue, new MoveOrder(man.Id, M(60, 30), MoveMode.Run));
        Run(sim, 2 * Second);
        ShotAt(sim, man);
        Run(sim, Second);
        Assert.Equal(M(60, 30), man.ResumeTo);
        sim.Submit(Side.Blue, new StopOrder(man.Id));
        Run(sim, 30 * Second);
        Assert.True(man.Position.X < M(25, 30).X);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_medic_goes_to_a_wounded_man_further_off(bool initiative)
    {
        var sim = new Simulation(new GridMap(120, 60, ["none"]), 3);
        var medic = Man(sim, 10, 30, initiative);
        sim.SetSpecialty(medic, Specialty.Medic);
        var hurt = Man(sim, 55, 30, initiative);
        hurt.Wound = WoundLevel.Serious;
        Run(sim, 90 * Second, () => hurt.Bandaged);
        Assert.Equal(initiative, hurt.Bandaged);
    }

    [Fact]
    public void Not_into_fire()
    {
        var sim = new Simulation(new GridMap(120, 60, ["none"]), 3);
        var medic = Man(sim, 10, 30);
        sim.SetSpecialty(medic, Specialty.Medic);
        var hurt = Man(sim, 55, 30);
        hurt.Wound = WoundLevel.Serious;
        for (int s = 0; s < 20; s++)
        {
            ShotAt(sim, hurt);
            Run(sim, Second);
        }
        Assert.Null(medic.FirstAidTarget);
    }

    /// <summary>A gunner at rest, a rifleman told to go forward, and an enemy behind him who has just fired and is out of sight.</summary>
    private static (Simulation Sim, Unit Gunner, Unit Mover, Unit Enemy) Cover(bool initiative, MoveMode mode)
    {
        var sim = new Simulation(new GridMap(160, 80, ["none"]), 3);
        var gunner = Man(sim, 10, 10, initiative, TestWeapons.Smg() with { Class = WeaponClass.Lmg, RangeCm = 30_000, SpareMagazines = 6 });
        var mover = Man(sim, 20, 60, initiative);
        var enemy = sim.SpawnUnit(Side.Red, M(80, 10), 8, TestWeapons.Rifle());
        enemy.FirePolicy = FirePolicy.HoldFire;
        enemy.Wound = WoundLevel.None;
        sim.Submit(Side.Blue, new MoveOrder(mover.Id, M(70, 60), mode));
        sim.Step();
        var contact = sim.Knowledge(Side.Blue).GetOrAdd(enemy.Id);
        contact.Level = ContactLevel.LastKnown;
        contact.Position = enemy.Position;
        contact.LastUpdateTick = sim.Tick;
        contact.LastFireTick = sim.Tick;
        return (sim, gunner, mover, enemy);
    }

    [Theory]
    [InlineData(true, MoveMode.Auto, true)]
    [InlineData(false, MoveMode.Auto, false)]
    [InlineData(true, MoveMode.Sneak, false)] // the player wants it quiet
    public void The_machine_gun_covers_a_friend_who_goes_forward(bool initiative, MoveMode mode, bool covers)
    {
        var (sim, gunner, mover, enemy) = Cover(initiative, mode);
        Assert.Equal(covers, SoldierBrain.ChooseCoverFire(sim, gunner, sim.Tick) == enemy.Position);
        Assert.Null(SoldierBrain.ChooseCoverFire(sim, mover, sim.Tick)); // a rifleman saves his rounds
    }

    /// <summary>The whole way through the game's step: he starts by himself, fires, and is done once nobody has fired there for a while.</summary>
    [Fact]
    public void The_idle_gunner_starts_covering_and_ends_it_by_himself()
    {
        // A wall between them: he knows where the enemy fired from but does not see him.
        var map = new GridMap(160, 80, ["none"]);
        for (int y = 0; y < 30; y++)
            map[new CellCoord(70, y)] = new CellData(0, 250, 255, 255, 0, CellData.Impassable);
        var sim = new Simulation(map, 3);
        var gunner = Man(sim, 10, 10, true, TestWeapons.Smg() with { Class = WeaponClass.Lmg, RangeCm = 30_000, SpareMagazines = 6 });
        var mover = Man(sim, 20, 60);
        var enemy = sim.SpawnUnit(Side.Red, M(80, 10), 8);
        sim.Submit(Side.Blue, new MoveOrder(mover.Id, M(60, 60), MoveMode.Auto));
        sim.Step();
        var contact = sim.Knowledge(Side.Blue).GetOrAdd(enemy.Id);
        contact.Level = ContactLevel.LastKnown;
        contact.Position = M(60, 10); // where he fired from: before the wall
        contact.LastUpdateTick = contact.LastFireTick = sim.Tick;
        int before = gunner.Ammo + 1000 * gunner.Magazines;
        Run(sim, 5 * Second, () => gunner.CoverFireUntil > 0);
        Assert.Equal(M(60, 10), gunner.AreaTarget);
        Run(sim, 40 * Second);
        Assert.True(gunner.Ammo + 1000 * gunner.Magazines < before, "he never fired");
        Assert.Equal((null, 0L), (gunner.AreaTarget, gunner.CoverFireUntil));
    }

    [Fact]
    public void Told_to_hold_fire_he_stops_covering()
    {
        var sim = new Simulation(new GridMap(160, 80, ["none"]), 3);
        var gunner = Man(sim, 10, 10, true, TestWeapons.Smg() with { Class = WeaponClass.Lmg, RangeCm = 30_000, SpareMagazines = 6 });
        gunner.AreaTarget = M(80, 10);
        gunner.CoverFireUntil = sim.Tick + 60 * Second;
        sim.Submit(Side.Blue, new SetFirePolicyOrder(gunner.Id, FirePolicy.HoldFire));
        Run(sim, 5);
        Assert.Null(gunner.AreaTarget);
    }

    [Fact]
    public void Nobody_covers_against_a_man_silent_for_long()
    {
        var (sim, gunner, _, enemy) = Cover(true, MoveMode.Auto);
        Assert.Null(SoldierBrain.ChooseCoverFire(sim, gunner, sim.Knowledge(Side.Blue).Get(enemy.Id)!.LastFireTick + CombatRules.CoverFireMemoryTicks + 1));
    }

    [Fact]
    public void The_covering_fire_ends_by_itself_and_the_players_own_does_not()
    {
        var sim = new Simulation(new GridMap(160, 80, ["none"]), 3);
        var gunner = Man(sim, 10, 10, true, TestWeapons.Smg() with { Class = WeaponClass.Lmg, RangeCm = 30_000, SpareMagazines = 6 });
        gunner.AreaTarget = M(80, 10);
        gunner.CoverFireUntil = sim.Tick + Second;
        Run(sim, 2 * Second);
        Assert.Null(gunner.AreaTarget);
        gunner.AreaTarget = M(80, 10);
        gunner.CoverFireUntil = sim.Tick + Second;
        sim.Submit(Side.Blue, new AreaFireOrder(gunner.Id, M(70, 10)));
        Run(sim, 2 * Second);
        Assert.Equal(M(70, 10), gunner.AreaTarget);
    }

    [Fact]
    public void What_he_means_to_do_is_in_the_state_hash()
    {
        var sim = new Simulation(new GridMap(40, 40, ["none"]), 3);
        var man = Man(sim, 10, 10);
        ulong before = StateHash.Compute(sim);
        man.ResumeTo = M(20, 20);
        ulong resume = StateHash.Compute(sim);
        man.CoverFireUntil = 40;
        ulong cover = StateHash.Compute(sim);
        man.OwnInitiative = false;
        Assert.Equal(4, new[] { before, resume, cover, StateHash.Compute(sim) }.Distinct().Count());
    }
}
