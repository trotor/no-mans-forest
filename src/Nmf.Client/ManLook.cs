using System.Text.Json.Serialization;
using Nmf.Content.Campaigns;
using Nmf.Content.Missions;

namespace Nmf.Client;

/// <summary>
/// What a supporter has made of one of the men (spec 2026-12-26-tips-design §2). For the eye only: the simulation, the saves and
/// the campaign know him by the name the content gives.
/// </summary>
/// <param name="Name">Instead of his surname; null: his own.</param>
/// <param name="Face">One of the eight; null: by his place, as ever.</param>
public sealed record ManLook(string? Name = null, int? Face = null)
{
    public const int Faces = 8, LongestName = 14;

    [JsonIgnore]
    public bool IsPlain => Name is null && Face is null;

    /// <summary>What was typed, or a file holds, made fit to show: short, on one line, in one word (a small card shows the last one).</summary>
    public ManLook Cleaned()
    {
        string name = new((Name ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c)).ToArray());
        name = string.Join('\u00A0', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length > LongestName)
            name = name[..LongestName].TrimEnd('\u00A0');
        return new ManLook(name.Length == 0 ? null : name, Face is >= 0 and < Faces ? Face : null);
    }

    /// <summary>The player's men: the campaign's platoon, then those only a mission has. Not the ones to be rescued.</summary>
    public static IReadOnlyList<string> Men(IEnumerable<CampaignSpec> campaigns, IEnumerable<MissionLoader.Entry> missions) =>
        campaigns.SelectMany(c => c.Roster).Select(m => m.Name)
            .Concat(missions.Where(m => m.Spec is { Debug: false }).OrderBy(m => m.Spec!.Order).SelectMany(m => m.Spec!.Player).Where(p => !p.Stranded).Select(p => p.Name))
            .OfType<string>().Distinct().ToList();
}
