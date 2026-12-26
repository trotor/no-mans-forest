using Nmf.Sim.Vision;

namespace Nmf.Client.Touch;

/// <summary>
/// How a double tap on the ground sends the men (spec 2026-12-26-look-design §5): the way they were last sent, at first an
/// ordinary advance, in which they stop to shoot and take cover. Running men do neither, whatever hits them: with an enemy
/// known the double tap never runs, and a run has to be chosen from the buttons.
/// </summary>
public sealed class WayToMove
{
    private MenuSlot _last = MenuSlot.Go;

    public MenuSlot For(GameSession session) => _last == MenuSlot.Run && EnemyKnown(session) ? MenuSlot.Go : _last;

    public void Learn(MenuSlot given)
    {
        if (given is MenuSlot.Go or MenuSlot.Run or MenuSlot.Sneak)
            _last = given;
    }

    private static bool EnemyKnown(GameSession session) =>
        session.Sim.Units.Any(u => u.Side != session.PlayerSide && !u.IsOutOfAction && session.Knowledge.LevelOf(u.Id) >= ContactLevel.LastKnown);
}
