using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client.Mission;
using Nmf.Content.Missions;

namespace Nmf.Game;

/// <summary>The battle of the day (spec 2026-12-26-daily-battle-design §4): what it is, how it went, and into it.</summary>
public partial class DailyView : CanvasLayer
{
    public DailyBattle Battle { get; set; } = null!;
    /// <summary>The day's result, once there is one.</summary>
    public DailyResult? Done { get; set; }
    public IReadOnlyList<MissionLoader.Entry> Missions { get; set; } = [];
    public string Build { get; set; } = "";
    public string Language { get; set; } = "en";
    public Action Chosen { get; set; } = () => { };
    public Action BackPressed { get; set; } = () => { };

    public override void _Ready()
    {
        Layer = 10;
        bool fi = Language == "fi";
        string day = DailyBattle.DateText(Battle.Date, Language);
        var sheet = new Sheet
        {
            Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Widest = 560, Heading = fi ? $"Päivän taistelu {day}" : $"Battle of the day, {day}",
            CloseText = fi ? "Takaisin" : "Back", Closed = () => BackPressed(),
        };
        AddChild(sheet);
        Sheet.Text(sheet.Body, Title(Battle.Mission), 22);
        Sheet.Text(sheet.Body, fi ? "Kaikilla on tänään sama taistelu. Ensimmäinen loppuun pelattu on päivän tulos, ja sen jälkeen voit harjoitella."
            : "Everybody has the same battle today. The first one you fight to the end is your result; after it you can practise.");
        if (Done is { } done)
        {
            Sheet.Text(sheet.Body, (fi ? "Tuloksesi: " : "Your result: ") + ResultText.Outcome(done.Result, Language) + "\n"
                                   + MissionProgress.LossesText(done.Result.OwnKilled, done.Result.OwnWounded, Language), 18);
            Button copy = null!;
            copy = Ui.TouchButton(fi ? "Kopioi tulos" : "Copy the result", () => Ui.Copy(copy, ResultText.Message(Title(done.Mission), done.Result, Battle.Date,
                ChallengeCode.For(done.Mission, done.Seed, Build), Language), Language));
            sheet.Footer.AddChild(copy);
        }
        var play = Ui.TouchButton(Done is null ? fi ? "Pelaa" : "Play" : fi ? "Harjoittele" : "Practise", () => Chosen());
        play.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Ui.Highlight(play);
        sheet.Footer.AddChild(play);
    }

    private string Title(string mission) => Missions.FirstOrDefault(m => m.Id == mission)?.Spec?.Title.In(Language) ?? mission;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        BackPressed();
    }
}
