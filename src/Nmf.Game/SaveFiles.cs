using System;
using System.IO;
using Godot;
using Nmf.Client.Saves;
using Nmf.Content;

namespace Nmf.Game;

/// <summary>
/// The two saves on the disk (spec 2026-12-25-touch-ui-tips-design §8): the player's own, and the one the game makes itself
/// when a phone or a tablet takes it off the screen, so that neither overwrites the other.
/// </summary>
internal static class SaveFiles
{
    private static string Own => ProjectSettings.GlobalizePath("user://saved-mission.json");
    private static string Auto => ProjectSettings.GlobalizePath("user://autosave.json");

    public static SavedGame? LoadOwn() => Load(Own);
    public static SavedGame? LoadAuto() => Load(Auto);
    public static bool WriteOwn(SavedGame save) => Write(Own, save);
    public static bool WriteAuto(SavedGame save) => Write(Auto, save);
    public static void DeleteAuto() => Delete(Auto);

    /// <summary>The campaign went on or began anew: no going back to before it.</summary>
    public static void DeleteOf(string campaignId)
    {
        if (LoadOwn()?.Campaign == campaignId)
            Delete(Own);
        if (LoadAuto()?.Campaign == campaignId)
            Delete(Auto);
    }

    /// <summary>One that can never be gone on with, once the player has started over: or the start page would offer it for ever.</summary>
    public static void Drop(SavedGame save)
    {
        if (LoadAuto()?.SavedAt == save.SavedAt)
            Delete(Auto);
        else if (LoadOwn()?.SavedAt == save.SavedAt)
            Delete(Own);
    }

    /// <summary>It was played again and came out otherwise: marked, so the start page does not offer it a second time.</summary>
    public static void MarkUnfit(SavedGame save)
    {
        if (LoadAuto()?.SavedAt == save.SavedAt)
            WriteAuto(save with { Build = "unfit" });
        else if (LoadOwn()?.SavedAt == save.SavedAt)
            WriteOwn(save with { Build = "unfit" });
    }

    private static string? _build;

    /// <summary>The rules and the content of this game: a save made with others cannot come to the same state.</summary>
    public static string Build(string contentRoot) => _build ??= string.Join('-', ContentFingerprint.Of(Path.Combine(contentRoot, "core")),
        typeof(Nmf.Sim.Simulation).Module.ModuleVersionId.ToString("N")[..12], typeof(ContentFingerprint).Module.ModuleVersionId.ToString("N")[..12]);

    private static SavedGame? Load(string path)
    {
        try
        {
            return File.Exists(path) ? SavedGame.FromJson(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] saved mission not read: {ex.Message}");
            return null;
        }
    }

    private static bool Write(string path, SavedGame save)
    {
        try
        {
            // Written aside and moved into place, so a game closed in the middle cannot leave half a save.
            File.WriteAllText(path + ".tmp", save.ToJson());
            File.Move(path + ".tmp", path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] mission not saved: {ex.Message}");
            return false;
        }
    }

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[NMF] saved mission not removed: {ex.Message}");
        }
    }
}
