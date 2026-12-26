// Loads everything in content/ and goes on with a save, compiled ahead of time as on iOS: what reflection cannot find there
// fails here first (spec 2026-12-25-touch-ui-tips-design §8). Usage: AotCheck <content folder>. Exit code: the failures.
using Nmf.Client;
using Nmf.Client.Campaign;
using Nmf.Client.Mission;
using Nmf.Client.Saves;
using Nmf.Content.Audio;
using Nmf.Content.Campaigns;
using Nmf.Content.Missions;
using Nmf.Content.Tactics;
using Nmf.Content.Tiled;
using Nmf.Content.Weapons;
using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.Units;

string core = Path.Combine(args[0], "core");
int failures = 0;

Check("missions", () =>
{
    var all = MissionLoader.LoadAll(Path.Combine(core, "missions"));
    return all.FirstOrDefault(m => m.Spec is null) is { } broken ? throw new InvalidDataException($"{broken.Id}: {broken.Error}") : $"{all.Count}";
});
Check("campaign", () =>
{
    var spec = CampaignLoader.LoadAll(Path.Combine(core, "campaigns"))[0];
    string kept = CampaignState.New(spec).ToJson();
    return CampaignState.Load(kept, spec).ToJson() == kept ? spec.Id : throw new InvalidDataException("the state changed on the way");
});
Check("sounds", () => $"{AudioCatalogLoader.Load(Path.Combine(core, "audio", "sounds.yaml")).Cues.Count} cues");
Check("settings", () =>
{
    var settings = new GameSettings { Master = 33, Language = "fi", Men = { ["Sotm. Aho"] = new("Väinölä", 3) } };
    if (GameSettings.FromJson(settings.ToJson()).ToJson() != settings.ToJson() || !settings.ToJson().Contains("Sotm. Aho") || GameSettings.FromJson("{}").ToJson() != new GameSettings().ToJson())
        throw new InvalidDataException("the settings changed on the way");
    return "kept";
});
Check("build", () =>
{
    // What a save is known by (SaveFiles.Build): it must differ from nothing here too.
    Guid sim = typeof(Nmf.Sim.Simulation).Module.ModuleVersionId, content = typeof(Nmf.Content.ContentFingerprint).Module.ModuleVersionId;
    return sim != Guid.Empty && content != Guid.Empty && sim != content ? $"{Nmf.Content.ContentFingerprint.Of(core)}, {sim:N}, {content:N}"
        : throw new InvalidDataException($"no version of the rules: {sim}, {content}");
});
Check("progress", () =>
{
    var progress = new MissionProgress();
    progress.Record("x", new MissionResult(true, 60, 0, 1, 2, 1, 1));
    var day = new DateOnly(2026, 12, 27);
    progress.RecordDaily(new DailyBattle(day, "x", 7), new MissionResult(true, 60, 0, 1, 2, 1, 1));
    var back = MissionProgress.FromJson(progress.ToJson());
    return back.Of("x")?.Completed == true && back.DailyOf(day)?.Seed == 7 ? "kept" : throw new InvalidDataException("the record was lost");
});
foreach (string id in new[] { "iskuosasto", "hylky" })
    Check($"save of {id}", () =>
    {
        var played = Start(id);
        played.OrderMove(new Vec2(40_000, 60_000), MoveMode.Run);
        for (int i = 0; i < 2_400; i++)
        {
            played.StepOnce();
            played.Queue.Update(played, played.TakeEvents());
        }
        var save = SavedGame.FromJson(SavedGame.Of(played, new DateTime(2026, 12, 25)).ToJson()) ?? throw new InvalidDataException("the save cannot be read");
        var fresh = Start(id);
        return save.Resume(fresh) ? $"{StateHash.Compute(fresh.Sim):x}" : throw new InvalidDataException("did not come to the same state");
    });
return failures;

GameSession Start(string id)
{
    const ulong seed = 5;
    var written = MissionLoader.Load(Path.Combine(core, "missions", id));
    var map = TmxMapLoader.Load(Path.Combine(core, "maps", written.Map + ".tmx"));
    var mission = MissionVariation.Roll(written, map, seed);
    var tactics = TacticLoader.LoadDirectory(Path.Combine(core, "tactics"));
    var scenario = MissionScenario.Create(map, mission, WeaponLoader.LoadDirectory(Path.Combine(core, "weapons")),
        GrenadeLoader.LoadDirectory(Path.Combine(core, "grenades")), seed, tactics);
    return new GameSession(scenario, mission, "fi") { Tactics = tactics };
}

void Check(string what, Func<string> check)
{
    try
    {
        Console.WriteLine($"ok    {what}: {check()}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL  {what}: {ex.GetBaseException().Message}");
    }
}
