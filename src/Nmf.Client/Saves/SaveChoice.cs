using Nmf.Client.Mission;

namespace Nmf.Client.Saves;

/// <summary>Which save the start page goes on with (spec 2026-12-25-touch-ui-tips-design §8).</summary>
public static class SaveChoice
{
    /// <summary>
    /// The one the game made when it left the screen, else the player's own; not an own save of a mission won since (it stays
    /// in the list of missions). In a campaign the save goes by the campaign's own rules.
    /// </summary>
    public static SavedGame? Of(SavedGame? auto, SavedGame? own, MissionProgress progress) =>
        auto ?? (own is { Campaign: null } && progress.Of(own.Mission)?.WonAt > own.SavedAt ? null : own);
}
