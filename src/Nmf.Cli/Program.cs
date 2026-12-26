using Nmf.Cli;
using Nmf.Content;
using Nmf.Content.Tiled;

if (args is ["map-info", var mapPath])
{
    try
    {
        Console.Write(MapSummary.Describe(TmxMapLoader.Load(mapPath)));
        return 0;
    }
    catch (MapLoadException ex)
    {
        Console.Error.WriteLine($"error: {ex.Message}");
        return 1;
    }
}

if (args is ["probe-attack", .. var rest])
{
    string Option(string name, string fallback)
    {
        int i = Array.IndexOf(rest, "--" + name);
        return i >= 0 && i + 1 < rest.Length ? rest[i + 1] : fallback;
    }
    string? content = Option("content", "") is { Length: > 0 } c ? c : FindContentRoot(Directory.GetCurrentDirectory());
    if (content is null)
    {
        Console.Error.WriteLine("error: no content/core found here or above; pass --content <dir>");
        return 1;
    }
    string tactic = Option("tactic", "suggest");
    AttackProbe.AttackHook hook;
    {
        var all = Nmf.Content.Tactics.TacticLoader.LoadDirectory(Path.Combine(content, "core", "tactics"));
        // The mission's own preferences, unless --prefer says otherwise (none, or ids joined by commas).
        var rules = Nmf.Content.Missions.MissionLoader.Load(Path.Combine(content, "core", "missions", Option("mission", "iskuosasto"))).Tactics;
        if (Option("prefer", "") is { Length: > 0 } prefer)
            rules = rules with { Prefer = prefer == "none" ? [] : prefer.Split(',') };
        var tactics = tactic == "suggest" ? Nmf.Sim.Tactics.TacticChoice.For(all, rules) : all;
        if (tactic != "suggest" && tactics.All(t => t.Id != tactic))
        {
            Console.Error.WriteLine($"error: unknown tactic '{tactic}' (suggest, {string.Join(", ", tactics.Select(t => t.Id))})");
            return 2;
        }
        hook = AttackProbe.Planned(tactics, tactic == "suggest" ? null : tactic);
    }
    AttackProbe.Run(content, Option("mission", "iskuosasto"), int.Parse(Option("seeds", "8")), int.Parse(Option("minutes", "8")), hook, Console.Out,
        Option("trace", "") is { Length: > 0 } trace ? int.Parse(trace) : null,
        Option("winter", "") is { Length: > 0 } winter ? int.Parse(winter) : null,
        vary: rest.Contains("--vary"));
    return 0;
}

if (args is ["probe-rescue", .. var rescueArgs])
{
    string Option(string name, string fallback)
    {
        int i = Array.IndexOf(rescueArgs, "--" + name);
        return i >= 0 && i + 1 < rescueArgs.Length ? rescueArgs[i + 1] : fallback;
    }
    string? content = Option("content", "") is { Length: > 0 } c ? c : FindContentRoot(Directory.GetCurrentDirectory());
    if (content is null)
    {
        Console.Error.WriteLine("error: no content/core found here or above; pass --content <dir>");
        return 1;
    }
    RescueProbe.Run(content, Option("mission", "hylky"), int.Parse(Option("seeds", "8")), int.Parse(Option("minutes", "30")), Console.Out,
        Option("trace", "") is { Length: > 0 } trace ? int.Parse(trace) : null, int.Parse(Option("sneak", "0")) * 100, vary: rescueArgs.Contains("--vary"));
    return 0;
}

if (args is ["probe-mission", .. var missionArgs])
{
    string Option(string name, string fallback)
    {
        int i = Array.IndexOf(missionArgs, "--" + name);
        return i >= 0 && i + 1 < missionArgs.Length ? missionArgs[i + 1] : fallback;
    }
    string? content = Option("content", "") is { Length: > 0 } c ? c : FindContentRoot(Directory.GetCurrentDirectory());
    if (content is null)
    {
        Console.Error.WriteLine("error: no content/core found here or above; pass --content <dir>");
        return 1;
    }
    var go = Option("go", "") is { Length: > 0 } at ? at.Split(',').Select(int.Parse).ToArray() : null;
    MissionProbe.Run(content, Option("mission", "vastaisku"), int.Parse(Option("seeds", "8")), int.Parse(Option("minutes", "20")), Console.Out,
        go is [var x, var y] ? (x, y) : null, vary: missionArgs.Contains("--vary"), Option("trace", "") is { Length: > 0 } trace ? int.Parse(trace) : null,
        missionArgs.Contains("--mortar"));
    return 0;
}

Console.Error.WriteLine("usage: nmf map-info <map.tmx>\n       nmf probe-mission [--mission vastaisku] [--go <x,y>] [--mortar] [--seeds 8] [--minutes 20] [--content <dir>] [--trace <seed>] [--vary]\n       nmf probe-rescue [--mission hylky] [--seeds 8] [--minutes 30] [--content <dir>] [--trace <seed>] [--sneak <m>] [--vary]\n       nmf probe-attack [--mission iskuosasto] [--tactic suggest|<tactic id>] [--prefer none|<id,id>] [--seeds 8] [--minutes 8] [--content <dir>] [--trace <seed>] [--winter <snow cm>] [--vary]");
return 2;

/// <summary>The nearest folder at or above <paramref name="start"/> holding content/core.</summary>
static string? FindContentRoot(string start)
{
    for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        if (Directory.Exists(Path.Combine(dir.FullName, "content", "core")))
            return Path.Combine(dir.FullName, "content");
    return null;
}
