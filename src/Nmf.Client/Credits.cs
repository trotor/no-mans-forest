namespace Nmf.Client;

/// <summary>Whose work the game stands on, and the licences that ask to be shown (spec 2026-12-26-tips-design §3).</summary>
public static class Credits
{
    public static string Text(string language)
    {
        bool fi = language == "fi";
        return fi
            ? """
              No Man's Forest, © 2026 Tero Rönkkö
              Lähdekoodi (MIT) sekä kuvat ja äänet (CC BY-SA 4.0): github.com/trotor/no-mans-forest

              Kartat
              © OpenStreetMapin tekijät. Kartat on johdettu OpenStreetMapin tiedoista, ja niitä koskee sama lisenssi, ODbL 1.0: openstreetmap.org/copyright
              Korkeudet: ASTER GDEM v3. ASTER GDEM on METIn ja NASAn tuote.
              Maanpeite: sisältää muokattua Copernicus Sentinel -dataa (2025). © ESA WorldCover -hanke 2021 / sisältää muokattua Copernicus Sentinel -dataa (2021), jonka on käsitellyt ESA WorldCover -konsortio, CC BY 4.0. Tiedot on sovitettu pelin ruutuihin ja maastoluokkiin.

              Laukausten äänet
              The Free Firearm Sound Library: Ben Jaszczak, Brian Nelson, Kevin Heras ja Matthew Nanney (CC0)
              """
            : """
              No Man's Forest, © 2026 Tero Rönkkö
              Source code (MIT), art and sound (CC BY-SA 4.0): github.com/trotor/no-mans-forest

              Maps
              © OpenStreetMap contributors. The maps are derived from OpenStreetMap data and are under the same licence, ODbL 1.0: openstreetmap.org/copyright
              Elevation: ASTER GDEM v3. ASTER GDEM is a product of METI and NASA.
              Land cover: contains modified Copernicus Sentinel data (2025). © ESA WorldCover project 2021 / Contains modified Copernicus Sentinel data (2021) processed by ESA WorldCover consortium, CC BY 4.0. Fitted to the game's grid and its kinds of ground.

              Gunshots
              The Free Firearm Sound Library by Ben Jaszczak, Brian Nelson, Kevin Heras and Matthew Nanney (CC0)
              """;
    }

    /// <summary>The libraries besides the engine, which tells of its own parts itself.</summary>
    public static readonly string Libraries = $"""
        .NET
        Copyright (c) .NET Foundation and Contributors
        All rights reserved.

        {Mit}

        YamlDotNet
        Copyright (c) 2008, 2009, 2010, 2011, 2012, 2013, 2014 Antoine Aubry and contributors

        {Mit}
        """;

    private const string Mit =
        "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the \"Software\"), "
        + "to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, "
        + "and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:\n\n"
        + "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.\n\n"
        + "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, "
        + "FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER "
        + "LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS "
        + "IN THE SOFTWARE.";
}
