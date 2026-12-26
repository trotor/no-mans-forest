namespace Nmf.Client.Effects;

public enum Weather
{
    Clear,
    Mist,
    Fog,
    Snowfall,
}

/// <summary>The weather to draw (spec 2026-12-24-graphics-design §4); only the fog is the simulation's too (spec 2026-12-26-surprises-design §3).</summary>
public static class WeatherChoice
{
    private const int MistFromHour = 2, MistToHour = 7;

    public static Weather For(DateTime? start, bool winter, bool fog = false) => fog ? Weather.Fog : winter ? Weather.Snowfall
        : start is { Hour: >= MistFromHour and < MistToHour } ? Weather.Mist : Weather.Clear;
}
