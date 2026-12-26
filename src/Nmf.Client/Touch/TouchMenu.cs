using Nmf.Sim.Core;
using Nmf.Sim.Units;

namespace Nmf.Client.Touch;

public sealed record TouchButton(string Text, MenuItem Item);

/// <summary>
/// The buttons that come up round what the finger tapped (spec 2026-12-25-touch-ui-tips-design §6): the first is the one a
/// second tap means, the rest of the orders are under "Lisää". They are the rows of the mouse's <see cref="ContextMenu"/>
/// in other words and another order, so touch and mouse can never disagree.
/// </summary>
public sealed record TouchMenu(ClickTargetKind Kind, Vec2 At, IReadOnlyList<TouchButton> Buttons, IReadOnlyList<TouchButton> More, IReadOnlyList<UnitId> Men)
{
    private static readonly MenuSlot[] OnGround = [MenuSlot.Go, MenuSlot.Sneak, MenuSlot.Run, MenuSlot.AreaFire];
    private static readonly MenuSlot[] OnWounded = [MenuSlot.Carry, MenuSlot.Go];
    private static readonly MenuSlot[] OnBody = [MenuSlot.Search, MenuSlot.Go, MenuSlot.Sneak, MenuSlot.Run];
    private static readonly MenuSlot[] OnOwn = [MenuSlot.SelectSquad, MenuSlot.FirstAid, MenuSlot.LayDown, MenuSlot.HelpCarry];

    /// <summary>The buttons for a tap at the point; null when it gives none (off the map, or an own man to be selected).</summary>
    /// <param name="queue">Orders go to the end of the queue: only those that can wait in one.</param>
    /// <param name="way">How the men go when the ground is tapped twice: that button comes first.</param>
    public static TouchMenu? For(GameSession session, Vec2 point, int radiusCm, bool queue, string? language = null, MenuSlot way = MenuSlot.Go)
    {
        bool fi = (language ?? session.Language) == "fi";
        var target = session.Resolve(point, radiusCm, doubleClick: true, radiusCm);
        var rows = ContextMenu.Items(session, point, radiusCm, fi ? "fi" : "en", radiusCm)
            .Where(i => i.Queue == queue && i.Slot != MenuSlot.ClearSelection).ToList();
        var attack = rows.Any(r => r.Slot == MenuSlot.PlanAttack) && session.PreviewAttacks ? MenuSlot.PlanAttack : MenuSlot.AttackBest;
        MenuSlot[] first = target.Kind switch
        {
            ClickTargetKind.Own => OnOwn,
            ClickTargetKind.Enemy => [MenuSlot.Fire, attack, MenuSlot.AreaFire, MenuSlot.Assault],
            ClickTargetKind.Mark => [MenuSlot.AreaFire, attack],
            ClickTargetKind.Wounded => OnWounded,
            ClickTargetKind.Body => OnBody,
            _ => [way, .. OnGround.Where(s => s != way)],
        };
        if (target.Kind == ClickTargetKind.Own && !rows.Any(r => r.Slot is MenuSlot.FirstAid or MenuSlot.LayDown or MenuSlot.HelpCarry))
            return null; // nothing to do to him: a tap picks his squad
        if (target.Kind == ClickTargetKind.Own)
            rows.RemoveAll(r => r.Slot == MenuSlot.Select); // one man is picked from the squad's panel
        TouchButton Button(MenuItem row) => new(row.Slot == attack ? (fi ? "Hyökkää" : "Attack") : Text(session, row, target.Kind, fi), row);
        var buttons = first.SelectMany(slot => rows.Where(r => r.Slot == slot)).Select(Button).ToList();
        var more = rows.Where(r => !first.Contains(r.Slot)).Select(Button).ToList();
        if (buttons.Count == 0)
            return null;
        var at = target.Unit?.Position ?? target.Contact?.Position ?? point;
        return new TouchMenu(target.Kind, at, buttons, more, session.CommandedIds);
    }

    /// <summary>The squad a tap on an own man picks; null when there is none of ours.</summary>
    public static int? SquadTap(GameSession session, Vec2 point, int radiusCm) =>
        session.Resolve(point, radiusCm, doubleClick: false) is { Kind: ClickTargetKind.Own, Unit: { } man } ? man.Squad : null;

    /// <summary>
    /// Whether an order now would go to the men the buttons were opened for. When all of a selection has fallen the whole
    /// platoon is in command, and an order meant for a few must not send everybody.
    /// </summary>
    public bool StillHolds(GameSession session) => session.CommandedIds is { Count: > 0 } now && now.All(Men.Contains);

    private static string Text(GameSession session, MenuItem row, ClickTargetKind kind, bool fi) => row.Slot switch
    {
        MenuSlot.Go => fi ? "Etene" : "Move",
        MenuSlot.Run => fi ? "Juokse" : "Run",
        MenuSlot.Sneak => fi ? "Hiivi" : "Sneak",
        MenuSlot.Crawl => fi ? "Ryömi" : "Crawl",
        MenuSlot.AttackForward => fi ? "Hyökkää eteenpäin" : "Attack forward",
        // Said by what the player knows is there, never by who is.
        MenuSlot.AreaFire => kind is ClickTargetKind.Enemy or ClickTargetKind.Mark ? fi ? "Aluetuli" : "Area fire" : fi ? "Tulta" : "Fire",
        MenuSlot.TakePosition => fi ? "Ota asema" : "Take position",
        MenuSlot.Mortar => fi ? $"Kranaatinheitin ({session.Mortar?.Rounds})" : $"Mortar ({session.Mortar?.Rounds})",
        MenuSlot.CutLine => fi ? "Katkaise johto" : "Cut the wire",
        MenuSlot.Fire => fi ? "Ammu" : "Fire",
        MenuSlot.PlanAttack => fi ? "Suunnittele hyökkäys" : "Plan the attack",
        MenuSlot.AttackBest => fi ? "Hyökkää heti (paras tapa)" : "Attack now (best way)",
        MenuSlot.Tactic => session.Tactics.FirstOrDefault(t => t.Id == row.Order?.Tactic)?.Name(fi ? "fi" : "en") ?? row.Text,
        MenuSlot.Assault => fi ? "Rynnäkkö" : "Assault",
        MenuSlot.Search => fi ? "Tutki" : "Search",
        MenuSlot.Carry => fi ? "Kanna" : "Carry",
        MenuSlot.SelectSquad => fi ? "Valitse ryhmä" : "Select squad",
        MenuSlot.HelpCarry => fi ? "Auta kantamaan" : "Help carry",
        MenuSlot.LayDown => fi ? "Laske maahan" : "Lay him down",
        MenuSlot.FirstAid => fi ? "Sido haava" : "Bind wound",
        _ => row.Text,
    };
}
