namespace Nmf.Client.Touch;

/// <summary>
/// What a tap on the map means (spec 2026-12-26-touch-modes-design): chosen from the buttons at the right edge, and stays until another
/// is chosen. Then every tap is an order, with nothing to choose in between.
/// </summary>
public enum TouchMode { Go, Sneak, Run, Fire, Attack }

public static class TouchModes
{
    public static readonly IReadOnlyList<TouchMode> All = Enum.GetValues<TouchMode>();

    public static string Name(TouchMode mode, string language) => (mode, language == "fi") switch
    {
        (TouchMode.Go, true) => "Etene",
        (TouchMode.Go, false) => "Move",
        (TouchMode.Sneak, true) => "Hiivi",
        (TouchMode.Sneak, false) => "Sneak",
        (TouchMode.Run, true) => "Juokse",
        (TouchMode.Run, false) => "Run",
        (TouchMode.Fire, true) => "Ammu",
        (TouchMode.Fire, false) => "Fire",
        (_, true) => "Hyökkää",
        _ => "Attack",
    };

    /// <summary>The sign on its button is that of its order on the ground, or of the attack.</summary>
    public static MenuSlot Slot(TouchMode mode) => mode switch
    {
        TouchMode.Sneak => MenuSlot.Sneak,
        TouchMode.Run => MenuSlot.Run,
        TouchMode.Fire => MenuSlot.Fire,
        TouchMode.Attack => MenuSlot.AttackBest,
        _ => MenuSlot.Go,
    };

    /// <summary>
    /// The order a tap gives, out of those there are for the place; null when none of them is meant. An enemy is shot at whatever the
    /// way of moving, or attacked; nobody walks up to him by a slip of the finger. The wounded are carried and the fallen searched.
    /// </summary>
    public static TouchButton? Order(TouchMenu menu, TouchMode mode)
    {
        MenuSlot[] ground = mode switch
        {
            TouchMode.Fire => [MenuSlot.AreaFire],
            TouchMode.Attack => [MenuSlot.AttackForward],
            _ => [Slot(mode)],
        };
        MenuSlot[] wanted = (menu.Kind, mode) switch
        {
            (ClickTargetKind.Own, _) => [],
            (ClickTargetKind.Enemy, TouchMode.Attack) => [MenuSlot.PlanAttack, MenuSlot.AttackBest, MenuSlot.Assault],
            (ClickTargetKind.Enemy, _) => [MenuSlot.Fire, MenuSlot.AreaFire],
            (ClickTargetKind.Mark, TouchMode.Attack) => [MenuSlot.PlanAttack, MenuSlot.AttackBest],
            (ClickTargetKind.Mark, _) => [MenuSlot.AreaFire],
            (ClickTargetKind.Wounded, _) => [MenuSlot.Carry, .. ground],
            (ClickTargetKind.Body, _) => [MenuSlot.Search, .. ground],
            _ => ground,
        };
        // The large buttons before the list: with the plan turned off, that is where it is.
        TouchButton? In(IReadOnlyList<TouchButton> buttons) => wanted.Select(s => buttons.FirstOrDefault(b => b.Item.Slot == s)).FirstOrDefault(b => b is not null);
        return In(menu.Buttons) ?? In(menu.More);
    }

    /// <summary>Said when the tap gives no order there.</summary>
    public static string Nothing(string language) => language == "fi" ? "Tätä ei voi tehdä tuossa." : "That cannot be done there.";
}
