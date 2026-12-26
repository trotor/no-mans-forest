using Nmf.Client.Art;

namespace Nmf.Client.Tests;

/// <summary>Spec 2026-12-26-tips-design §7.</summary>
public class OutfitsTests
{
    private static string Soldiers()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "core", "art", "soldiers")))
                return Path.Combine(dir.FullName, "content", "core", "art", "soldiers");
        throw new DirectoryNotFoundException("content/core/art/soldiers");
    }

    /// <summary>Width and height from the head of a PNG file.</summary>
    private static (int Width, int Height) Size(string file)
    {
        byte[] head = File.ReadAllBytes(file)[16..24];
        return (head[0] << 24 | head[1] << 16 | head[2] << 8 | head[3], head[4] << 24 | head[5] << 16 | head[6] << 8 | head[7]);
    }

    [Fact]
    public void Every_outfit_has_a_full_sheet_and_its_row_on_show()
    {
        var sheet = SpriteSheet.Parse(File.ReadAllText(Path.Combine(Soldiers(), "sheet.json")));
        foreach (string outfit in Outfits.All)
            Assert.Equal(sheet.RequiredSize(), Size(Path.Combine(Soldiers(), outfit + ".png")));
        var (width, height) = Size(Path.Combine(Soldiers(), "outfits.png"));
        Assert.Equal((3, Outfits.All.Count), (width / 288, height / 288));
    }

    [Fact]
    public void Each_has_a_name_of_its_own_in_both_languages()
    {
        foreach (string language in new[] { "en", "fi" })
            Assert.Equal(Outfits.All.Count, Outfits.All.Select(o => Outfits.Name(o, language)).Distinct().Count());
        Assert.All(Outfits.All, o => Assert.NotEqual(Outfits.Name(o, "en"), Outfits.Name(o, "fi")));
    }

    [Fact]
    public void Only_a_supporter_wears_them_but_the_grey_is_everybodys()
    {
        Assert.All(Outfits.All, o => Assert.True(Outfits.MayWear(o, supporter: true)));
        Assert.Equal([Outfits.Grey], Outfits.All.Where(o => Outfits.MayWear(o, supporter: false)));
    }

    [Theory]
    [InlineData("finnish_snow", "finnish_snow")]
    [InlineData("soviet", "finnish")]
    [InlineData("../../x", "finnish")]
    [InlineData(null, "finnish")]
    public void The_settings_keep_a_known_outfit(string? saved, string worn) =>
        Assert.Equal(worn, GameSettings.FromJson(new GameSettings { Outfit = saved! }.ToJson()).Outfit);

    [Fact]
    public void Settings_from_before_the_outfits_are_in_grey() => Assert.Equal(Outfits.Grey, GameSettings.FromJson("{}").Outfit);
}
