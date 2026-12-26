using System.Security.Cryptography;
using System.Text;

namespace Nmf.Content;

/// <summary>
/// A short name for the content a game is played with: a save made with other content cannot be gone on with, and this tells
/// so without playing it again (spec 2026-12-25-touch-ui-tips-design §7). Pictures and sounds change no fight and are left out.
/// </summary>
public static class ContentFingerprint
{
    private static readonly string[] Matters = ["campaigns", "grenades", "maps", "missions", "tactics", "tilesets", "weapons"];
    private static readonly string[] Kinds = [".yaml", ".yml", ".tmx", ".tsx"];

    public static string Of(string coreDirectory)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string folder in Matters)
        {
            string path = Path.Combine(coreDirectory, folder);
            if (!Directory.Exists(path))
                continue;
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                         .Where(f => Kinds.Contains(Path.GetExtension(f).ToLowerInvariant()))
                         .Select(f => Path.GetRelativePath(coreDirectory, f).Replace('\\', '/')).Order(StringComparer.Ordinal))
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(coreDirectory, file));
                hash.AppendData(Encoding.UTF8.GetBytes($"{file}\n{bytes.Length}\n"));
                hash.AppendData(bytes);
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset())[..16].ToLowerInvariant();
    }
}
