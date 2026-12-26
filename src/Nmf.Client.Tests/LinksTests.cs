namespace Nmf.Client.Tests;

public class LinksTests
{
    [Fact]
    public void Pages_OpenAtThePlayersLanguage()
    {
        Assert.Equal("https://inetor.fi/nomansforest/privacy.html", Links.Privacy("en"));
        Assert.Equal("https://inetor.fi/nomansforest/privacy.html#suomi", Links.Privacy("fi"));
        Assert.Equal("https://inetor.fi/nomansforest/#suomi", Links.Support("fi"));
    }
}
