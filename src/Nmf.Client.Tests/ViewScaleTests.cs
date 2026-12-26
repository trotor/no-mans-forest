using Nmf.Client;

namespace Nmf.Client.Tests;

public class ViewScaleTests
{
    [Fact]
    public void MinZoom_FitsTheWholeKilometreMap()
    {
        float zoom = ViewScale.MinZoomToFit(1280, 800, 32_000, 32_000);
        Assert.True(1280 / zoom >= 32_000 && 800 / zoom >= 32_000, $"zoom {zoom} does not show the whole map");
    }

    [Fact]
    public void MinZoom_SmallMapKeepsTheUsualLimit()
    {
        Assert.Equal(ViewScale.DefaultMinZoom, ViewScale.MinZoomToFit(1280, 800, 4096, 3072));
    }

    [Fact]
    public void Decorations_HiddenOnlyWhenZoomedFarOut()
    {
        Assert.True(ViewScale.ShowsDecorations(ViewScale.DefaultMinZoom));
        Assert.False(ViewScale.ShowsDecorations(0.03f));
    }

    /// <summary>The place under the fingers stays under them, wherever on the screen they are.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(200f)]
    [InlineData(422f)]
    [InlineData(800f)]
    public void Zooming_keeps_what_is_under_the_fingers(float at)
    {
        const float view = 844, centre = 5_000, zoom = 0.35f, newZoom = 0.8f;
        float under = centre + (at - view / 2) / zoom;
        float moved = ViewScale.CentreAbout(centre, view, at, zoom, newZoom);
        Assert.Equal(under, moved + (at - view / 2) / newZoom, 1);
    }

    /// <summary>An iPhone 16e: 2532 × 1170 pixels at three to a point is a view of 844 × 390.</summary>
    [Theory]
    [InlineData(2532, 1170, 3, 844, 390)]
    [InlineData(2360, 1640, 2, 1180, 820)]
    [InlineData(1334, 750, 2, 667, 375)]
    public void On_a_touch_screen_a_unit_is_a_point(float w, float h, float scale, float pointsW, float pointsH)
    {
        float unit = Math.Min(w / 1280, h / 800) * ViewScale.FactorForPoints(w, h, scale, 1280, 800);
        Assert.Equal(pointsW, w / unit, 2);
        Assert.Equal(pointsH, h / unit, 2);
    }
}
