using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Events;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;

namespace Nmf.Sim.World;

/// <summary>
/// Something left in the forest for one side to find (spec 2026-12-26-surprises-design §1): each of its men who comes by takes his share
/// once; the first of them also gets the mortar its shells and the side what is drawn on the enemy's sketch.
/// </summary>
public sealed class SupplyCache(string id, Side side, Vec2 at, int magazines, int grenades, int shells, IReadOnlyList<UnitId> marks)
{
    public const int ReachCm = 800;

    private readonly SortedSet<int> _served = [];

    public string Id { get; } = id;
    public Side Side { get; } = side;
    public Vec2 At { get; } = at;
    public int Magazines { get; } = magazines;
    public int Grenades { get; } = grenades;
    public int Shells { get; } = shells;
    /// <summary>Enemies marked on a sketch found here.</summary>
    public IReadOnlyList<UnitId> Marks { get; } = marks;
    public bool Opened => _served.Count > 0;
    /// <summary>The men who have taken their share, by id.</summary>
    public IReadOnlyCollection<int> Served => _served;

    internal void Update(Simulation sim, long tick, List<SimEvent> events)
    {
        foreach (var man in sim.Units)
        {
            if (man.Side != Side || man.IsOutOfAction || man.Stranded || man.MoraleState == MoraleState.Broken || _served.Contains(man.Id.Value)
                || (man.Position - At).LengthSquared > (long)ReachCm * ReachCm)
                continue;
            if (!Opened)
                Open(sim, man, tick, events);
            _served.Add(man.Id.Value);
            man.Magazines += Math.Min(Magazines, LootSystem.MagazineRoom(man));
            if (man.GrenadeType is not null)
                man.Grenades += Math.Min(Grenades, Math.Max(0, CombatRules.MaxGrenadesFor(man) - man.Grenades));
        }
    }

    private void Open(Simulation sim, Unit finder, long tick, List<SimEvent> events)
    {
        var mortar = Shells > 0 ? sim.MortarSupports.FirstOrDefault(m => m.Side == Side) : null;
        mortar?.AddRounds(Shells);
        int marked = 0;
        foreach (var id in Marks)
        {
            if (sim.FindUnit(id) is not { IsOutOfAction: false } enemy)
                continue;
            var contact = sim.Knowledge(Side).GetOrAdd(id);
            if (contact.Level >= ContactLevel.LastKnown)
                continue; // seen already: better than a sketch
            contact.Level = ContactLevel.LastKnown;
            contact.Position = enemy.Position;
            contact.LastUpdateTick = tick;
            events.Add(new ContactChanged(tick, Side, id, ContactLevel.LastKnown, contact.Position));
            marked++;
        }
        events.Add(new CacheOpened(tick, Side, Id, finder.Id, Magazines, Grenades, mortar is null ? 0 : Shells, marked));
    }
}
