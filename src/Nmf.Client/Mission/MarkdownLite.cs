using System.Text;
using System.Text.RegularExpressions;

namespace Nmf.Client.Mission;

/// <summary>Turns the little markdown briefings use (# and ## headings, - lists, **bold**) into Godot BBCode.</summary>
public static partial class MarkdownLite
{
    public static string ToBbcode(string markdown)
    {
        var sb = new StringBuilder();
        foreach (var raw in Paragraphs(markdown))
        {
            string line = Inline(raw.Replace("[", "[lb]"));
            if (line.StartsWith("## ", StringComparison.Ordinal))
                sb.Append("[font_size=19][b]").Append(line[3..]).Append("[/b][/font_size]\n");
            else if (line.StartsWith("# ", StringComparison.Ordinal))
                sb.Append("[font_size=24][b]").Append(line[2..]).Append("[/b][/font_size]\n");
            else if (line.StartsWith("- ", StringComparison.Ordinal))
                sb.Append("  • ").Append(line[2..]).Append('\n');
            else
                sb.Append(line).Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>A line break inside a paragraph or a list item only wraps the text in the file: the screen has a width of its own.</summary>
    private static List<string> Paragraphs(string markdown)
    {
        var lines = new List<string>();
        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length > 0 && !StartsBlock(line) && lines is [.., { Length: > 0 } last] && !last.StartsWith('#'))
                lines[^1] = last + " " + line;
            else
                lines.Add(line);
        }
        return lines;
    }

    private static bool StartsBlock(string line) => line.StartsWith('#') || line.StartsWith("- ", StringComparison.Ordinal);

    private static string Inline(string line) => Bold().Replace(line, "[b]$1[/b]");

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();
}
