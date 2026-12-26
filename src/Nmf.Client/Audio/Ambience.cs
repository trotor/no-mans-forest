using Nmf.Sim.World;

namespace Nmf.Client.Audio;

/// <summary>What the forest itself sounds like (spec 2026-12-26-first-battle-design §5): birds only on a summer's day.</summary>
public static class Ambience
{
    public static string CueFor(bool winter, LightLevel light) => winter || light == LightLevel.Night ? "ambience.wind" : "ambience.forest";
}
