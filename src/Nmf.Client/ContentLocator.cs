namespace Nmf.Client;

public static class ContentLocator
{
    /// <summary>
    /// Walks up from <paramref name="startDirectory"/> to the nearest folder containing content/core; in a Mac program it lies in
    /// Resources beside the program's own folder (the App Store's sandbox lets the game read nothing outside itself).
    /// </summary>
    public static string? FindContentRoot(string startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
            return null; // e.g. res:// in an exported game
        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            foreach (var content in new[] { Path.Combine(dir.FullName, "content"), Path.Combine(dir.FullName, "Resources", "content") })
                if (Directory.Exists(Path.Combine(content, "core")))
                    return content;
        }
        return null;
    }
}
