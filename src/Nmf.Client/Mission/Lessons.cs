using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.Orders;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;

namespace Nmf.Client.Mission;

/// <summary>
/// The tips of a guided battle (spec 2026-12-26-first-battle-design §3). Which one is due is worked out from the game as it
/// stands, never remembered: a save gone on with is at the right tip, and a player who goes his own way is not held back.
/// </summary>
public static class Lessons
{
    /// <summary>How near a place counts as there.</summary>
    public const int ReachedCm = 1_500;

    /// <summary>The tip to show now; null when there are none (left), or the battle is over.</summary>
    public static LessonSpec? Current(GameSession session)
    {
        if (session.Mission?.Lessons is not { Count: > 0 } lessons || session.Tracker?.Result is not null)
            return null;
        int next = 0;
        // An order given cannot be taken back: it settles everything before it, too.
        for (int i = 0; i < lessons.Count; i++)
            if (IsOrder(lessons[i]) && Done(session, lessons[i]))
                next = i + 1;
        while (next < lessons.Count && Done(session, lessons[next]))
            next++;
        return next < lessons.Count ? lessons[next] : null;
    }

    public static string Text(LessonSpec lesson, bool touch, string language) => (touch ? lesson.Touch : lesson.Mouse).In(language);

    /// <summary>The squad the tip asks to select, by its number; null when it is about something else.</summary>
    public static int? SquadToSelect(GameSession session, LessonSpec? lesson) =>
        lesson is { Done: LessonDone.Selected } ? Men(session, lesson.Squad).FirstOrDefault()?.Squad : null;

    /// <summary>The place a tip is about: its own, or for fire and attack the nearest enemy we know of; null when none.</summary>
    public static Vec2? Place(GameSession session, LessonSpec? lesson)
    {
        if (lesson?.At is { } at)
            return at;
        if (lesson?.Done is not (LessonDone.OrderedFire or LessonDone.OrderedAttack) || MenAt(session, lesson) is not { } men)
            return null;
        return session.Sim.Units.Where(u => u.Side != session.PlayerSide && !u.IsOutOfAction).OrderBy(u => u.Id.Value)
            .Select(u => session.Knowledge.Get(u.Id)).Where(c => c is { Level: >= ContactLevel.LastKnown })
            .Select(c => (Vec2?)c!.Position).MinBy(p => (p!.Value - men).LengthSquared);
    }

    /// <summary>Where the men are whom the tip is for: the middle of those still in action.</summary>
    public static Vec2? MenAt(GameSession session, LessonSpec lesson)
    {
        var men = Men(session, lesson.Squad).Where(m => !m.IsOutOfAction).ToList();
        return men.Count == 0 ? null : new Vec2((int)men.Average(m => m.Position.X), (int)men.Average(m => m.Position.Y));
    }

    private static bool IsOrder(LessonSpec lesson) => lesson.Done is LessonDone.OrderedMove or LessonDone.OrderedFire or LessonDone.OrderedAttack;

    private static bool Done(GameSession session, LessonSpec lesson)
    {
        var men = Men(session, lesson.Squad).ToList();
        if (men.Count > 0 && men.All(m => m.IsOutOfAction))
            return true; // nobody left to do it
        return lesson.Done switch
        {
            LessonDone.Selected => session.SelectedSquad is { } squad && men.Any(m => m.Squad == squad),
            LessonDone.Objective => session.Tracker?.IsDone(lesson.Objective!) == true,
            LessonDone.Contact => session.Sim.Units.Any(u => u.Side != session.PlayerSide && session.Knowledge.LevelOf(u.Id) >= ContactLevel.LastKnown),
            LessonDone.Reached => men.Any(m => !m.IsOutOfAction && (m.Position - lesson.To!.Value).LengthSquared <= (long)ReachedCm * ReachedCm),
            LessonDone.OrderedFire or LessonDone.OrderedAttack when AllSeenToFall(session) => true, // nobody left to do it to
            _ => session.GivenOrders().Any(o => o.Issuer == session.PlayerSide && Is(o.Order, lesson.Done) && men.Any(m => IsFor(o.Order, m.Id))),
        };
    }

    /// <summary>Every enemy known of lies fallen, the one with the papers among them: it is time to search him.</summary>
    private static bool AllSeenToFall(GameSession session)
    {
        var known = session.Sim.Units.Where(u => u.Side != session.PlayerSide && session.Knowledge.LevelOf(u.Id) >= ContactLevel.LastKnown).ToList();
        var wanted = session.Mission!.Objectives.Select(o => o.Item).Where(i => i is not null).ToHashSet();
        return known.All(u => u.IsOutOfAction) && known.Any(u => u.Items.Any(i => wanted.Contains(i.Id)));
    }

    /// <summary>A planned attack goes in the name of one man but is an order to all in it.</summary>
    private static bool IsFor(Order order, UnitId man) => order is PlannedAttackOrder { Plan: var plan }
        ? plan.StrikeTeam.Contains(man) || plan.FireTeam.Any(f => f.Man == man)
        : order.Unit == man;

    private static bool Is(Order order, LessonDone kind) => kind switch
    {
        LessonDone.OrderedMove => order is MoveOrder,
        LessonDone.OrderedFire => order is FireAtOrder or AreaFireOrder or PlannedAttackOrder or AssaultOrder,
        _ => order is PlannedAttackOrder or AssaultOrder,
    };

    private static IEnumerable<Unit> Men(GameSession session, string? squad)
    {
        var names = session.Mission!.Player.Where(p => squad is null || p.Squad == squad).Select(p => p.Name).ToHashSet();
        return session.OwnUnits.Where(u => u.Name is { } name && names.Contains(name));
    }
}
