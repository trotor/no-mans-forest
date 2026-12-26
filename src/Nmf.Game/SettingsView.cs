using System;
using Godot;
using Nmf.Client;
using Nmf.Content.Audio;

namespace Nmf.Game;

/// <summary>
/// The settings window (spec 2026-10-10-settings-hints-design §3): volumes, mute, sounds as marks, language, full screen,
/// UI scale, card size, follow. Every change is applied at once (<see cref="Changed"/>); closing saves (<see cref="Closed"/>).
/// </summary>
public partial class SettingsView : CanvasLayer
{
    public GameSettings Settings { get; set; } = new();
    public string Language { get; set; } = "en";
    public Action<GameSettings>? Changed { get; set; }
    public Action<GameSettings>? Closed { get; set; }

    /// <summary>The sounds there are: a volume is offered only for what can be heard.</summary>
    public AudioCatalog Catalog { get; set; } = AudioCatalog.Empty;

    private bool Sounds(AudioBus bus) => Catalog.Sounds(bus);

    public override void _Ready()
    {
        Layer = 20;
        bool fi = Language == "fi";
        bool touch = TouchScale.On, mobile = OS.HasFeature("mobile");
        var sheet = new Sheet { Heading = fi ? "Asetukset" : "Settings", Widest = 680, Behind = new Color(0, 0, 0, 0.55f), CloseText = fi ? "Valmis" : "Done", Closed = Close };
        AddChild(sheet);
        var column = sheet.Body;

        Ink(column, fi ? "Äänet" : "Sound", 20);
        Slider(column, fi ? "Päävoimakkuus" : "Master", Settings.Master, v => Settings = Settings with { Master = v });
        Slider(column, fi ? "Tehosteet" : "Effects", Settings.Sfx, v => Settings = Settings with { Sfx = v });
        if (Sounds(AudioBus.Voice))
            Slider(column, fi ? "Puhe" : "Voices", Settings.Voice, v => Settings = Settings with { Voice = v });
        Slider(column, fi ? "Ympäristö" : "Ambience", Settings.Ambience, v => Settings = Settings with { Ambience = v });
        if (Sounds(AudioBus.Music))
            Slider(column, fi ? "Musiikki" : "Music", Settings.Music, v => Settings = Settings with { Music = v });
        Check(column, fi ? "Mykistä kaikki" : "Mute all", Settings.Mute, v => Settings = Settings with { Mute = v });
        Check(column, Keys(fi ? "Näytä äänet kuvina (V)" : "Show sounds as marks (V)"), Settings.SoundMarks, v => Settings = Settings with { SoundMarks = v });
        column.AddChild(new HSeparator());

        Ink(column, fi ? "Näyttö ja peli" : "Display and game", 20);
        Choice(column, fi ? "Kieli" : "Language", ["Suomi", "English"], Settings.Language is null ? (fi ? 0 : 1) : Settings.Language == "fi" ? 0 : 1,
            i => Settings = Settings with { Language = i == 0 ? "fi" : "en" });
        if (touch)
            Check(column, fi ? "Pysäytä peli, kun käskylista on auki" : "Stop the game while the list of orders is open", Settings.PauseForOrders, v => Settings = Settings with { PauseForOrders = v });
        if (!mobile)
            Check(column, fi ? "Koko näyttö" : "Full screen", Settings.Fullscreen, v => Settings = Settings with { Fullscreen = v });
        // By touch the interface is measured in points, and the cards have one size.
        if (!touch)
            Choice(column, fi ? "Käyttöliittymän koko" : "Interface size", ["100 %", "125 %", "150 %"], Array.IndexOf(GameSettings.UiScales, Settings.UiScalePct),
                i => Settings = Settings with { UiScalePct = GameSettings.UiScales[i] });
        if (!touch)
            Choice(column, fi ? "Korttien koko (K)" : "Card size (K)", fi ? ["Suuri", "Pieni", "Kuvake"] : ["Large", "Small", "Icon"],
                Array.IndexOf(GameSettings.CardSizes, Settings.CardSize), i => Settings = Settings with { CardSize = GameSettings.CardSizes[i] });
        Check(column, Keys(fi ? "Seuraa miehiä alussa (L)" : "Follow the men at start (L)"), Settings.FollowAtStart, v => Settings = Settings with { FollowAtStart = v });
        if (!touch)
            Check(column, fi ? "Näytä kursorin ohje (mitä klikkaus tekee)" : "Show the cursor hint (what a click does)", Settings.CursorHints, v => Settings = Settings with { CursorHints = v });
        Check(column, fi ? "Sää ja tuuli (lumisade, sumu, puiden huojunta)" : "Weather and wind (snowfall, mist, swaying trees)", Settings.Weather, v => Settings = Settings with { Weather = v });
        Check(column, (fi, touch) switch
            {
                (true, true) => "Näytä hyökkäyssuunnitelma ennen hyökkäystä",
                (true, false) => "Näytä hyökkäyssuunnitelma ensin (tuplaklikkaus viholliseen)",
                (false, true) => "Show the attack plan before an attack",
                (false, false) => "Show the attack plan first (double click on an enemy)",
            }, Settings.PreviewAttacks, v => Settings = Settings with { PreviewAttacks = v });
        Ink(column, fi ? "Kieli vaihtuu kokonaan seuraavassa tehtävässä." : "The language changes fully from the next mission.", 14);
        Sheet.Item(column, fi ? "Tekijät ja lisenssit" : "Credits and licences", "", () => AddSibling(new CreditsView { Language = Language }));
        Sheet.Item(column, fi ? "Palaute ja tuki" : "Feedback and support", fi ? "Avautuu selaimeen" : "Opens in the browser", () => OS.ShellOpen(Links.Support(Language)));
        Sheet.Item(column, fi ? "Tietosuoja" : "Privacy", fi ? "Avautuu selaimeen" : "Opens in the browser", () => OS.ShellOpen(Links.Privacy(Language)));
        if (touch)
            return;
        column.AddChild(new HSeparator());

        // Every key and click, as in the F1 help, so they are found from here too.
        Ink(column, fi ? "Näppäimet ja hiiri" : "Keys and mouse", 20);
        var keys = new GridContainer { Columns = 2 };
        keys.AddThemeConstantOverride("h_separation", 14);
        foreach (var (keyText, what) in Nmf.Client.ControlsHelp.Lines(Language))
        {
            var k = new Label { Text = keyText, CustomMinimumSize = new Vector2(230, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart };
            Ui.InkOn(k, InkColour, 14);
            var w = new Label { Text = what, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            Ui.InkOn(w, InkColour, 14);
            keys.AddChild(k);
            keys.AddChild(w);
        }
        column.AddChild(keys);
    }

    private static string Keys(string text) => TouchScale.On ? Ui.WithoutKeys(text) : text;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    private void Close()
    {
        Closed?.Invoke(Settings);
        QueueFree();
    }

    private void Slider(Container parent, string label, int value, Action<int> set)
    {
        var row = Row(parent, label);
        var slider = new HSlider { MinValue = 0, MaxValue = 100, Step = 5, Value = value, CustomMinimumSize = new Vector2(160, 48), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
        var shown = new Label { Text = $"{value} %", CustomMinimumSize = new Vector2(60, 0) };
        Ui.InkOn(shown, InkColour, 16);
        slider.ValueChanged += v =>
        {
            set((int)v);
            shown.Text = $"{(int)v} %";
            Changed?.Invoke(Settings);
        };
        row.AddChild(slider);
        row.AddChild(shown);
    }

    private void Check(Container parent, string label, bool value, Action<bool> set)
    {
        var box = new CheckBox
        {
            Text = label, ButtonPressed = value, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 48),
            AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        box.AddThemeColorOverride("font_color", InkColour);
        box.AddThemeColorOverride("font_pressed_color", InkColour);
        box.AddThemeColorOverride("font_hover_color", InkColour);
        box.Toggled += v =>
        {
            set(v);
            Changed?.Invoke(Settings);
        };
        parent.AddChild(box);
    }

    private void Choice(Container parent, string label, string[] options, int selected, Action<int> set)
    {
        var row = Row(parent, label);
        row.AddChild(Ui.Segments(options, Math.Max(0, selected), i =>
        {
            set(i);
            Changed?.Invoke(Settings);
        }));
    }

    private static readonly Color InkColour = Sheet.Ink;

    private static HBoxContainer Row(Container parent, string label)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var name = new Label { Text = label, CustomMinimumSize = new Vector2(180, 0), VerticalAlignment = VerticalAlignment.Center };
        Ui.InkOn(name, InkColour, 16);
        row.AddChild(name);
        parent.AddChild(row);
        return row;
    }

    private static void Ink(Container parent, string text, int size)
    {
        var label = new Label { Text = text };
        Ui.InkOn(label, InkColour, size);
        parent.AddChild(label);
    }
}
