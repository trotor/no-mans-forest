namespace Nmf.Client.Touch;

/// <summary>
/// How a double tap on the ground sends the men (spec 2026-12-26-look-design §5): the way they were last sent; at first at a
/// run, for the enemy is far off then.
/// </summary>
public sealed class WayToMove
{
    public MenuSlot Slot { get; private set; } = MenuSlot.Run;

    public void Learn(MenuSlot given)
    {
        if (given is MenuSlot.Go or MenuSlot.Run or MenuSlot.Sneak)
            Slot = given;
    }
}
