using Nmf.Content.Missions;
using Nmf.Content.Tiled;
using Nmf.Content.Weapons;
using Nmf.Sim;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Events;
using Nmf.Sim.Mission;
using Nmf.Sim.Orders;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;

namespace Nmf.Cli;

public sealed record MissionRun(int Seed, bool? Result, long Seconds, int BlueOut, int BlueCount, int RedOut, int RedCount);

/// <summary>
/// Plays any mission headless with the plainest orders (spec 2026-12-26-campaign-initiative-design §3): the men go to one place (or stay
/// where they start), fight whatever they see by themselves, take what is to be taken from the fallen man who has it, and carry it home.
/// </summary>
public static class MissionProbe
{
    /// <param name="mortar">The radioman calls the mortar on the enemies known to the men, well clear of their own: a player who gives some orders.</param>
    /// <param name="go">Where to lie in wait, in metres; null: they stay where they start.</param>
    public static IReadOnlyList<MissionRun> Run(string contentRoot, string missionId, int seeds, int minutes, TextWriter output, (int X, int Y)? go = null,
        bool vary = false, int? traceSeed = null, bool mortar = false)
    {
        string core = Path.Combine(contentRoot, "core");
        var asWritten = MissionLoader.Load(Path.Combine(core, "missions", missionId));
        var map = TmxMapLoader.Load(Path.Combine(core, "maps", asWritten.Map + ".tmx"));
        var weapons = WeaponLoader.LoadDirectory(Path.Combine(core, "weapons"));
        var grenades = GrenadeLoader.LoadDirectory(Path.Combine(core, "grenades"));
        var tactics = Nmf.Content.Tactics.TacticLoader.LoadDirectory(Path.Combine(core, "tactics"));
        var runs = new List<MissionRun>();
        for (int seed = 1; seed <= seeds; seed++)
        {
            var spec = vary ? MissionVariation.Roll(asWritten, map, (ulong)seed) : asWritten;
            var scenario = MissionScenario.Create(map, spec, weapons, grenades, (ulong)seed, tactics);
            var sim = scenario.Sim;
            var tracker = new MissionTracker(spec, map);
            var script = new MissionEvents(spec, scenario, tracker);
            var men = sim.Units.Where(u => u.Side == Side.Blue && !u.Stranded).ToList();
            if (go is { } there)
                foreach (var (man, i) in men.Select((m, i) => (m, i)))
                    sim.Submit(Side.Blue, new MoveOrder(man.Id, new Vec2((there.X + i % 4 * 5) * 100 + 50, (there.Y + i / 4 * 5) * 100 + 50), MoveMode.Auto));
            for (long t = 0; t < (long)minutes * 60 * SimConstants.TicksPerSecond && tracker.Result is null; t++)
            {
                if (sim.Tick % (2 * SimConstants.TicksPerSecond) == 0)
                    Command(sim, spec, tracker, men);
                if (mortar && sim.Tick % (5 * SimConstants.TicksPerSecond) == 0)
                    CallMortar(sim, men);
                if (seed == traceSeed && sim.Tick % (20 * SimConstants.TicksPerSecond) == 0)
                    output.WriteLine($"  {Clock(sim.Tick)} " + string.Join(" | ", sim.Units.Where(u => !u.IsOutOfAction).Select(u =>
                        $"{(u.Side == Side.Blue ? "+" : "-")}{u.Name?.Split(' ')[^1]} {u.Position.X / 100},{u.Position.Y / 100}{(u.MoraleState == MoraleState.Steady ? "" : " " + u.MoraleState)}{(u.MoveTarget is null ? "" : "→")}")));
                scenario.Tick();
                sim.Step();
                tracker.Update(sim);
                foreach (var told in script.Tick(sim).OfType<MissionMessage>())
                    if (mortar)
                        ShellTheWayIn(sim, spec, told.Text);
            }
            var run = new MissionRun(seed, tracker.Result, sim.Tick / SimConstants.TicksPerSecond, men.Count(u => u.IsOutOfAction), men.Count,
                sim.Units.Count(u => u.Side == Side.Red && u.IsOutOfAction), sim.Units.Count(u => u.Side == Side.Red));
            runs.Add(run);
            output.WriteLine($"seed {run.Seed}: {run.Result switch { true => "won", false => "lost", null => "time out" }} at {Clock(sim.Tick)}, blue out {run.BlueOut}/{run.BlueCount}, red out {run.RedOut}/{run.RedCount}");
        }
        if (runs.Count > 0)
            output.WriteLine($"mean: won {runs.Count(r => r.Result == true)}/{runs.Count}, blue out {runs.Average(r => r.BlueOut):F1}, red out {runs.Average(r => r.RedOut):F1}, minutes {runs.Average(r => r.Seconds) / 60:F1}");
        return runs;
    }

    private static void Command(Simulation sim, MissionSpec spec, MissionTracker tracker, List<Unit> men)
    {
        var fit = men.Where(m => !m.IsOutOfAction && m.MoraleState == MoraleState.Steady).ToList();
        if (fit.Count == 0 || spec.Objectives.FirstOrDefault(o => tracker.IsVisible(o.Id) && !tracker.IsDone(o.Id)) is not { } next)
            return;
        if (next.Type == ObjectiveType.PickUp && sim.Units.FirstOrDefault(u => u.IsOutOfAction && u.Items.Any(i => i.Id == next.Item)) is { } body
            && fit.All(m => m.LootTarget != body.Id))
            sim.Submit(Side.Blue, new LootOrder(fit.OrderBy(m => (m.Position - body.Position).LengthSquared).ThenBy(m => m.Id.Value).First().Id, body.Id));
        if (next.Type == ObjectiveType.ReachZone && spec.ZoneNamed(sim.Map, next.Zone!) is { } home)
        {
            var at = new Vec2((home.Min.X + home.Max.X) / 2, (home.Min.Y + home.Max.Y) / 2);
            foreach (var man in fit.Where(m => m.MoveTarget is null && m.ResumeTo is null && (m.Position - at).LengthSquared > 1_500L * 1_500))
                sim.Submit(Side.Blue, new MoveOrder(man.Id, at, MoveMode.Auto));
        }
    }

    private const int SafeFromShellsCm = 4_500, TogetherCm = 2_000, WayInCm = 7_000;

    /// <summary>Told that a party is coming, he has the edge of the forest shelled on the side they come from.</summary>
    private static void ShellTheWayIn(Simulation sim, MissionSpec spec, Localized told)
    {
        var sent = spec.Events.FirstOrDefault(e => e.Do.Any(d => d.Text == told))?.Do.FirstOrDefault(d => d.Kind == EventActionKind.Send);
        if (sent is null || !spec.Places.TryGetValue(sent.To!, out var to) || sim.MortarSupports.FirstOrDefault(m => m.Side == Side.Blue) is not { } mortar || !mortar.Available(sim))
            return;
        var party = sim.Units.Where(u => u.Side == Side.Red && !u.IsOutOfAction && MissionScenario.SquadName(spec, sim, u) == sent.Squad).ToList();
        if (party.Count == 0)
            return;
        var way = new Vec2((int)party.Average(u => u.Position.X), (int)party.Average(u => u.Position.Y)) - to;
        long length = Math.Max(1, IntMath.Isqrt(way.LengthSquared));
        sim.Submit(Side.Blue, new FireMissionOrder(mortar.Radio, to + new Vec2((int)(way.X * WayInCm / length), (int)(way.Y * WayInCm / length)), 6));
    }

    private static void CallMortar(Simulation sim, List<Unit> men)
    {
        if (sim.MortarSupports.FirstOrDefault(m => m.Side == Side.Blue) is not { Phase: MortarPhase.Idle } mortar || !mortar.Available(sim))
            return;
        var known = sim.Knowledge(Side.Blue).Contacts.Where(c => c.Level != ContactLevel.Unknown && sim.Tick - c.LastUpdateTick < 20 * SimConstants.TicksPerSecond)
            .Select(c => c.Position).Where(at => men.Where(m => !m.IsOutOfAction).All(m => (m.Position - at).LengthSquared > (long)SafeFromShellsCm * SafeFromShellsCm))
            .ToList();
        if (known.Count >= 2 && known.MaxBy(at => known.Count(o => (o - at).LengthSquared < (long)TogetherCm * TogetherCm)) is var target)
            sim.Submit(Side.Blue, new FireMissionOrder(mortar.Radio, target, 4));
    }

    private static string Clock(long tick) => $"{tick / SimConstants.TicksPerSecond / 60}:{tick / SimConstants.TicksPerSecond % 60:00}";
}
