namespace Nmf.Client;

/// <summary>Zoom limits that depend on the map: on a 1 km map the player can still zoom out to see all of it.</summary>
public static class ViewScale
{
    public const float DefaultMinZoom = 0.12f;
    /// <summary>Below this zoom trees, rocks and bushes are too small to matter and are not drawn (the ground still shows the forest).</summary>
    public const float DecorationMinZoom = 0.06f;

    /// <summary>The usual limit, or lower when that is needed to fit the whole world (with a small margin) in the view.</summary>
    public static float MinZoomToFit(float viewWidth, float viewHeight, float worldWidth, float worldHeight)
    {
        float fit = Math.Min(viewWidth / worldWidth, viewHeight / worldHeight) * 0.95f;
        return Math.Min(DefaultMinZoom, fit);
    }

    public static bool ShowsDecorations(float zoom) => zoom >= DecorationMinZoom;

    /// <summary>Where the camera's centre goes on one axis when the zoom changes, so that what is under the fingers stays there.</summary>
    /// <param name="at">The point between the fingers, from the edge of a view this many units <paramref name="view"/> across.</param>
    public static float CentreAbout(float centre, float view, float at, float zoom, float newZoom) =>
        centre + (at - view / 2) * (1 / zoom - 1 / newZoom);

    /// <summary>
    /// The interface scale that makes one unit one point on a touch screen (spec 2026-12-25-touch-ui-tips-design §4), on top
    /// of the stretching that fits a <paramref name="baseW"/> × <paramref name="baseH"/> view in the window.
    /// </summary>
    public static float FactorForPoints(float windowW, float windowH, float pixelsPerPoint, float baseW, float baseH) =>
        pixelsPerPoint / Math.Min(windowW / baseW, windowH / baseH);
}
