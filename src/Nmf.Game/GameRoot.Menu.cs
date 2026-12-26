using System;
using System.IO;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Mission;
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
            Relaunch(new Launch(what.Mission, language, what.Campaign, what.Fixed ? what.Seed : null));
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
                MissionChosen = id => Relaunch(new Launch(id, language)),
                ChallengePressed = OpenChallenge,
                CampaignChosen = id => ShowCampaignScreen(id),
                BackPressed = () => list.QueueFree(),
            };
            AddChild(list);
        }

        void OpenChallenge()
        {
            ChallengeView page = null!;
            page = new ChallengeView
            {
                Missions = missions, Build = SaveFiles.Build(contentRoot), Language = language,
                Chosen = (id, seed) => Relaunch(new Launch(id, language, Seed: seed)),
                BackPressed = () => page.QueueFree(),
            };
            AddChild(page);
        }

        void OpenDaily()
        {
            if (DailyBattle.On(DateOnly.FromDateTime(DateTime.Now), missions) is not { } battle) // now, not when the page was opened: it may be past midnight
                return;
            DailyView page = null!;
            page = new DailyView
            {
                Battle = battle, Done = progress.DailyOf(battle.Date), Missions = missions, Build = SaveFiles.Build(contentRoot), Language = language,
                Chosen = () => Relaunch(new Launch(battle.Mission, language, Seed: battle.Seed)),
                BackPressed = () => page.QueueFree(),
            };
            AddChild(page);
        }

        void OpenSupport()
        {
            SupportView page = null!;
            page = new SupportView
            {
                Language = language, Pictures = ArtLibrary.OutfitShow(contentRoot), Worn = Settings.Outfit, MenPressed = OpenMen, BackPressed = () => page.QueueFree(),
                Dressed = outfit => SaveSettings(Settings = Settings with { Outfit = outfit }),
            };
            AddChild(page);
        }

        void OpenMen()
        {
            OwnMenView page = null!;
            page = new OwnMenView
            {
                Men = ManLook.Men(campaigns.Select(c => c.Spec), missions), Looks = Settings.Men, Faces = ArtLibrary.Faces(contentRoot), Language = language,
                Changed = (man, look) => Settings = (Settings with { Men = new(Settings.Men) { [man] = look } }).Clamped(),
                BackPressed = () =>
                {
                    UnitNames.Looks = Settings.Men;
                    SaveSettings(Settings);
                    page.QueueFree();
                },
            };
            AddChild(page);
        }

        AddChild(new StartView
        {
            Language = language, Error = _menuError,
            Buttons = StartPage.Buttons(save, state, missions, progress,
                campaigns.Count == 0 ? null : (campaigns[0].Spec.Id, campaigns[0].Spec.Title.In(language)), language, computer: !TouchScale.On, DateOnly.FromDateTime(DateTime.Now), Shop.Here),
            Supporter = () => Shop.Supporter,
            Pressed = button =>
            {
                if (button.Action == StartAction.StartOver)
                    SaveFiles.Drop(save!);
                switch (button.Action)
                {
                    case StartAction.Resume: Resume(save!); break;
                    // The campaign's mission is started from its own page, where the platoon is seen to first.
                    case StartAction.StartOver when save!.Campaign is { } campaign: ShowCampaignScreen(campaign); break;
                    case StartAction.StartOver or StartAction.Play: Relaunch(new Launch(button.Id!, language, Seed: save is { Fixed: true } && button.Action == StartAction.StartOver ? save.Seed : null)); break;
                    case StartAction.Daily: OpenDaily(); break;
                    case StartAction.Campaign: ShowCampaignScreen(button.Id!); break;
                    case StartAction.Missions: OpenMissions(); break;
                    case StartAction.Settings: OpenSettings(); break;
                    case StartAction.Support: OpenSupport(); break;
                    case StartAction.Quit: GetTree().Quit(); break;
                }
            },
        });
        _menuError = null;
        if (_openMissions || args.Contains("--open=missions"))
            OpenMissions();
        _openMissions = false;
        if (args.Contains("--open=daily"))
            OpenDaily();
        if (args.Contains("--open=support"))
            OpenSupport();
        if (args.Contains("--open=men"))
            OpenMen();
        if (args.Contains("--open=credits"))
            AddChild(new CreditsView { Language = language });
        if (args.Contains("--open=challenge"))
            OpenChallenge();
        if (args.Contains("--open=settings"))
            CallDeferred(MethodName.OpenSettings);
        StartTouchScript(null, args);
        GD.Print("[NMF] start page");
    }

    /// <summary>
    /// A single mission is over: what of it can be sent to a friend, and whether it was the day's battle (spec
    /// 2026-12-26-daily-battle-design §4).
    /// </summary>
    private void ShowShare(GameSession session, MissionResult result, MissionProgress progress, string[] mention)
    {
        bool fi = session.Language == "fi";
        var missions = MissionLoader.LoadAll(Path.Combine(_contentRoot, "core", "missions"));
        var day = DailyBattle.Of(session.Mission!.Id, session.Sim.Seed, DateOnly.FromDateTime(DateTime.Now), missions);
        if (day is not null)
        {
            bool first = progress.RecordDaily(day, result);
            _hud.ShowReport($"{(fi ? "Päivän taistelu" : "Battle of the day")} {DailyBattle.DateText(day.Date, session.Language)}",
            [
                first ? fi ? "Tämä on päivän tuloksesi." : "This is your result of the day."
                    : (fi ? "Harjoitus. Päivän tuloksesi: " : "Practice. Your result of the day: ") + ResultText.Outcome(progress.DailyOf(day.Date)!.Result, session.Language),
                .. mention,
            ]);
        }
        else if (mention is [var words])
            _hud.ShowReport(words, []);
        _hud.ShowCopy(ResultText.Message(session.Mission.Title.In(session.Language), result, day?.Date,
            ChallengeCode.For(session.Mission.Id, session.Sim.Seed, SaveFiles.Build(_contentRoot)), session.Language));
    }
}
