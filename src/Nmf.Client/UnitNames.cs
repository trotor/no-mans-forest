using Nmf.Sim.Units;

namespace Nmf.Client;

/// <summary>Display names for soldiers: the first is the squad leader.</summary>
public static class UnitNames
{
    private static readonly string[] Finnish =
        ["Alik. Korpela", "Kpl. Virtanen", "Sotm. Mäkinen", "Sotm. Laine", "Sotm. Heikkinen", "Sotm. Nieminen", "Sotm. Järvinen", "Sotm. Salonen"];

    private static readonly string[] Soviet =
        ["Ml. serž. Petrov", "Efr. Ivanov", "Kr-ts Smirnov", "Kr-ts Kuznetsov", "Kr-ts Popov", "Kr-ts Sokolov", "Kr-ts Lebedev", "Kr-ts Kozlov"];

    public static string For(Side side, int index)
    {
        var names = side == Side.Blue ? Finnish : Soviet;
        string name = names[index % names.Length];
        return index < names.Length ? name : $"{name} {index / names.Length + 1}";
    }

    /// <summary>The man's roster name if the mission gave him one, else the default name for his place.</summary>
    public static string Of(Unit unit, int index) => unit.Name is { } name ? Shown(name) : For(unit.Side, index);

    /// <summary>The names and faces a supporter has given the men, by their own names; set when the settings are read.</summary>
    public static IReadOnlyDictionary<string, ManLook> Looks { get; set; } = new Dictionary<string, ManLook>();

    /// <summary>The name to show for a man: the rank stays, the surname may be the player's. Whatever looks a man up uses his own name.</summary>
    public static string Shown(string name)
    {
        if (Looks.GetValueOrDefault(name)?.Name is not { } own)
            return name;
        int rank = name.LastIndexOf(' ');
        return rank < 0 ? own : name[..(rank + 1)] + own;
    }

    /// <summary>Which of the faces he has.</summary>
    public static int Face(Unit unit, int index) => unit.Name is { } name && Looks.GetValueOrDefault(name)?.Face is { } face ? face : PortraitIndex(index);

    public static int PortraitIndex(int index) => index % ManLook.Faces;
}
