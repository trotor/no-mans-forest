using YamlDotNet.Serialization;
using YamlDotNet.Serialization.ObjectFactories;
using static Nmf.Content.Audio.AudioCatalogLoader;
using static Nmf.Content.Campaigns.CampaignLoader;
using static Nmf.Content.Missions.MissionLoader;

namespace Nmf.Content;

/// <summary>
/// The collections of the YAML classes, each with its constructor by name: ahead-of-time compilation (iOS) keeps only the
/// constructors the code names (spec 2026-12-25-touch-ui-tips-design §8). A test finds a collection missing here.
/// </summary>
internal static class YamlTypes
{
    private static readonly Dictionary<Type, Func<object>> Make = new()
    {
        [typeof(Dictionary<string, CueYaml>)] = () => new Dictionary<string, CueYaml>(),
        [typeof(Dictionary<string, Dictionary<string, string>>)] = () => new Dictionary<string, Dictionary<string, string>>(),
        [typeof(Dictionary<string, int>)] = () => new Dictionary<string, int>(),
        [typeof(Dictionary<string, List<int>>)] = () => new Dictionary<string, List<int>>(),
        [typeof(Dictionary<string, List<List<int>>>)] = () => new Dictionary<string, List<List<int>>>(),
        [typeof(Dictionary<string, SquadVariationYaml>)] = () => new Dictionary<string, SquadVariationYaml>(),
        [typeof(Dictionary<string, ZoneYaml>)] = () => new Dictionary<string, ZoneYaml>(),
        [typeof(Dictionary<string, string>)] = () => new Dictionary<string, string>(),
        [typeof(List<ChapterYaml>)] = () => new List<ChapterYaml>(),
        [typeof(List<ManYaml>)] = () => new List<ManYaml>(),
        [typeof(List<int>)] = () => new List<int>(),
        [typeof(List<List<int>>)] = () => new List<List<int>>(),
        [typeof(List<DoYaml>)] = () => new List<DoYaml>(),
        [typeof(List<EventYaml>)] = () => new List<EventYaml>(),
        [typeof(List<LessonYaml>)] = () => new List<LessonYaml>(),
        [typeof(List<ObjectiveYaml>)] = () => new List<ObjectiveYaml>(),
        [typeof(List<PhoneYaml>)] = () => new List<PhoneYaml>(),
        [typeof(List<PlanYaml>)] = () => new List<PlanYaml>(),
        [typeof(List<PropYaml>)] = () => new List<PropYaml>(),
        [typeof(List<SoldierYaml>)] = () => new List<SoldierYaml>(),
        [typeof(List<SurpriseYaml>)] = () => new List<SurpriseYaml>(),
        [typeof(List<string>)] = () => new List<string>(),
    };

    public static bool Knows(Type collection) => Make.ContainsKey(collection);

    public static DeserializerBuilder Builder() =>
        new DeserializerBuilder().WithObjectFactory(new LambdaObjectFactory(t => Make.TryGetValue(t, out var make) ? make() : Activator.CreateInstance(t)!));
}
