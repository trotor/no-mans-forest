namespace Nmf.Client.Touch;

/// <summary>
/// The squad cards of the touch view (spec 2026-12-25-touch-ui-tips-design §5). Selecting works as with the mouse, where
/// nothing selected means the whole platoon; here that shows as the "everybody" card, so some card is always lit.
/// </summary>
public static class TouchSquads
{
    /// <summary>A mission starts with the first squad selected; one gone on with, as it was left.</summary>
    public static void Start(GameSession session, bool resumed = false)
    {
        if (resumed)
            return;
        if (Standing(session) is [var first, ..])
            session.SelectSquad(first);
    }

    /// <summary>The squads with a card: those with someone still in action (all of them when nobody is).</summary>
    public static IReadOnlyList<int> Shown(GameSession session) =>
        Standing(session) is { Count: > 0 } standing ? standing : session.CardUnits.Select(u => u.Squad).Distinct().Order().ToList();

    public static bool EverybodyLit(GameSession session) => session.Selection.Count == 0;

    public static bool Lit(GameSession session, int squad) =>
        session.CommandedIds.Count > 0 && session.SelectedSquad == squad || Shown(session).Count == 1 && EverybodyLit(session);

    /// <summary>
    /// When all who were selected are out of action: their squad is selected instead, or everybody when it is gone too.
    /// Returns what to tell the player, once.
    /// </summary>
    public static string? Update(GameSession session, string language)
    {
        var picked = session.Selection.Ids.Select(session.Sim.FindUnit).OfType<Nmf.Sim.Units.Unit>().ToList();
        if (picked.Count == 0 || picked.Any(u => !u.IsOutOfAction))
            return null;
        bool fi = language == "fi";
        int squad = picked[0].Squad;
        string name = session.SquadName(squad, language);
        session.Selection.Clear();
        if (Standing(session).Contains(squad))
        {
            session.SelectSquad(squad);
            return fi ? $"Valittu mies on poissa pelistä. Käskyt menevät nyt: {name}." : $"The man you picked is out of action. Orders go to {name}.";
        }
        return fi ? $"{name} on poissa pelistä. Käskyt menevät nyt kaikille." : $"{name} is out of action. Orders now go to everybody.";
    }

    private static List<int> Standing(GameSession session) =>
        session.CardUnits.Where(u => !u.IsOutOfAction).Select(u => u.Squad).Distinct().Order().ToList();
}
