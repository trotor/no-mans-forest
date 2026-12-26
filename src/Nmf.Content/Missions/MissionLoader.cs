using Nmf.Sim.Mission;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Nmf.Content.Missions;

/// <summary>Loads content/core/missions/&lt;id&gt;/mission.yaml and its briefings (spec 2026-09-26-missions-design §2).</summary>
public static class MissionLoader
{
    private static readonly IDeserializer Deserializer = YamlTypes.Builder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .Build();

    /// <summary>One mission folder: its spec, or why it could not be loaded.</summary>
    public sealed record Entry(string Id, MissionSpec? Spec, string? Error);

    /// <summary>Every mission folder under <paramref name="missionsDirectory"/>, by folder name; broken ones carry their error.</summary>
    public static IReadOnlyList<Entry> LoadAll(string missionsDirectory)
    {
        if (!Directory.Exists(missionsDirectory))
            return [];
        var entries = new List<Entry>();
        foreach (var dir in Directory.GetDirectories(missionsDirectory).OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal))
        {
            if (!File.Exists(Path.Combine(dir, "mission.yaml")))
                continue;
            string id = Path.GetFileName(dir);
            try
            {
                entries.Add(new Entry(id, Load(dir), null));
            }
            catch (ContentLoadException ex)
            {
                entries.Add(new Entry(id, null, ex.Message));
            }
        }
        return entries;
    }

    public static MissionSpec Load(string directory)
    {
        string path = Path.Combine(directory, "mission.yaml");
        MissionYaml? y;
        try
        {
            y = Deserializer.Deserialize<MissionYaml>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is YamlException or IOException or UnauthorizedAccessException)
        {
            throw new ContentLoadException(path, ex.InnerException?.Message is { } inner ? $"{ex.Message} ({inner})" : ex.Message, ex);
        }
        if (y is null)
            throw new ContentLoadException(path, "file is empty");
        try
        {
            return Build(y, directory);
        }
        catch (ArgumentException ex)
        {
            throw new ContentLoadException(path, ex.Message, ex);
        }
    }

    private static MissionSpec Build(MissionYaml y, string directory)
    {
        var items = (y.Items ?? []).ToDictionary(kv => kv.Key, kv => Text(kv.Value, $"items.{kv.Key}"));
        var squads = (y.Squads ?? []).ToDictionary(kv => kv.Key, kv => Text(kv.Value, $"squads.{kv.Key}"));
        var briefingFiles = y.Briefing ?? throw new ArgumentException("missing field 'briefing'");
        var player = (y.Forces?.Player ?? []).Select((s, i) => Soldier(NotEmpty(s, $"forces.player[{i}]"), $"forces.player[{i}]", items, squads)).ToList();
        var enemy = (y.Forces?.Enemy ?? []).Select((s, i) => Soldier(NotEmpty(s, $"forces.enemy[{i}]"), $"forces.enemy[{i}]", items, squads)).ToList();
        if (player.Count == 0)
            throw new ArgumentException("forces.player needs at least one soldier");
        var places = (y.Places ?? []).ToDictionary(kv => kv.Key, kv => Point(kv.Value, $"places.{kv.Key}"));
        var zones = (y.Zones ?? []).Select(kv => Zone(kv.Key, kv.Value)).ToList();
        var objectives = (y.Objectives ?? []).Select((o, i) => Objective(NotEmpty(o, $"objectives[{i}]"), $"objectives[{i}]", items, places, player)).ToList();
        if (objectives.Count == 0)
            throw new ArgumentException("a mission needs at least one objective");
        CheckRequires(objectives);
        var calm = y.EnemyAi?.Alertness switch
        {
            null or "combat" => false,
            "calm" => true,
            var other => throw new ArgumentException($"enemy_ai.alertness must be calm or combat, was '{other}'"),
        };
        var phones = Phones(y.Phones ?? [], places, calm);
        var events = Events(y.Events ?? [], squads, objectives, places, phones);
        return new MissionSpec(
            Required(y.Id, "id"),
            Text(y.Title, "title"),
            Text(y.Date, "date"),
            Required(y.Map, "map"),
            new Localized(Briefing(directory, Required(briefingFiles.GetValueOrDefault("en"), "briefing.en")),
                briefingFiles.GetValueOrDefault("fi") is { Length: > 0 } fi ? Briefing(directory, fi) : null),
            player, enemy, objectives, items,
            (y.Plan ?? []).Select((a, i) => Arrow(NotEmpty(a, $"plan[{i}]"), $"plan[{i}]")).ToList(),
            new EnemyAiSpec(y.EnemyAi?.Counterattack ?? false, y.EnemyAi?.Investigate ?? false, y.EnemyAi?.Tactic, calm,
                Range(y.EnemyAi?.Flares ?? 0, 0, 20, "enemy_ai.flares")),
            squads,
            y.Debug ?? false,
            y.Patrols ?? true,
            y.Start is null ? null
                : DateTime.TryParseExact(y.Start, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var start) ? start
                : throw new ArgumentException($"start must be \"yyyy-MM-dd HH:mm\" (local time), was '{y.Start}'"),
            new MissionTactics(y.Tactics?.Prefer ?? [], y.Tactics?.Forbid ?? []),
            places, zones, events, Support(y.Support, player), phones,
            y.Winter is null ? null : Range(y.Winter.SnowCm ?? 0, 1, 150, "winter.snow_cm"),
            y.Light switch
            {
                null or "day" => Nmf.Sim.World.LightLevel.Day,
                "dusk" => Nmf.Sim.World.LightLevel.Dusk,
                "night" => Nmf.Sim.World.LightLevel.Night,
                _ => throw new ArgumentException($"light must be day, dusk or night, was '{y.Light}'"),
            },
            y.Group is null ? null : Text(y.Group, "group"),
            y.Order ?? 0,
            Props(y.Props ?? [], places),
            Variation(y.Variation, squads, places, events, items),
            (y.Lessons ?? []).Select((l, i) => Lesson(NotEmpty(l, $"lessons[{i}]"), $"lessons[{i}]", player, places, objectives)).ToList());
    }

    /// <summary>A tip of a guided battle (spec 2026-12-26-first-battle-design §3).</summary>
    private static LessonSpec Lesson(LessonYaml l, string where, IReadOnlyList<SoldierSpec> player, IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places,
        IReadOnlyList<ObjectiveSpec> objectives)
    {
        var done = l.Done ?? throw new ArgumentException($"{where}: missing field 'done'");
        Nmf.Sim.Core.Vec2 Named(string place) => places.TryGetValue(place, out var at) ? at
            : throw new ArgumentException($"{where}: place '{place}' is not declared under 'places'");
        string? squad = done.GetValueOrDefault("selected") ?? done.GetValueOrDefault("squad");
        if (squad is not null && player.All(m => m.Squad != squad))
            throw new ArgumentException($"{where}: none of the player's men is in squad '{squad}'");
        var kind = done.Keys.Where(k => k != "squad").ToList() switch
        {
            ["selected"] => LessonDone.Selected,
            ["contact"] => LessonDone.Contact,
            ["reached"] => LessonDone.Reached,
            ["ordered"] => done["ordered"] switch
            {
                "move" => LessonDone.OrderedMove,
                "fire" => LessonDone.OrderedFire,
                "attack" => LessonDone.OrderedAttack,
                var other => throw new ArgumentException($"{where}: ordered must be move, fire or attack, was '{other}'"),
            },
            ["objective"] => objectives.Any(o => o.Id == done["objective"]) ? LessonDone.Objective
                : throw new ArgumentException($"{where}: there is no objective '{done["objective"]}'"),
            _ => throw new ArgumentException($"{where}: done needs one of selected, contact, reached, ordered or objective"),
        };
        return new LessonSpec(kind, squad, kind == LessonDone.Reached ? Named(done["reached"]) : null, l.At is { } at ? Named(at) : null,
            Text(l.Touch, $"{where}.touch"), Text(l.Mouse, $"{where}.mouse"), done.GetValueOrDefault("objective"));
    }

    private static string Briefing(string directory, string file)
    {
        string path = Path.Combine(directory, file);
        if (!File.Exists(path))
            throw new ArgumentException($"briefing file '{file}' not found");
        return File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd();
    }

    private static SoldierSpec Soldier(SoldierYaml s, string where, IReadOnlyDictionary<string, Localized> items,
        IReadOnlyDictionary<string, Localized> squads)
    {
        if (s.Squad is { } squad && !squads.ContainsKey(squad))
            throw new ArgumentException($"{where}: squad '{squad}' is not declared under 'squads'");
        foreach (var item in s.Items ?? [])
            if (!items.ContainsKey(item))
                throw new ArgumentException($"{where}: item '{item}' is not declared under 'items'");
        if ((s.Leader ?? false) && s.State is "incapacitated" or "dead")
            throw new ArgumentException($"{where}: a leader cannot start {s.State} (his squad would be left without one)");
        return new SoldierSpec(
            Required(s.Name, $"{where}.name"),
            Required(s.Weapon, $"{where}.weapon"),
            string.IsNullOrWhiteSpace(s.Grenade) ? null : s.Grenade,
            s.Leader ?? false,
            Range(s.Nerve ?? 50, 0, 100, $"{where}.nerve"),
            s.Morale is { } m ? Range(m, 0, 1000, $"{where}.morale") : null,
            Range(s.Marksmanship ?? 50, 0, 100, $"{where}.marksmanship"),
            Range(s.Leadership ?? 100, 0, 100, $"{where}.leadership"),
            s.Items ?? [],
            Range(s.Experience ?? 50, 0, 100, $"{where}.experience"),
            string.IsNullOrWhiteSpace(s.Squad) ? null : s.Squad,
            s.At switch
            {
                null => null,
                [var x, var y] when x >= 0 && y >= 0 => (x, y),
                _ => throw new ArgumentException($"{where}.at must be [x, y] in metres from the map's top left, was [{string.Join(", ", s.At)}]"),
            },
            s.State switch
            {
                null or "fit" => SoldierState.Fit,
                "wounded" => SoldierState.Wounded,
                "incapacitated" => SoldierState.Incapacitated,
                "dead" => SoldierState.Dead,
                _ => throw new ArgumentException($"{where}.state must be fit, wounded, incapacitated or dead, was '{s.State}'"),
            },
            s.Searched ?? false,
            s.Stranded ?? false,
            s.Skis ?? false,
            s.Ahkio ?? false,
            SpecialtyNames.Parse(s.Specialty, $"{where}.specialty"));
    }

    /// <summary>[x, y] in metres from the map's top left: the centre of that metre, in centimetres.</summary>
    private static Nmf.Sim.Core.Vec2 Point(List<int>? p, string where) => p is [var x, var y] && x >= 0 && y >= 0
        ? new Nmf.Sim.Core.Vec2(x * 100 + 50, y * 100 + 50)
        : throw new ArgumentException($"{where} must be [x, y] in metres from the map's top left");

    private static Nmf.Sim.World.MapZone Zone(string name, ZoneYaml? z)
    {
        if (z?.Min is not [var x0, var y0] || z.Max is not [var x1, var y1] || x0 < 0 || y0 < 0 || x1 <= x0 || y1 <= y0)
            throw new ArgumentException($"zones.{name} must be {{ min: [x, y], max: [x, y] }} in metres, max beyond min");
        return new Nmf.Sim.World.MapZone(name, "mission", new Nmf.Sim.Core.Vec2(x0 * 100, y0 * 100), new Nmf.Sim.Core.Vec2(x1 * 100, y1 * 100));
    }

    /// <summary>The enemy's field telephones (spec 2026-10-10-alertness-design §4): at a place or a point, a wire of two points or more.</summary>
    private static List<PhoneSpec> Phones(List<PhoneYaml> phones, IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places, bool calm)
    {
        if (phones.Count > 0 && !calm)
            throw new ArgumentException("phones need the enemy's alertness (enemy_ai: { alertness: calm }): a post ready from the start would call at once");
        var result = new List<PhoneSpec>();
        foreach (var (p, i) in phones.Select((p, i) => (p, i)))
        {
            string where = $"phones[{i}]";
            string id = Required(p?.Id, $"{where}.id");
            if (result.Any(r => r.Id == id))
                throw new ArgumentException($"duplicate phone id '{id}'");
            var at = p!.Place is { } place
                ? places.TryGetValue(place, out var spot) ? spot : throw new ArgumentException($"phone '{id}': place '{place}' is not declared under 'places'")
                : Point(p.At, $"phone '{id}'.at");
            var line = (p.Line ?? []).Select(q => Point(q, $"phone '{id}'.line points")).ToList();
            if (line.Count < 2)
                throw new ArgumentException($"phone '{id}': the line needs two points at least");
            result.Add(new PhoneSpec(id, at, line));
        }
        return result;
    }

    /// <summary>Things on the map: a known kind, at a place or a point, facing one of eight ways (a plane any way).</summary>
    private static List<PropSpec> Props(List<PropYaml> props, IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places)
    {
        var kinds = Nmf.Sim.Mission.PropGround.Kinds.Keys;
        var result = new List<PropSpec>();
        foreach (var (p, i) in props.Select((p, i) => (p, i)))
        {
            string where = $"props[{i}]";
            if (p?.Kind is not { } kind || !kinds.Contains(kind))
                throw new ArgumentException($"{where}.kind must be one of {string.Join(", ", kinds)}, was '{p?.Kind}'");
            var at = p.Place is { } place
                ? places.TryGetValue(place, out var spot) ? spot : throw new ArgumentException($"{where}: place '{place}' is not declared under 'places'")
                : Point(p.At, $"{where}.at");
            int heading = ((p.Heading ?? 0) % 360 + 360) % 360;
            if (kind != "plane_wreck" && heading % 45 != 0)
                throw new ArgumentException($"{where}.heading must be a multiple of 45, was {p.Heading}");
            result.Add(new PropSpec(kind, at, heading));
        }
        return result;
    }

    /// <summary>What the mission leaves to chance (spec 2026-12-24-variation-design §3), every name it uses checked.</summary>
    private static VariationSpec? Variation(VariationYaml? v, IReadOnlyDictionary<string, Localized> squads,
        IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places, IReadOnlyList<EventSpec> events, IReadOnlyDictionary<string, Localized> items)
    {
        if (v is null)
            return null;
        string Squad(string name) => squads.ContainsKey(name) ? name : throw new ArgumentException($"variation: squad '{name}' is not declared under 'squads'");
        var bySquad = new Dictionary<string, SquadVariation>();
        foreach (var (name, s) in v.Squads ?? [])
        {
            string where = $"variation.squads.{Squad(name)}";
            if (s?.Men is { } men && (men is not [var min, var max] || min < 1 || max < min))
                throw new ArgumentException($"{where}.men must be [min, max], 1 or more, max at least min");
            bySquad[name] = new SquadVariation(
                (s?.Spots ?? []).Select(p => p is [var x, var y] && x >= 0 && y >= 0 ? (x, y) : throw new ArgumentException($"{where}.spots are [x, y] pairs in metres")).ToList(),
                Range(s?.ScatterM ?? 0, 0, 50, $"{where}.scatter_m"), s?.Men?[0], s?.Men?[1]);
        }
        var byPlace = new Dictionary<string, IReadOnlyList<Nmf.Sim.Core.Vec2>>();
        foreach (var (name, spots) in v.Places ?? [])
        {
            if (!places.ContainsKey(name))
                throw new ArgumentException($"variation: place '{name}' is not declared under 'places'");
            if (spots is not { Count: > 0 })
                throw new ArgumentException($"variation.places.{name} needs at least one [x, y]");
            byPlace[name] = spots.Select(p => Point(p, $"variation.places.{name}")).ToList();
        }
        var delays = new Dictionary<string, (int, int)>();
        foreach (var (name, d) in v.Delays ?? [])
        {
            if (events.All(e => e.Id != name || e.When.AfterTicks is null))
                throw new ArgumentException($"variation: event '{name}' does not exist or has no after_s");
            delays[name] = d is [var min, var max] && min >= 0 && max >= min ? (min, max)
                : throw new ArgumentException($"variation.delays.{name} must be [min, max] seconds, max at least min");
        }
        return new VariationSpec(Range(v.Skills ?? 0, 0, 50, "variation.skills"), v.Foxholes is null ? null : Squad(v.Foxholes), bySquad, byPlace, delays,
            Surprises(v.Surprises, squads, places, items), Ground(v.Ground), Range(v.Fog ?? 0, 0, 100, "variation.fog"));
    }

    /// <summary>What may be met on the way (spec 2026-12-26-surprises-design §1).</summary>
    private static SurprisesSpec? Surprises(SurprisesYaml? y, IReadOnlyDictionary<string, Localized> squads,
        IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places, IReadOnlyDictionary<string, Localized> items)
    {
        if (y is null)
            return null;
        var of = new List<SurpriseSpec>();
        foreach (var (s, i) in (y.Of ?? []).Select((s, i) => (s, i)))
        {
            string id = Required(s?.Id, $"variation.surprises.of[{i}].id"), where = $"variation.surprises '{id}'";
            if (of.Any(o => o.Id == id))
                throw new ArgumentException($"{where}: declared twice");
            var spots = (s!.Spots ?? []).Select(p => Point(p, $"{where}.spots")).ToList();
            if (spots.Count == 0)
                throw new ArgumentException($"{where} needs at least one [x, y] in spots");
            var men = (s.Men ?? []).Select((m, n) => Soldier(NotEmpty(m, $"{where}.men[{n}]"), $"{where}.men[{n}]", items, squads)).ToList();
            if (men.Any(m => m.At is null || m.Squad is null))
                throw new ArgumentException($"{where}: each man needs 'at' and 'squad'");
            CacheSpec? cache = null;
            if (s.Cache is { } c)
            {
                if (c.Marks is { } marks && !squads.ContainsKey(marks))
                    throw new ArgumentException($"{where}.cache.marks: squad '{marks}' is not declared under 'squads'");
                cache = new CacheSpec(id, spots[0], Range(c.Magazines ?? 0, 0, 9, $"{where}.cache.magazines"), Range(c.Grenades ?? 0, 0, 9, $"{where}.cache.grenades"),
                    Range(c.Shells ?? 0, 0, 30, $"{where}.cache.shells"), c.Marks);
            }
            if (men.Count == 0 && cache is null && s.Props is not { Count: > 0 })
                throw new ArgumentException($"{where} needs men, props or a cache");
            of.Add(new SurpriseSpec(id, spots, men, Props(s.Props ?? [], places), cache, !(s.Hidden ?? false), s.Message is null ? null : Text(s.Message, $"{where}.message")));
        }
        if (y.Pick is not [var min, var max] || min < 0 || max < min || max > of.Count)
            throw new ArgumentException("variation.surprises.pick must be [min, max], at most as many as there are");
        return new SurprisesSpec(min, max, of);
    }

    private static GroundVariation? Ground(GroundYaml? y)
    {
        if (y is null)
            return null;
        var area = Zone("variation.ground", new ZoneYaml { Min = y.Min, Max = y.Max });
        foreach (var kind in (y.Kinds ?? []).Keys)
            if (!Nmf.Sim.Mission.PropGround.Kinds.ContainsKey(kind))
                throw new ArgumentException($"variation.ground.kinds: there is no '{kind}'");
        return new GroundVariation(area.Min, area.Max, (y.Kinds ?? []).ToDictionary(kv => kv.Key, kv => Range(kv.Value, 0, 60, $"variation.ground.kinds.{kv.Key}")));
    }

    private static SupportSpec? Support(SupportYaml? y, IReadOnlyList<SoldierSpec> player)
    {
        if (y?.Mortar is not { } m)
            return null;
        int he = Range(m.He ?? 0, 1, 99, "support.mortar.he");
        if (m.DelayS is not [var min, var max] || min < 0 || max < min)
            throw new ArgumentException("support.mortar.delay_s must be [min, max] seconds, max at least min");
        if (string.IsNullOrWhiteSpace(m.Radio) || player.All(s => s.Name != m.Radio))
            throw new ArgumentException($"support.mortar.radio must name a man of the player's forces, was '{m.Radio}'");
        return new SupportSpec(new MortarSupportSpec(he, min, max, m.Radio));
    }

    /// <summary>The "when … then …" events (spec 2026-10-10-events-design §3–§4), every name they use checked.</summary>
    private static List<EventSpec> Events(List<EventYaml> events, IReadOnlyDictionary<string, Localized> squads, IReadOnlyList<ObjectiveSpec> objectives,
        IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places, IReadOnlyList<PhoneSpec> phones)
    {
        var ids = new HashSet<string>();
        foreach (var e in events)
            if (!ids.Add(Required(e?.Id, "events[].id")))
                throw new ArgumentException($"duplicate event id '{e!.Id}'");
        string Squad(string? name, string where) =>
            name is not null && squads.ContainsKey(name) ? name : throw new ArgumentException($"{where}: squad '{name}' is not declared under 'squads'");
        string ObjectiveId(string? id, string where) =>
            id is not null && objectives.Any(o => o.Id == id) ? id : throw new ArgumentException($"{where}: objective '{id}' does not exist");
        Nmf.Sim.Units.Side Side(string? side, string where) => side switch
        {
            "player" => Nmf.Sim.Units.Side.Blue,
            "enemy" => Nmf.Sim.Units.Side.Red,
            _ => throw new ArgumentException($"{where} must be player or enemy, was '{side}'"),
        };
        var result = new List<EventSpec>();
        foreach (var e in events)
        {
            string where = $"event '{e.Id}'";
            var w = e.When ?? throw new ArgumentException($"{where}: missing 'when'");
            var when = new EventCondition(
                w.AfterS is { } s ? s * (long)Nmf.Sim.SimConstants.TicksPerSecond : null,
                w.Objective is null ? null : ObjectiveId(w.Objective, $"{where} when"),
                w.Event is null ? null : ids.Contains(w.Event) && w.Event != e.Id ? w.Event : throw new ArgumentException($"{where} when: event '{w.Event}' does not exist"),
                w.Contact is null ? null : Side(w.Contact, $"{where} when.contact"),
                w.Zone is null ? null : Required(w.Zone.Name, $"{where} when.zone.name"),
                w.Zone is null ? null : Side(w.Zone.Side, $"{where} when.zone.side"),
                w.Losses is null ? null : Side(w.Losses.Side, $"{where} when.losses.side"),
                w.Losses?.AtLeast ?? 0,
                w.Phone is null ? null : phones.Any(p => p.Id == w.Phone) ? w.Phone : throw new ArgumentException($"{where} when: phone '{w.Phone}' is not declared under 'phones'"),
                w.Zone?.Squad is null ? null : Squad(w.Zone.Squad, $"{where} when.zone.squad"));
            if (when == new EventCondition())
                throw new ArgumentException($"{where}: 'when' needs at least one condition");
            var actions = new List<EventAction>();
            foreach (var (d, i) in (e.Do ?? []).Select((d, i) => (d, i)))
            {
                string at = $"{where} do[{i}]";
                int set = new object?[] { d?.WaitS, d?.Message, d?.Send, d?.Release, d?.Reveal, d?.End, d?.Search }.Count(v => v is not null);
                if (set != 1)
                    throw new ArgumentException($"{at}: each step is one action (wait_s, message, send, release, reveal, end or search)");
                actions.Add(d!.WaitS is { } wait ? new EventAction(EventActionKind.Wait, Ticks: wait * (long)Nmf.Sim.SimConstants.TicksPerSecond)
                    : d.Message is { } text ? new EventAction(EventActionKind.Message, Text: Text(text, $"{at}.message"))
                    : d.Send is { } send ? new EventAction(EventActionKind.Send, Squad: Squad(send.Squad, $"{at}.send"), To: Required(send.To, $"{at}.send.to"),
                        Mode: send.Mode switch
                        {
                            null or "walk" => Nmf.Sim.Units.MoveMode.Auto,
                            "run" => Nmf.Sim.Units.MoveMode.Run,
                            "sneak" => Nmf.Sim.Units.MoveMode.Sneak,
                            _ => throw new ArgumentException($"{at}.send.mode must be walk, run or sneak, was '{send.Mode}'"),
                        })
                    : d.Search is { } search ? new EventAction(EventActionKind.Search, Squad: Squad(search.Squad, $"{at}.search"), To: Required(search.Zone, $"{at}.search.zone"))
                    : d.Release is { } released ? new EventAction(EventActionKind.Release, Squad: Squad(released, $"{at}.release"))
                    : d.Reveal is { } revealed ? new EventAction(EventActionKind.Reveal, Objective: ObjectiveId(revealed, $"{at}.reveal"))
                    : new EventAction(EventActionKind.End, Success: d.End switch
                    {
                        "success" => true,
                        "failure" => false,
                        _ => throw new ArgumentException($"{at}.end must be success or failure, was '{d.End}'"),
                    }));
            }
            result.Add(new EventSpec(e.Id!, when, actions));
        }
        return result;
    }

    private static ObjectiveSpec Objective(ObjectiveYaml o, string where, IReadOnlyDictionary<string, Localized> items,
        IReadOnlyDictionary<string, Nmf.Sim.Core.Vec2> places, IReadOnlyList<SoldierSpec> player)
    {
        string id = Required(o.Id, $"{where}.id");
        var type = o.Type switch
        {
            "pick_up" => ObjectiveType.PickUp,
            "reach_zone" => ObjectiveType.ReachZone,
            "find" => ObjectiveType.Find,
            "rescue" => ObjectiveType.Rescue,
            "hold" => ObjectiveType.Hold,
            _ => throw new ArgumentException($"objective '{id}': type must be pick_up, reach_zone, find, rescue or hold, was '{o.Type}'"),
        };
        if (type == ObjectiveType.Find && (string.IsNullOrWhiteSpace(o.Place) || !places.ContainsKey(o.Place)))
            throw new ArgumentException($"objective '{id}': find needs a place declared under 'places', was place '{o.Place}'");
        if (type == ObjectiveType.Rescue && (string.IsNullOrWhiteSpace(o.Zone) || player.All(m => m.Name != o.Unit)))
            throw new ArgumentException($"objective '{id}': rescue needs a zone and a man of the player's forces, was unit '{o.Unit}'");
        if (type == ObjectiveType.PickUp && string.IsNullOrWhiteSpace(o.Item))
            throw new ArgumentException($"objective '{id}': pick_up needs an item");
        if (type == ObjectiveType.ReachZone && string.IsNullOrWhiteSpace(o.Zone))
            throw new ArgumentException($"objective '{id}': reach_zone needs a zone");
        if (type == ObjectiveType.Hold && (string.IsNullOrWhiteSpace(o.Zone) || o.HoldS is null))
            throw new ArgumentException($"objective '{id}': hold needs a zone and hold_s");
        foreach (var item in new[] { o.Item, o.Carrying })
            if (!string.IsNullOrWhiteSpace(item) && !items.ContainsKey(item))
                throw new ArgumentException($"objective '{id}': item '{item}' is not declared under 'items'");
        return new ObjectiveSpec(id, type, Text(o.Text, $"objective '{id}' text"), NullIfEmpty(o.Item), NullIfEmpty(o.Zone),
            NullIfEmpty(o.Carrying), o.Requires ?? [], NullIfEmpty(o.Place), NullIfEmpty(o.Area), NullIfEmpty(o.Unit),
            Range(o.RadiusM ?? 15, 1, 100, $"objective '{id}' radius_m") * 100, o.Hidden ?? false,
            o.HoldS is { } hold ? Range(hold, 10, 7200, $"objective '{id}' hold_s") * (long)Nmf.Sim.SimConstants.TicksPerSecond : 0);
    }

    /// <summary>Every required objective exists, and nothing requires itself round a loop.</summary>
    private static void CheckRequires(IReadOnlyList<ObjectiveSpec> objectives)
    {
        var byId = new Dictionary<string, ObjectiveSpec>();
        foreach (var o in objectives)
            if (!byId.TryAdd(o.Id, o))
                throw new ArgumentException($"duplicate objective id '{o.Id}'");
        foreach (var o in objectives)
            foreach (var r in o.Requires ?? [])
                if (!byId.ContainsKey(r))
                    throw new ArgumentException($"objective '{o.Id}' requires unknown objective '{r}'");
        var state = new Dictionary<string, int>(); // 1 visiting, 2 done
        void Visit(string id)
        {
            if (state.GetValueOrDefault(id) == 2)
                return;
            if (state.GetValueOrDefault(id) == 1)
                throw new ArgumentException($"objective requires form a loop through '{id}'");
            state[id] = 1;
            foreach (var r in byId[id].Requires ?? [])
                Visit(r);
            state[id] = 2;
        }
        foreach (var o in objectives)
            Visit(o.Id);
    }

    private static Localized Text(Dictionary<string, string>? text, string field)
    {
        if (text is null || !text.TryGetValue("en", out var en) || string.IsNullOrWhiteSpace(en))
            throw new ArgumentException($"{field} needs an English text ('en')");
        return new Localized(en, text.GetValueOrDefault("fi") is { Length: > 0 } fi ? fi : null);
    }

    private static PlanArrow Arrow(PlanYaml a, string where)
    {
        var kind = a.Kind switch
        {
            "attack" => PlanKind.Attack,
            "withdraw" => PlanKind.Withdraw,
            _ => throw new ArgumentException($"{where}: kind must be attack or withdraw, was '{a.Kind}'"),
        };
        var points = (a.Points ?? []).Select(p => p is { Count: 2 }
                ? new Nmf.Sim.Core.Vec2(p[0] * 100 + 50, p[1] * 100 + 50)
                : throw new ArgumentException($"{where}: points are [x, y] pairs in metres")).ToList();
        if (points.Count < 2)
            throw new ArgumentException($"{where}: a route needs at least 2 points");
        return new PlanArrow(kind, points);
    }

    private static T NotEmpty<T>(T? entry, string where) where T : class =>
        entry ?? throw new ArgumentException($"{where} is empty");

    private static int Range(int value, int min, int max, string field) =>
        value >= min && value <= max ? value : throw new ArgumentException($"{field} must be {min}..{max}, was {value}");

    private static string Required(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"missing field '{field}'") : value;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    internal sealed class MissionYaml
    {
        public string? Id { get; set; }
        public Dictionary<string, string>? Title { get; set; }
        public Dictionary<string, string>? Date { get; set; }
        public string? Map { get; set; }
        public Dictionary<string, string>? Briefing { get; set; }
        public ForcesYaml? Forces { get; set; }
        public List<ObjectiveYaml>? Objectives { get; set; }
        public Dictionary<string, Dictionary<string, string>>? Items { get; set; }
        public List<PlanYaml>? Plan { get; set; }
        public EnemyAiYaml? EnemyAi { get; set; }
        public Dictionary<string, Dictionary<string, string>>? Squads { get; set; }
        public bool? Debug { get; set; }
        public bool? Patrols { get; set; }
        public string? Start { get; set; }
        public TacticsYaml? Tactics { get; set; }
        public Dictionary<string, List<int>>? Places { get; set; }
        public Dictionary<string, ZoneYaml>? Zones { get; set; }
        public List<EventYaml>? Events { get; set; }
        public SupportYaml? Support { get; set; }
        public List<PhoneYaml>? Phones { get; set; }
        public WinterYaml? Winter { get; set; }
        public string? Light { get; set; }
        public Dictionary<string, string>? Group { get; set; }
        public int? Order { get; set; }
        public List<PropYaml>? Props { get; set; }
        public VariationYaml? Variation { get; set; }
        public List<LessonYaml>? Lessons { get; set; }
    }

    internal sealed class LessonYaml
    {
        public Dictionary<string, string>? Done { get; set; }
        public string? At { get; set; }
        public Dictionary<string, string>? Touch { get; set; }
        public Dictionary<string, string>? Mouse { get; set; }
    }

    internal sealed class VariationYaml
    {
        public int? Skills { get; set; }
        public string? Foxholes { get; set; }
        public Dictionary<string, SquadVariationYaml>? Squads { get; set; }
        public Dictionary<string, List<List<int>>>? Places { get; set; }
        public Dictionary<string, List<int>>? Delays { get; set; }
        public SurprisesYaml? Surprises { get; set; }
        public GroundYaml? Ground { get; set; }
        public int? Fog { get; set; }
    }

    internal sealed class SurprisesYaml
    {
        public List<int>? Pick { get; set; }
        public List<SurpriseYaml>? Of { get; set; }
    }

    internal sealed class SurpriseYaml
    {
        public string? Id { get; set; }
        public List<List<int>>? Spots { get; set; }
        public List<SoldierYaml>? Men { get; set; }
        public List<PropYaml>? Props { get; set; }
        public CacheYaml? Cache { get; set; }
        public bool? Hidden { get; set; }
        public Dictionary<string, string>? Message { get; set; }
    }

    internal sealed class CacheYaml
    {
        public int? Magazines { get; set; }
        public int? Grenades { get; set; }
        public int? Shells { get; set; }
        public string? Marks { get; set; }
    }

    internal sealed class GroundYaml
    {
        public List<int>? Min { get; set; }
        public List<int>? Max { get; set; }
        public Dictionary<string, int>? Kinds { get; set; }
    }

    internal sealed class SquadVariationYaml
    {
        public List<List<int>>? Spots { get; set; }
        public int? ScatterM { get; set; }
        public List<int>? Men { get; set; }
    }

    internal sealed class PlanYaml
    {
        public string? Kind { get; set; }
        public List<List<int>>? Points { get; set; }
    }

    internal sealed class ForcesYaml
    {
        public List<SoldierYaml>? Player { get; set; }
        public List<SoldierYaml>? Enemy { get; set; }
    }

    internal sealed class SoldierYaml
    {
        public bool? Stranded { get; set; }
        public string? Name { get; set; }
        public string? Weapon { get; set; }
        public string? Grenade { get; set; }
        public bool? Leader { get; set; }
        public int? Nerve { get; set; }
        public int? Morale { get; set; }
        public int? Marksmanship { get; set; }
        public int? Experience { get; set; }
        public int? Leadership { get; set; }
        public string? Squad { get; set; }
        public List<string>? Items { get; set; }
        public List<int>? At { get; set; }
        public string? State { get; set; }
        public bool? Searched { get; set; }
        public bool? Skis { get; set; }
        public bool? Ahkio { get; set; }
        public string? Specialty { get; set; }
    }

    internal sealed class PropYaml
    {
        public string? Kind { get; set; }
        public string? Place { get; set; }
        public List<int>? At { get; set; }
        public int? Heading { get; set; }
    }

    internal sealed class WinterYaml
    {
        public int? SnowCm { get; set; }
    }

    internal sealed class ObjectiveYaml
    {
        public string? Place { get; set; }
        public string? Area { get; set; }
        public string? Unit { get; set; }
        public int? RadiusM { get; set; }
        public int? HoldS { get; set; }
        public bool? Hidden { get; set; }
        public string? Id { get; set; }
        public string? Type { get; set; }
        public string? Item { get; set; }
        public string? Zone { get; set; }
        public string? Carrying { get; set; }
        public List<string>? Requires { get; set; }
        public Dictionary<string, string>? Text { get; set; }
    }

    internal sealed class SupportYaml
    {
        public MortarYaml? Mortar { get; set; }
    }

    internal sealed class MortarYaml
    {
        public int? He { get; set; }
        public List<int>? DelayS { get; set; }
        public string? Radio { get; set; }
    }

    internal sealed class ZoneYaml
    {
        public List<int>? Min { get; set; }
        public List<int>? Max { get; set; }
    }

    internal sealed class EventYaml
    {
        public string? Id { get; set; }
        public WhenYaml? When { get; set; }
        public List<DoYaml>? Do { get; set; }
    }

    internal sealed class WhenYaml
    {
        public int? AfterS { get; set; }
        public string? Objective { get; set; }
        public string? Event { get; set; }
        public string? Contact { get; set; }
        public WhenZoneYaml? Zone { get; set; }
        public WhenLossesYaml? Losses { get; set; }
        public string? Phone { get; set; }
    }

    internal sealed class PhoneYaml
    {
        public string? Id { get; set; }
        public string? Place { get; set; }
        public List<int>? At { get; set; }
        public List<List<int>>? Line { get; set; }
    }

    internal sealed class WhenZoneYaml
    {
        public string? Squad { get; set; }
        public string? Name { get; set; }
        public string? Side { get; set; }
    }

    internal sealed class WhenLossesYaml
    {
        public string? Side { get; set; }
        public int? AtLeast { get; set; }
    }

    internal sealed class DoYaml
    {
        public int? WaitS { get; set; }
        public Dictionary<string, string>? Message { get; set; }
        public SendYaml? Send { get; set; }
        public string? Release { get; set; }
        public string? Reveal { get; set; }
        public string? End { get; set; }
        public SearchYaml? Search { get; set; }
    }

    internal sealed class SearchYaml
    {
        public string? Squad { get; set; }
        public string? Zone { get; set; }
    }

    internal sealed class SendYaml
    {
        public string? Squad { get; set; }
        public string? To { get; set; }
        public string? Mode { get; set; }
    }

    internal sealed class TacticsYaml
    {
        public List<string>? Prefer { get; set; }
        public List<string>? Forbid { get; set; }
    }

    internal sealed class EnemyAiYaml
    {
        public bool? Counterattack { get; set; }
        public bool? Investigate { get; set; }
        public string? Tactic { get; set; }
        public string? Alertness { get; set; }
        public int? Flares { get; set; }
    }
}
