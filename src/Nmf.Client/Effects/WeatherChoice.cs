namespace Nmf.Client.Effects;

public enum Weather
{
    Clear,
    Mist,
    Snowfall,
}

/// <summary>The weather to draw (spec 2026-12-24-graphics-design §4); it changes nothing in the simulation.</summary>
public static class WeatherChoice
{
    private const int MistFromHour = 2, MistToHour = 7;

    public static Weather For(DateTime? start, bool winter) => winter ? Weather.Snowfall
        : start is { Hour: >= MistFromHour and < MistToHour } ? Weather.Mist : Weather.Clear;
}
