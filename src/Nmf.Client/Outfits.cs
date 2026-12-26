namespace Nmf.Client;

/// <summary>
/// What our men wear (spec 2026-12-26-tips-design §7). For the eye only, like <see cref="ManLook"/>: a snow suit hides nobody. The
/// field grey is everybody's; the others are thanks for any tip.
/// </summary>
public static class Outfits
{
    public const string Grey = "finnish";

    /// <summary>In the order of the rows in outfits.png; each is also the name of its sheet in content/core/art/soldiers.</summary>
    public static readonly IReadOnlyList<string> All = [Grey, "finnish_summer", "finnish_snow", "finnish_winter", "finnish_camouflage"];

    /// <summary>One that exists: what a file holds may be from another version.</summary>
    public static string Known(string? outfit) => outfit is not null && All.Contains(outfit) ? outfit : Grey;

    /// <summary>Anybody may look at them all, but only a supporter's men go to battle in one; back to the grey one always gets.</summary>
    public static bool MayWear(string outfit, bool supporter) => supporter || outfit == Grey;

    public static string Name(string outfit, string language) => (outfit, language == "fi") switch
    {
        ("finnish_summer", true) => "Kesäasu",
        ("finnish_summer", false) => "Summer",
        ("finnish_snow", true) => "Lumipuku",
        ("finnish_snow", false) => "Snow suit",
        ("finnish_winter", true) => "Talviasu",
        ("finnish_winter", false) => "Greatcoat",
        ("finnish_camouflage", true) => "Maastoasu",
        ("finnish_camouflage", false) => "Camouflage",
        (_, true) => "Harmaa",
        _ => "Field grey",
    };
}
