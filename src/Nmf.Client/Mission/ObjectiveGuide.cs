using Nmf.Sim.Mission;
using Nmf.Sim.Core;
using Nmf.Sim.Vision;
using Nmf.Sim.World;

namespace Nmf.Client.Mission;

/// <summary>
/// Where the next objective roughly is, for the guide at the edge of the screen (spec 2026-09-26-guide-grenades-design):
/// its zone; for papers to take, the enemy leader once seen (standing or fallen), else the reported enemy position; for
/// papers already taken, the man who has them.
/// </summary>
public static class ObjectiveGuide
{
    public readonly record struct Target(Vec2 At, string Label, MapZone? Zone);

    /// <param name="lesson">The tip on show: its place comes before the objective's (spec 2026-12-26-first-battle-design §3).</param>
    public static Target? Next(GameSession session, LessonSpec? lesson = null)
    {
        if (Lessons.Place(session, lesson) is { } there)
            return new Target(there, (session.Language == "fi", lesson!.At is null) switch
            {
                (true, true) => "Vihollinen", (true, false) => "Tähän", (false, true) => "Enemy", _ => "Here",
            }, null);
        if (session.Tracker is not { } tracker || tracker.Result is not null)
            return null;
        var objective = tracker.Spec.Objectives.FirstOrDefault(o => tracker.IsVisible(o.Id) && !tracker.IsDone(o.Id));
        if (objective is null)
            return null;
        string lang = session.Language;
        bool fi = lang == "fi";
        var zones = session.Sim.Map.Features.Zones;
        // A search: where to look, never the place itself (spec 2026-10-10-events-design §5).
        if (objective.Type == ObjectiveType.Find)
            return objective.Area is { } area && session.Mission!.ZoneNamed(session.Sim.Map, area) is { } searched
                ? new Target(Centre(searched), fi ? "Etsintäalue" : "Search area", searched)
                : null;
        if (objective.Type == ObjectiveType.Rescue)
        {
            var man = session.OwnUnits.FirstOrDefault(u => u.Name == objective.Unit);
            return man is { Stranded: false } && session.Mission!.ZoneNamed(session.Sim.Map, objective.Zone!) is { } home
                ? new Target(Centre(home), ZoneLabel(home.Name, lang), home)
                : null;
        }
        if (objective.Type == ObjectiveType.Hold) // nothing to go to while they are there
            return session.Mission!.ZoneNamed(session.Sim.Map, objective.Zone!) is { } held
                   && !session.CardUnits.Any(u => !u.IsOutOfAction && u.Position.X >= held.Min.X && u.Position.X < held.Max.X && u.Position.Y >= held.Min.Y && u.Position.Y < held.Max.Y)
                ? new Target(Centre(held), HeldLabel(lang), held)
                : null;
        if (objective.Zone is { } name && (session.Mission?.ZoneNamed(session.Sim.Map, name) ?? zones.FirstOrDefault(z => z.Name == name)) is { } zone)
            return new Target(Centre(zone), ZoneLabel(zone.Name, lang), zone);
        if (objective.Item is { } item)
        {
            if (session.OwnUnits.FirstOrDefault(u => u.Items.Any(i => i.Id == item)) is { } carrier)
                return new Target(carrier.Position, (fi ? "Käskyt: " : "The papers: ") + (carrier.Name is { } his ? UnitNames.Shown(his) : ""), null);
            // The briefing says the enemy leader has them: once he has been seen, that is where to go.
            var holder = session.Sim.Units.FirstOrDefault(u => u.Side != session.PlayerSide && u.Items.Any(i => i.Id == item));
            if (holder is { IsLeader: true } || holder is { IsOutOfAction: true })
            {
                var contact = session.Knowledge.Get(holder.Id);
                if (contact?.Level is ContactLevel.Visible or ContactLevel.LastKnown)
                    return new Target(contact.Position, fi ? "Käskyt: vihollisen johtaja" : "The papers: the enemy leader", null);
            }
            string expected = objective.Area ?? "outpost";
            if ((session.Mission?.ZoneNamed(session.Sim.Map, expected) ?? zones.FirstOrDefault(z => z.Name == expected)) is { } outpost)
                return new Target(Centre(outpost), ZoneLabel(outpost.Name, lang), outpost);
        }
        return null;
    }

    public static string ZoneLabel(string zone, string language) => zone switch
    {
        "start_zone" => language == "fi" ? "Lähtöalue" : "Start area",
        "outpost" => language == "fi" ? "Ilmoitettu vihollinen" : "Reported enemy",
        "trail" => language == "fi" ? "Latu" : "Ski trail",
        _ => zone,
    };

    /// <summary>The place to be held, on the maps and in the guide.</summary>
    public static string HeldLabel(string language) => language == "fi" ? "Oma asema" : "Our position";

    private static Vec2 Centre(MapZone zone) => new((zone.Min.X + zone.Max.X) / 2, (zone.Min.Y + zone.Max.Y) / 2);
}
