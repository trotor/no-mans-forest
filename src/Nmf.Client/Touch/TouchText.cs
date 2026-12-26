using Nmf.Client.Mission;
using Nmf.Sim.Combat;
using Nmf.Sim.Units;

namespace Nmf.Client.Touch;

/// <summary>A man on his squad's card: a full bar, a full bar of another colour, or an empty frame.</summary>
public enum ManBar { Fit, Wounded, Out }

/// <summary>The short words of the touch battle view (spec 2026-12-25-touch-ui-tips-design §4).</summary>
public static class TouchText
{
    public static readonly double[] Speeds = [1, 2, 4];

    /// <summary>The speed after this one, round and round; from a speed the button does not have (a keyboard's ×8), the first.</summary>
    public static double NextSpeed(double now) => Speeds[(Array.FindIndex(Speeds, s => Math.Abs(s - now) < 1e-9) + 1) % Speeds.Length];

    /// <summary>Whether the men in command may fire: the first man's, as the key that changes it goes by.</summary>
    public static string Fire(GameSession session, string language)
    {
        bool fi = language == "fi";
        return (session.OrderedFirePolicy ?? FirePolicy.FireAtWill) switch
        {
            FirePolicy.FireAtWill => fi ? "Tuli: vapaa" : "Fire: free",
            FirePolicy.ReturnFire => fi ? "Tuli: vastaa" : "Fire: return",
            _ => fi ? "Tuli: kielto" : "Fire: hold",
        };
    }

    public static ManBar Bar(Unit man) => man.IsOutOfAction ? ManBar.Out : man.Wound == WoundLevel.None ? ManBar.Fit : ManBar.Wounded;

    /// <summary>What to do next, without the "Next:" the mouse's strip begins with.</summary>
    public static string Objective(GameSession session, string language) =>
        session.Tracker is { } tracker ? MissionPaper.NextStep(tracker, language).Replace(language == "fi" ? "Seuraavaksi: " : "Next: ", "") : "";

    /// <summary>What the mouse's bar shows and this view has no room for, in the menu: the clock, the objectives, the enemy, the losses.</summary>
    public static string Counters(GameSession session, string language)
    {
        bool fi = language == "fi";
        var t = session.GameTime;
        var parts = new List<string>();
        if (MissionClock.Text(session.Mission?.Start, t, language) is { } clock)
            parts.Add(clock);
        parts.Add($"{(int)t.TotalMinutes}:{t.Seconds:00}");
        if (session.Tracker is { } tracker)
            parts.Add($"{(fi ? "Tavoitteet" : "Objectives")} {tracker.DoneCount}/{tracker.VisibleCount}");
        int all = session.CardUnits.Count(), fit = session.CardUnits.Count(u => !u.IsOutOfAction);
        parts.Add(fi ? $"Miehiä {fit}/{all}" : $"Men {fit}/{all}");
        return string.Join(" · ", parts);
    }

    /// <summary>One man in the squad's panel: his name; how he is, what he does; his weapon and what is left for it.</summary>
    public static (string Name, string State, string Kit) Man(GameSession session, Unit man, int index, string language)
    {
        string doing = PlanPhaseText.For(session.Sim, session.PlayerSide, man.Id, language) ?? CarryText.For(session.Sim, man, language)
            ?? WinterText.Moving(session.Sim, man, language) ?? UnitStatus.Describe(man, language);
        string condition = SpecialtyText.WithCondition(man, language);
        return (UnitNames.Of(man, index), man.IsOutOfAction ? condition : $"{condition} · {doing}",
            (man.Weapon is { } weapon ? weapon.NameIn(language) + " · " : "") + UnitStatus.CardLine(man, language));
    }
}
