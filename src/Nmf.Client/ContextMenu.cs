using Nmf.Sim.Core;
using Nmf.Sim.Units;

namespace Nmf.Client;

public enum MenuAction { Order, Select, SelectSquad, ClearSelection, PlanAttack, Carry, Drop, FireMission, CutLine, FirstAid }

/// <summary>Which row it is, whatever its words: the touch buttons (<see cref="Touch.TouchMenu"/>) are made of the same rows.</summary>
public enum MenuSlot
{
    Go, Run, Sneak, Crawl, AttackForward, AreaFire, TakePosition, Mortar, CutLine,
    Fire, PlanAttack, AttackBest, Tactic, Assault, Search, Carry,
    Select, SelectSquad, HelpCarry, LayDown, FirstAid, ClearSelection,
}

/// <summary>One row of the right-click menu: an order (now, or queued), or a selection.</summary>
public sealed record MenuItem(MenuSlot Slot, string Text, MenuAction Action, QueuedOrder? Order = null, bool Queue = false, UnitId? Unit = null, Vec2? Point = null);

/// <summary>
/// The right-click menu (spec 2026-10-10-controls-design §3): the alternatives for what is under the cursor, each order
/// also as "+ to the queue". Its orders are the very orders the clicks give (<see cref="GameSession.QueuedFor"/>).
/// </summary>
public static class ContextMenu
{
    public static IReadOnlyList<MenuItem> Items(GameSession session, Vec2 point, int radiusCm, string language, int bodyRadiusCm = GameSession.ClickRadiusCm)
    {
        bool fi = language == "fi";
        string T(string f, string e) => fi ? f : e;
        var single = session.Resolve(point, radiusCm, doubleClick: false);
        var twice = session.Resolve(point, radiusCm, doubleClick: true, bodyRadiusCm);
        var items = new List<MenuItem>();
        void Order(MenuSlot slot, string text, QueuedOrder? order)
        {
            if (order is null)
                return;
            items.Add(new MenuItem(slot, text, MenuAction.Order, order));
            items.Add(new MenuItem(slot, "   + " + T("jonoon", "to the queue"), MenuAction.Order, order, Queue: true));
        }

        switch (single.Kind)
        {
            case ClickTargetKind.Own:
                items.Add(new MenuItem(MenuSlot.Select, T("Valitse", "Select"), MenuAction.Select, Unit: single.Unit!.Id));
                items.Add(new MenuItem(MenuSlot.SelectSquad, T("Koko ryhmä", "Whole squad"), MenuAction.SelectSquad, Unit: single.Unit.Id));
                if (single.Unit.Carrying is { } carried && !session.Sim.Units.Any(u => u.HelpingCarry == carried))
                    items.Add(new MenuItem(MenuSlot.HelpCarry, T("Auta kantamaan", "Help to carry"), MenuAction.Carry, Unit: carried));
                if (single.Unit.Carrying is not null || single.Unit.HelpingCarry is not null)
                    items.Add(new MenuItem(MenuSlot.LayDown, T("Laske maahan", "Lay him down"), MenuAction.Drop, Unit: single.Unit.Id));
                if (session.MedicFor(single.Unit) is not null)
                    items.Add(new MenuItem(MenuSlot.FirstAid, T("Sido haava", "Bind the wound"), MenuAction.FirstAid, Unit: single.Unit.Id));
                break;
            case ClickTargetKind.Enemy:
                Order(MenuSlot.Fire, T("Ammu", "Fire"), session.QueuedFor(single, point, false, false, false, false));
                Attacks(session, single, point, Order, items.Add, T);
                Order(MenuSlot.Assault, T("Suora rynnäkkö", "Straight assault"), session.QueuedFor(single, point, true, false, true, false));
                Order(MenuSlot.AreaFire, T("Aluetuli", "Area fire"), session.QueuedFor(single, point, false, false, true, false));
                break;
            case ClickTargetKind.Mark:
                Attacks(session, single, point, Order, items.Add, T);
                Order(MenuSlot.AreaFire, T("Aluetuli", "Area fire"), session.QueuedFor(single, point, false, false, true, false));
                break;
            case ClickTargetKind.Ground when twice.Kind == ClickTargetKind.Wounded:
                items.Add(new MenuItem(MenuSlot.Carry, T("Kanna", "Carry"), MenuAction.Carry, Unit: twice.Unit!.Id));
                goto case ClickTargetKind.Ground;
            case ClickTargetKind.Ground when twice.Kind == ClickTargetKind.Body:
                Order(MenuSlot.Search, T("Tutki", "Search"), session.QueuedFor(twice, point, true, false, false, false));
                goto case ClickTargetKind.Ground;
            case ClickTargetKind.Ground:
                Order(MenuSlot.Go, T("Mene tänne", "Go here"), session.QueuedFor(single, point, false, false, false, false));
                Order(MenuSlot.Run, T("Juokse tänne", "Run here"), session.QueuedFor(single, point, true, false, false, false));
                Order(MenuSlot.Sneak, T("Hiivi tänne", "Sneak here"), session.QueuedFor(single, point, false, true, false, false));
                Order(MenuSlot.Crawl, T("Ryömi tänne", "Crawl here"), session.QueuedFor(single, point, true, true, false, false));
                Order(MenuSlot.AttackForward, T("Hyökkää eteenpäin tänne", "Attack forward to here"), session.QueuedFor(single, point, false, false, false, true));
                Order(MenuSlot.AreaFire, T("Aluetuli tänne", "Area fire here"), session.QueuedFor(single, point, false, false, true, false));
                Order(MenuSlot.TakePosition, T("Ota asema (katse tänne)", "Take position (facing here)"), new QueuedOrder(QueuedKind.TakePosition, point));
                if (session.CanCallMortar)
                    items.Add(new MenuItem(MenuSlot.Mortar, T($"Kranaatinheitintuli tänne (HE {session.Mortar!.Rounds})", $"Mortar fire here (HE {session.Mortar!.Rounds})"),
                        MenuAction.FireMission, Point: point));
                if (session.WireAt(point) is not null && session.CommandedIds.Count > 0)
                    items.Add(new MenuItem(MenuSlot.CutLine, T("Katkaise puhelinjohto", "Cut the telephone wire"), MenuAction.CutLine, Point: point));
                break;
        }
        if (session.CommandedIds.Count == 0)
            items.RemoveAll(i => i.Action is MenuAction.Order or MenuAction.PlanAttack);
        if (single.Kind == ClickTargetKind.Own || session.Selection.Ids.Count > 0 || items.Count == 0)
            items.Add(new MenuItem(MenuSlot.ClearSelection, T("Tyhjennä valinta", "Clear the selection"), MenuAction.ClearSelection));
        return items;
    }

    private static void Attacks(GameSession session, ClickTarget target, Vec2 point, Action<MenuSlot, string, QueuedOrder?> order, Action<MenuItem> add,
        Func<string, string, string> t)
    {
        var best = session.QueuedFor(target, point, true, false, false, false);
        if (best?.Target is { } enemy && session.Tactics.Count > 0)
            add(new MenuItem(MenuSlot.PlanAttack, t("Suunnittele hyökkäys…", "Plan the attack…"), MenuAction.PlanAttack, Unit: enemy));
        order(MenuSlot.AttackBest, t("Hyökkää (paras tapa)", "Attack (best way)"), best);
        foreach (var tactic in session.Tactics)
            order(MenuSlot.Tactic, t("Hyökkää: ", "Attack: ") + tactic.Name(t("fi", "en")), best is null ? null : best with { Tactic = tactic.Id });
    }

    /// <summary>Does the row: an order to the commanded men now (their queue is over) or added to their queue; or a selection.</summary>
    public static void Run(GameSession session, MenuItem item)
    {
        switch (item.Action)
        {
            case MenuAction.Select when item.Unit is { } id:
                session.Selection.Clear();
                session.Selection.Add(id);
                return;
            case MenuAction.SelectSquad when item.Unit is { } id && session.Sim.FindUnit(id) is { } man:
                session.SelectSquad(man.Squad);
                return;
            case MenuAction.ClearSelection:
                session.Selection.Clear();
                return;
            case MenuAction.PlanAttack when item.Unit is { } target:
                session.OpenPreview(target);
                return;
            case MenuAction.Carry when item.Unit is { } woundedId && session.Sim.FindUnit(woundedId) is { } wounded:
                session.OrderCarry(wounded);
                return;
            case MenuAction.FirstAid when item.Unit is { } patientId && session.Sim.FindUnit(patientId) is { } patient:
                session.OrderFirstAid(patient);
                return;
            case MenuAction.CutLine when item.Point is { } wire:
                session.OrderCutLine(wire);
                break;
            case MenuAction.FireMission when item.Point is { } target:
                session.OrderFireMission(target);
                return;
            case MenuAction.Drop when item.Unit is { } carrierId:
                session.Sim.Submit(session.PlayerSide, new Nmf.Sim.Orders.DropOrder(carrierId));
                return;
        }
        if (item.Order is not { } order || session.CommandedIds.Count == 0)
            return;
        if (item.Queue)
        {
            session.Queue.Add(session, session.CommandedIds, order);
            return;
        }
        if (order.Kind == QueuedKind.AttackForward)
        {
            session.OrderAttackForward(order.Point);
            return;
        }
        session.Queue.ClearFor(session.CommandedIds);
        OrderQueue.Issue(session, order);
    }
}
