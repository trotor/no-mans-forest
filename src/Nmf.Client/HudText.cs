using Nmf.Sim.Combat;
using Nmf.Sim.Vision;

namespace Nmf.Client;

/// <summary>The top bar's news line, in the player's language.</summary>
public static class HudText
{
    private const string Gap = "      ";

    public static string Status(GameSession session, string language, string commanding)
    {
        bool fi = language == "fi";
        var contacts = session.Knowledge.Contacts.ToList();
        int seen = contacts.Count(c => c.Level == ContactLevel.Visible && session.Sim.FindUnit(c.Target) is { IsOutOfAction: false } enemy
                                       && session.IsShownToPlayer(enemy, revealAll: false));
        int heard = contacts.Count(c => c.Level == ContactLevel.Suspected);
        int lastKnown = contacts.Count(c => c.Level == ContactLevel.LastKnown);
        int dead = session.OwnUnits.Count(u => u.Wound == WoundLevel.Dead);
        int wounded = session.OwnUnits.Count(u => u.Wound is > WoundLevel.None and < WoundLevel.Dead);
        int enemyDown = session.Sim.Units.Count(u => u.Side != session.PlayerSide && u.IsOutOfAction && session.Knowledge.LevelOf(u.Id) >= ContactLevel.LastKnown);
        var parts = fi
            ? new List<string>
            {
                $"Vihollinen: {seen} nähty · {heard} kuultu · {lastKnown} muistissa",
                $"Tappiot: {dead} kaatunut{(dead == 1 ? "" : "ta")} · {wounded} haavoittunut{(wounded == 1 ? "" : "ta")}",
                $"Vihollisia maassa (nähty): {enemyDown}",
                $"Komennossa: {commanding}",
            }
            : new List<string>
            {
                $"Enemy: {seen} seen · {heard} heard · {lastKnown} last known",
                $"Losses: {dead} killed · {wounded} wounded",
                $"Enemy down (seen): {enemyDown}",
                $"Commanding: {commanding}",
            };
        if (session.CarriedPapers.Count > 0)
            parts.Add((fi ? "Paperit: " : "Papers: ") + string.Join(", ", session.CarriedPapers));
        parts.Add(fi ? "F1 ohje" : "F1 help");
        return string.Join(Gap, parts);
    }

    /// <summary>
    /// The fullest news line there is room for: the help hint goes first, then who is commanded and the long words, and
    /// last everything but the enemies seen and our losses. Never a text cut in the middle.
    /// </summary>
    public static string Fitting(GameSession session, string language, string commanding, Func<string, bool> fits)
    {
        string full = Status(session, language, commanding);
        var parts = full.Split(Gap);
        bool fi = language == "fi";
        var own = session.OwnUnits.ToList();
        int dead = own.Count(u => u.Wound == WoundLevel.Dead), wounded = own.Count(u => u.Wound is > WoundLevel.None and < WoundLevel.Dead);
        int seen = session.Sim.Units.Count(u => u.Side != session.PlayerSide && !u.IsOutOfAction && session.IsShownToPlayer(u, revealAll: false));
        int heard = session.Knowledge.Contacts.Count(c => c.Level == ContactLevel.Suspected);
        string losses = fi ? $"Tappiot: {dead} kaat. · {wounded} haav." : $"Losses: {dead} killed · {wounded} hurt";
        string enemy = fi ? $"Vihollinen: {seen} nähty · {heard} kuultu" : $"Enemy: {seen} seen · {heard} heard";
        string papers = parts.Length > 5 ? Gap + parts[4] : "";
        string[] shorter =
        [
            string.Join(Gap, parts[..^1]),
            string.Join(Gap, parts[0], parts[1], parts[2]) + papers,
            string.Join(Gap, parts[0], parts[1]) + papers,
            string.Join(Gap, enemy, losses) + papers,
            string.Join("   ", enemy, losses),
            fi ? $"{seen} nähty · {heard} kuultu   {dead} kaat. · {wounded} haav." : $"{seen} seen · {heard} heard   {dead} killed · {wounded} hurt",
            fi ? $"{seen} nähty   {dead} kaat. · {wounded} haav." : $"{seen} seen   {dead} killed · {wounded} hurt",
            fi ? $"{seen} nähty" : $"{seen} seen",
        ];
        return fits(full) ? full : shorter.FirstOrDefault(fits) ?? shorter[^1];
    }
}
