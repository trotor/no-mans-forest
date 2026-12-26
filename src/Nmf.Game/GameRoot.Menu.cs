using System.IO;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Saves;
using Nmf.Content.Missions;

namespace Nmf.Game;

/// <summary>The start page and the list of missions behind it (spec 2026-12-25-touch-ui-tips-design §7).</summary>
public partial class GameRoot
{
    /// <summary>Back from a campaign: the list it was opened from, not the start page; taken once.</summary>
    private static bool _openMissions;

    private void ShowMenu(string contentRoot)
    {
        var args = OS.GetCmdlineUserArgs();
        ParseScreenshotArgs(args);
        string language = Language();
        var missions = MissionLoader.LoadAll(Path.Combine(contentRoot, "core", "missions"));
        var progress = LoadProgress();
        var campaigns = LoadCampaigns(contentRoot);
        var own = SaveFiles.LoadOwn();
        var save = SaveChoice.Of(SaveFiles.LoadAuto(), own, progress);
        var state = save is null ? SaveState.Fits : StateOf(contentRoot, save);

        void Resume(SavedGame what)
        {
            _resume = what;
            Relaunch((what.Mission, language, what.Campaign));
        }

        void OpenMissions()
        {
            MenuView list = null!;
            list = new MenuView
            {
                // Grouped as the missions say; the testbeds (debug: true) in a group of their own, only with --debug.
                Missions = missions, Debug = args.Contains("--debug"), Progress = progress, Language = language, Campaigns = campaigns,
                Saved = own, SavedUnfit = own is null ? null : StartPage.Unfit(StateOf(contentRoot, own), language),
                ResumePressed = () => Resume(own!),
                MissionChosen = id => Relaunch((id, language, null)),
                CampaignChosen = id => ShowCampaignScreen(id),
                BackPressed = () => list.QueueFree(),
            };
            AddChild(list);
        }

        AddChild(new StartView
        {
            Language = language, Error = _menuError,
            Buttons = StartPage.Buttons(save, state, missions, progress,
                campaigns.Count == 0 ? null : (campaigns[0].Spec.Id, campaigns[0].Spec.Title.In(language)), language, computer: !OS.HasFeature("mobile")),
            Pressed = button =>
            {
                if (button.Action == StartAction.StartOver)
                    SaveFiles.Drop(save!);
                switch (button.Action)
                {
                    case StartAction.Resume: Resume(save!); break;
                    // The campaign's mission is started from its own page, where the platoon is seen to first.
                    case StartAction.StartOver when save!.Campaign is { } campaign: ShowCampaignScreen(campaign); break;
                    case StartAction.StartOver or StartAction.Play: Relaunch((button.Id!, language, null)); break;
                    case StartAction.Campaign: ShowCampaignScreen(button.Id!); break;
                    case StartAction.Missions: OpenMissions(); break;
                    case StartAction.Settings: OpenSettings(); break;
                    case StartAction.Quit: GetTree().Quit(); break;
                }
            },
        });
        _menuError = null;
        if (_openMissions || args.Contains("--open=missions"))
            OpenMissions();
        _openMissions = false;
        if (args.Contains("--open=settings"))
            CallDeferred(MethodName.OpenSettings);
        StartTouchScript(null, args);
        GD.Print("[NMF] start page");
    }
}
