using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Nmf.Client;
using Nmf.Client.Saves;
using Nmf.Content;
using Nmf.Content.Campaigns;

namespace Nmf.Game;

/// <summary>Saving and going on (specs 2026-12-24-save-design and 2026-12-25-touch-ui-tips-design §8).</summary>
public partial class GameRoot
{
    /// <summary>The save to go on with in the scene being started; taken once.</summary>
    private static SavedGame? _resume;

    private SavedGame SaveOf(GameSession session) => SavedGame.Of(session, DateTime.Now) with
    {
        Campaign = _campaign?.Spec.Id, CampaignState = _campaign?.State.ToJson(), Build = SaveFiles.Build(_contentRoot), Fixed = _launch?.Seed is not null,
        View = new SavedView(_camera.Position.X, _camera.Position.Y, _camera.Zoom.X),
    };

    /// <summary>F5 and the game menu (spec 2026-12-24-save-design): the one save, the one before it replaced.</summary>
    private bool SaveGame(GameSession session)
    {
        bool fi = session.Language == "fi";
        if (!SavedGame.CanSave(session))
        {
            _hud.ShowToast(fi ? "Tehtävä on ohi: ei tallennettavaa" : "The mission is over: nothing to save");
            return false;
        }
        bool saved = SaveFiles.WriteOwn(SaveOf(session));
        if (saved)
            SaveFiles.DeleteAuto(); // older than this one, and it would go first
        _hud.ShowToast(saved ? fi ? "Tallennettu. Jatka aloitussivulta." : "Saved. Go on from the start page."
            : fi ? "Tallennus ei onnistunut" : "Could not save");
        return saved;
    }

    /// <summary>
    /// A phone or a tablet took the game off the screen and may close it without another word: the war stops, and where it
    /// was is kept.
    /// </summary>
    private void LeftTheScreen()
    {
        if (!TouchScale.On || _automated || _session is not { } session || !IsInsideTree())
            return;
        if (_overlayPause is { PausedAfter: false } pause)
            pause.TogglePause();
        if (SavedGame.CanSave(session))
            GD.Print($"[NMF] left the screen: saved {SaveFiles.WriteAuto(SaveOf(session))} at tick {session.Sim.Tick}");
    }

    /// <summary>The saved mission played again beside the drawing, with how far it is; false when it cannot be gone on with.</summary>
    private async Task<bool> PlayAgain(SavedGame save, GameSession session)
    {
        long done = 0;
        bool fi = session.Language == "fi";
        var view = new ResumeView
        {
            Title = (fi ? "Jatketaan: " : "Going on: ") + session.Mission!.Title.In(session.Language),
            Done = () => Interlocked.Read(ref done) / (double)Math.Max(1, save.Tick),
        };
        AddChild(view);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool fits = false;
        try
        {
            fits = await Task.Run(() => save.Resume(session, tick => Interlocked.Exchange(ref done, tick)));
        }
        catch (Exception ex)
        {
            GD.PushError($"[NMF] the save could not be played again: {ex}"); // as one that does not fit: never left waiting
        }
        GD.Print($"[NMF] resumed {save.Mission} to tick {save.Tick}: {fits} in {clock.Elapsed.TotalSeconds:F1} s");
        if (!IsInstanceValid(this) || !IsInsideTree())
            return false;
        view.QueueFree();
        if (!fits)
        {
            SaveFiles.MarkUnfit(save);
            CannotResume();
        }
        return fits;
    }

    /// <summary>To the menu, which says why; not while the scene is still being readied.</summary>
    private void CannotResume()
    {
        _menuError = Language() == "fi" ? "Tallennettua tehtävää ei voi jatkaa: peli tai joukkue on muuttunut tallennuksen jälkeen."
            : "The saved mission cannot be gone on with: the game or the platoon has changed since.";
        GD.PushWarning("[NMF] saved mission does not fit this game");
        Callable.From(() => Relaunch(null)).CallDeferred();
    }

    private static SaveState StateOf(string contentRoot, SavedGame save)
    {
        if (!save.FitsBuild(SaveFiles.Build(contentRoot)))
            return SaveState.OtherVersion;
        if (save.Campaign is not { } id)
            return SaveState.Fits;
        try
        {
            return save.FitsCampaign(LoadCampaignState(CampaignLoader.Load(Path.Combine(contentRoot, "core", "campaigns", id))).ToJson())
                ? SaveState.Fits : SaveState.OtherPlatoon;
        }
        catch (ContentLoadException)
        {
            return SaveState.OtherPlatoon;
        }
    }
}
