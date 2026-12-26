using Nmf.Content.Missions;

namespace Nmf.Content.Tests;

/// <summary>iOS compiles ahead of time: a collection without a named constructor would only fail on the phone.</summary>
public class YamlTypesTests
{
    [Fact]
    public void Every_collection_in_the_yaml_classes_has_a_constructor()
    {
        var yaml = typeof(MissionLoader).Assembly.GetTypes().Where(t => t.Name.EndsWith("Yaml", StringComparison.Ordinal)).ToList();
        var collections = yaml.SelectMany(t => t.GetProperties()).SelectMany(p => Collections(p.PropertyType)).Distinct().ToList();
        Assert.True(collections.Count >= 20);
        Assert.Empty(collections.Where(c => !YamlTypes.Knows(c)).Select(c => c.ToString()));
    }

    private static IEnumerable<Type> Collections(Type type)
    {
        if (!type.IsGenericType)
            return [];
        var inner = type.GetGenericArguments().SelectMany(Collections);
        return type.GetGenericTypeDefinition() is var d && (d == typeof(List<>) || d == typeof(Dictionary<,>)) ? inner.Prepend(type) : inner;
    }
}
