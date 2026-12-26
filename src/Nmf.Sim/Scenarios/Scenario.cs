using Nmf.Sim.AI;

namespace Nmf.Sim.Scenarios;

/// <summary>A simulation plus the scripted behaviours that drive it.</summary>
public sealed class Scenario
{
    internal Scenario(Simulation sim, IReadOnlyList<PatrolBehavior> patrols, IReadOnlyList<EnemyCommander>? commanders = null)
    {
        Sim = sim;
        Patrols = patrols;
        Commanders = commanders ?? [];
    }

    public Simulation Sim { get; }
    /// <summary>The ground before the mission's things were set on it.</summary>
    public World.GridMap BareMap { get => _bare ?? Sim.Map; internal init => _bare = value; }
    private readonly World.GridMap? _bare;
    public IReadOnlyList<PatrolBehavior> Patrols { get; }
    public IReadOnlyList<EnemyCommander> Commanders { get; }

    private readonly List<SearchBehavior> _searches = [];

    /// <summary>Search parties a mission event sent out (spec 2026-10-10-alertness-design §5).</summary>
    public IReadOnlyList<SearchBehavior> Searches => _searches;

    internal void AddSearch(SearchBehavior search) => _searches.Add(search);

    /// <summary>Runs scripted behaviours; call once before every <see cref="Simulation.Step"/>.</summary>
    public void Tick()
    {
        foreach (var patrol in Patrols)
            patrol.Tick(Sim);
        foreach (var search in _searches)
            search.Tick(Sim);
        foreach (var commander in Commanders)
            commander.Tick(Sim);
    }
}
