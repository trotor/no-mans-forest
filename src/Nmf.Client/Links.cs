namespace Nmf.Client;

/// <summary>The game's own pages on the web. The App Store asks for the privacy policy inside the game too (guideline 5.1.1).</summary>
public static class Links
{
    private const string Site = "https://inetor.fi/nomansforest/";

    public static string Support(string language) => Site + Part(language);

    public static string Privacy(string language) => Site + "privacy.html" + Part(language);

    /// <summary>Both languages are on one page, English first.</summary>
    private static string Part(string language) => language == "fi" ? "#suomi" : "";
}
