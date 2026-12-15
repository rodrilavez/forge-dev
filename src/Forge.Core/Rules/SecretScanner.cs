using System.Text.RegularExpressions;

namespace Forge.Core.Rules;

/// <summary>A line that looks like it contains a secret. The secret value itself is never kept.</summary>
public sealed record SecretHit(int Line, string Rule);

/// <summary>
/// Finds secrets committed in source files with line-by-line regular expressions.
/// Deterministic and cheap: no LLM involved.
/// </summary>
public static partial class SecretScanner
{
    private static readonly (string Rule, Regex Pattern)[] Rules =
    [
        ("Hard-coded credential", HardCodedCredential()),
        ("Password in connection string", ConnectionStringPassword()),
        ("AWS access key", AwsAccessKey()),
        ("Private key", PrivateKey()),
    ];

    public static IReadOnlyList<SecretHit> Scan(string content)
    {
        var hits = new List<SecretHit>();
        var lines = content.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            foreach (var (rule, pattern) in Rules)
            {
                if (pattern.IsMatch(lines[i]))
                {
                    hits.Add(new SecretHit(i + 1, rule));
                    break; // one hit per line is enough
                }
            }
        }
        return hits;
    }

    // password = "abcd", api_key: 'xyz123', db.password="secret"
    [GeneratedRegex("""(?i)\b(password|passwd|pwd|secret|token|api[_-]?key|apikey|client[_-]?secret)\b["']?\s*[:=]\s*["'][^"'\s]{4,}["']""")]
    private static partial Regex HardCodedCredential();

    // Server=...;Password=abc123;  or  pwd=abc123 inside a connection string
    [GeneratedRegex("""(?i)(;|^|\s|")(password|pwd)\s*=\s*[^;"'\s{}$]{3,}\s*;""")]
    private static partial Regex ConnectionStringPassword();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b")]
    private static partial Regex AwsAccessKey();

    [GeneratedRegex(@"-----BEGIN (RSA |EC |OPENSSH |DSA )?PRIVATE KEY-----")]
    private static partial Regex PrivateKey();
}
