using System.Text.RegularExpressions;

namespace Forge.Core.Rules;

/// <summary>
/// Flags SQL built by concatenating strings, e.g. "SELECT * FROM users WHERE id=" + id.
/// That pattern is the classic cause of SQL injection.
/// </summary>
public static partial class SqlConcatenationDetector
{
    public static IReadOnlyList<int> FindLines(string content)
    {
        var result = new List<int>();
        var lines = content.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (Pattern().IsMatch(lines[i])) result.Add(i + 1);
        }
        return result;
    }

    [GeneratedRegex("""(?i)["'`]\s*(SELECT|INSERT|UPDATE|DELETE)\b[^\n]*?["'`]\s*\+""")]
    private static partial Regex Pattern();
}
