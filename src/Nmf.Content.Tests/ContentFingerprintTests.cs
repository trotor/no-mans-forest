namespace Nmf.Content.Tests;

public sealed class ContentFingerprintTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nmf-fingerprint").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Core(string name, params (string File, string Text)[] files)
    {
        string core = Path.Combine(_root, name);
        foreach (var (file, text) in files)
        {
            string path = Path.Combine(core, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        return core;
    }

    [Fact]
    public void The_same_content_has_the_same_name_wherever_it_lies()
    {
        string a = ContentFingerprint.Of(Core("a", ("missions/x/mission.yaml", "1"), ("weapons/w.yaml", "2")));
        Assert.Equal(16, a.Length);
        Assert.Equal(a, ContentFingerprint.Of(Core("b", ("weapons/w.yaml", "2"), ("missions/x/mission.yaml", "1"))));
    }

    [Fact]
    public void Changed_renamed_and_added_files_change_it_but_not_pictures_and_sounds()
    {
        string a = ContentFingerprint.Of(Core("a", ("missions/x/mission.yaml", "1"), ("weapons/w.yaml", "2")));
        string[] others =
        [
            ContentFingerprint.Of(Core("b", ("missions/x/mission.yaml", "1"), ("weapons/w.yaml", "3"))),
            ContentFingerprint.Of(Core("c", ("missions/x/mission.yaml", "1"), ("weapons/v.yaml", "2"))),
            ContentFingerprint.Of(Core("d", ("missions/x/mission.yaml", "1"), ("weapons/w.yaml", "2"), ("maps/m.tmx", ""))),
        ];
        Assert.DoesNotContain(a, others);
        Assert.Equal(3, others.Distinct().Count());
        Assert.Equal(a, ContentFingerprint.Of(Core("e", ("missions/x/mission.yaml", "1"), ("weapons/w.yaml", "2"), ("audio/a.yaml", "z"), ("maps/.DS_Store", "z"))));
    }
}
