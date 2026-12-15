using System.Text.RegularExpressions;

namespace Forge.Core.Rules;

/// <summary>
/// Extracts what a source file imports, without compiling it.
/// Regex-based on purpose: good enough for a dependency map, works for any language we add a pattern for.
/// </summary>
public static partial class ImportParser
{
    /// <summary>Raw import targets as written in the file (e.g. "./utils", ".models", "com.x.Y", "App.Data").</summary>
    public static IReadOnlyList<string> Parse(string language, string content) => language switch
    {
        Languages.TypeScript or Languages.JavaScript => ParseJs(content),
        Languages.Python => ParsePython(content),
        Languages.Java => Matches(JavaImport(), content),
        Languages.CSharp => Matches(CSharpUsing(), content),
        _ => [],
    };

    /// <summary>The package (Java) or namespace (C#) a file declares, used to resolve imports.</summary>
    public static string? ParseDeclaration(string language, string content)
    {
        var match = language switch
        {
            Languages.Java => JavaPackage().Match(content),
            Languages.CSharp => CSharpNamespace().Match(content),
            _ => Match.Empty,
        };
        return match.Success ? match.Groups[1].Value : null;
    }

    private static List<string> ParseJs(string content)
    {
        var result = Matches(JsImportFrom(), content);
        result.AddRange(Matches(JsRequireOrDynamic(), content));
        return result.Distinct().ToList();
    }

    private static List<string> ParsePython(string content)
    {
        var result = new List<string>();
        foreach (Match m in PythonFrom().Matches(content))
        {
            var module = m.Groups[1].Value;
            if (module.Trim('.').Length == 0)
            {
                // "from . import a, b" → ".a", ".b"
                foreach (var name in m.Groups[2].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    result.Add(module + name.Split(' ')[0]);
            }
            else
            {
                result.Add(module);
            }
        }
        foreach (Match m in PythonImport().Matches(content))
        {
            foreach (var name in m.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                result.Add(name.Split(' ')[0]);
        }
        return result.Distinct().ToList();
    }

    private static List<string> Matches(Regex regex, string content) =>
        regex.Matches(content).Select(m => m.Groups[1].Value).Distinct().ToList();

    [GeneratedRegex("""(?m)^\s*(?:import|export)\s[^;'"]*?from\s+['"]([^'"]+)['"]""")]
    private static partial Regex JsImportFrom();

    [GeneratedRegex("""(?:require|import)\(\s*['"]([^'"]+)['"]\s*\)""")]
    private static partial Regex JsRequireOrDynamic();

    [GeneratedRegex(@"(?m)^[ \t]*from[ \t]+(\.*[\w\.]*)[ \t]+import[ \t]+\(?([\w \t,]+)")]
    private static partial Regex PythonFrom();

    [GeneratedRegex(@"(?m)^\s*import\s+([\w\.]+(?:\s+as\s+\w+)?(?:\s*,\s*[\w\.]+(?:\s+as\s+\w+)?)*)\s*$")]
    private static partial Regex PythonImport();

    [GeneratedRegex(@"(?m)^\s*import\s+(?:static\s+)?([\w\.]+(?:\.\*)?)\s*;")]
    private static partial Regex JavaImport();

    [GeneratedRegex(@"(?m)^\s*package\s+([\w\.]+)\s*;")]
    private static partial Regex JavaPackage();

    [GeneratedRegex(@"(?m)^\s*(?:global\s+)?using\s+(?!static\b)(?!\w+\s*=)([\w\.]+)\s*;")]
    private static partial Regex CSharpUsing();

    [GeneratedRegex(@"(?m)^\s*namespace\s+([\w\.]+)")]
    private static partial Regex CSharpNamespace();
}
