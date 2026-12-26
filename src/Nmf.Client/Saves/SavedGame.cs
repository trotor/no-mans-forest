using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Nmf.Sim;
using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.Orders;
using Nmf.Sim.Units;

namespace Nmf.Client.Saves;

/// <summary>Where the player was looking (world pixels and zoom), so the game opens on the same view.</summary>
public sealed record SavedView(float X, float Y, float Zoom);

/// <summary>
/// A mission left half-way (spec 2026-12-24-save-design): the seed and the player's own orders. Going on with it plays the
/// mission again to the same step — the patrols, the enemy commander and the events give their orders anew — and checks that
/// it came to the same state.
/// </summary>
/// <param name="Fixed">The battle was chosen, not drawn: the day's or a friend's. Trying again is then the same battle.</param>
public sealed record SavedGame(int Format, string Mission, ulong Seed, long Tick, string Hash, DateTime SavedAt, IReadOnlyList<LoggedOrder> Orders,
    IReadOnlyList<SavedQueue> Queues, IReadOnlyList<UnitId> Selected, double Speed, string? Campaign = null, string? CampaignState = null, SavedView? View = null, string? Build = null, bool Fixed = false)
{
    public const int CurrentFormat = 1;

    /// <summary>Orders are written with their kind; every kind there is; a new one goes into SaveJson too.</summary>
    public static readonly JsonSerializerOptions Json = new()
    {
        IgnoreReadOnlyProperties = true, // lengths and the like are worked out, not kept
        TypeInfoResolver = SaveJson.Default.WithAddedModifier(info =>
        {
            if (info.Type != typeof(Order))
                return;
            info.PolymorphismOptions = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = "$kind" };
            foreach (var kind in typeof(Order).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Order)) && !t.IsAbstract))
                info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(kind, kind.Name));
        }),
    };

    /// <summary>A mission still going on.</summary>
    public static bool CanSave(GameSession session) => session.Mission is not null && session.Tracker is { Result: null };

    public static SavedGame Of(GameSession session, DateTime now) => new(CurrentFormat,
        session.Mission?.Id ?? throw new InvalidOperationException("only a mission can be saved"), session.Sim.Seed, session.Sim.Tick, HashOf(session), now,
        session.GivenOrders(), session.Queue.Save(), session.Selection.Ids, session.Clock.TimeScale);

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Null when it is broken or of another format.</summary>
    public static SavedGame? FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<SavedGame>(json, Json) is
                { Format: CurrentFormat, Mission: { Length: > 0 }, Hash: { Length: > 0 }, Orders: not null, Queues: not null, Selected: not null, Tick: >= 0 } save
                && save.Orders.All(o => o?.Order is not null)
                ? save : null;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Brings a freshly started session of the same mission, seed and men to where this was saved, paused. False when it
    /// does not come to the same state (the game or its content has changed since): the session is then of no use.
    /// </summary>
    /// <param name="at">Told how many ticks have been played again, of <see cref="Tick"/>.</param>
    public bool Resume(GameSession fresh, Action<long>? at = null)
    {
        if (fresh.Mission?.Id != Mission || fresh.Sim.Seed != Seed || fresh.Sim.Tick != 0)
            return false;
        fresh.Replay(Orders, Tick, at);
        if (HashOf(fresh) != Hash)
            return false;
        fresh.Queue.Restore(Queues);
        fresh.Selection.Clear();
        foreach (var id in Selected)
            fresh.Selection.Add(id);
        fresh.SetSpeed(Speed);
        fresh.Clock.Paused = true;
        return true;
    }

    /// <summary>The campaign's platoon is still the one the mission was started with (a line-up changed since makes another fight).</summary>
    public bool FitsCampaign(string? stateNow) => Campaign is null || CampaignState == stateNow;

    /// <summary>
    /// The rules and the content are those it was saved with (<see cref="Build"/>), known without playing it again. One saved
    /// before this was kept has none: then only going on with it tells.
    /// </summary>
    public bool FitsBuild(string build) => Build is null || Build == build;

    /// <summary>"8:20", how long the mission had been going on.</summary>
    public string TimeText => $"{Tick / SimConstants.TicksPerSecond / 60}:{Tick / SimConstants.TicksPerSecond % 60:00}";

    public string MenuText(Localized title, string language)
    {
        return language == "fi"
            ? $"Jatka tallennettua: {title.In("fi")}\nTilanne {TimeText} · tallennettu {SavedAt.ToString("d.M.", CultureInfo.InvariantCulture)} klo {SavedAt.ToString("H.mm", CultureInfo.InvariantCulture)}"
            : $"Resume the saved game: {title.In("en")}\nAt {TimeText} · saved {SavedAt.ToString("d MMM H:mm", CultureInfo.InvariantCulture)}";
    }

    private static string HashOf(GameSession session) => StateHash.Compute(session.Sim).ToString("x", CultureInfo.InvariantCulture);
}
