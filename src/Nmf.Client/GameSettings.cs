using System.Text.Json;

namespace Nmf.Client;

/// <summary>
/// The player's settings (spec 2026-10-10-settings-hints-design §3), kept in user://settings.json. Read leniently: what is
/// missing takes its default, what is out of range is brought back in.
/// </summary>
public sealed record GameSettings
{
    public static readonly int[] UiScales = [100, 125, 150];
    public static readonly string[] CardSizes = ["large", "small", "icon"];
    private const double SilentDb = -80;

    public int Master { get; set; } = 80;
    public int Sfx { get; set; } = 100;
    public int Voice { get; set; } = 100;
    public int Ambience { get; set; } = 70;
    public int Music { get; set; } = 60;
    public bool Mute { get; set; }
    public bool SoundMarks { get; set; }
    /// <summary>"fi" or "en"; null = from the system.</summary>
    public string? Language { get; set; }
    public bool Fullscreen { get; set; }
    public int UiScalePct { get; set; } = 100;
    public string CardSize { get; set; } = "small";
    public bool FollowAtStart { get; set; }
    /// <summary>The short note by the cursor of what a click and a double click would do.</summary>
    public bool CursorHints { get; set; } = true;
    /// <summary>Snowfall, mist and swaying trees; off for those the motion bothers, or a slow machine.</summary>
    public bool Weather { get; set; } = true;
    /// <summary>A double click on an enemy stops the game and shows the attack plan first (spec 2026-10-10-plan-preview-design).</summary>
    public bool PreviewAttacks { get; set; } = true;
    /// <summary>By touch: the game waits while the order buttons are open (spec 2026-12-25-touch-ui-tips-design §6).</summary>
    public bool PauseForOrders { get; set; } = true;

    /// <summary>The names and faces a supporter has given the men (spec 2026-12-26-tips-design §2), by the men's own names.</summary>
    public Dictionary<string, ManLook> Men { get; set; } = [];
    /// <summary>What a supporter's men wear, one of <see cref="Outfits.All"/> (§7 there).</summary>
    public string Outfit { get; set; } = Outfits.Grey;

    private static readonly JsonSerializerOptions Options = PlainJson.Default.Options;

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static GameSettings FromJson(string json)
    {
        try
        {
            return (JsonSerializer.Deserialize<GameSettings>(json, Options) ?? new GameSettings()).Clamped();
        }
        catch (JsonException)
        {
            return new GameSettings();
        }
    }

    public GameSettings Clamped() => this with
    {
        Master = Math.Clamp(Master, 0, 100),
        Sfx = Math.Clamp(Sfx, 0, 100),
        Voice = Math.Clamp(Voice, 0, 100),
        Ambience = Math.Clamp(Ambience, 0, 100),
        Music = Math.Clamp(Music, 0, 100),
        Language = Language is "fi" or "en" ? Language : null,
        UiScalePct = UiScales.Contains(UiScalePct) ? UiScalePct : 100,
        CardSize = CardSizes.Contains(CardSize) ? CardSize : "small",
        Outfit = Outfits.Known(Outfit),
        Men = (Men ?? []).Where(m => m.Value is not null).Select(m => (m.Key, Look: m.Value.Cleaned())).Where(m => !m.Look.IsPlain).ToDictionary(m => m.Key, m => m.Look),
    };

    /// <summary>A volume slider's percent as decibels for a bus; 0 % is silence.</summary>
    public static double VolumeDb(int pct) => pct <= 0 ? SilentDb : 20 * Math.Log10(pct / 100.0);

    /// <summary>Sounds as marks: when asked for, or whenever the sound is off.</summary>
    public bool SoundMarksEffective(bool muteArg) => SoundMarks || Mute || Master == 0 || muteArg;
}
