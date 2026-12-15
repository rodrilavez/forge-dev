namespace Forge.Core.Rules;

/// <summary>Maps file extensions to language names.</summary>
public static class Languages
{
    public const string CSharp = "C#";
    public const string TypeScript = "TypeScript";
    public const string JavaScript = "JavaScript";
    public const string Python = "Python";
    public const string Java = "Java";

    private static readonly Dictionary<string, string> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = CSharp,
        [".ts"] = TypeScript,
        [".tsx"] = TypeScript,
        [".js"] = JavaScript,
        [".jsx"] = JavaScript,
        [".mjs"] = JavaScript,
        [".cjs"] = JavaScript,
        [".py"] = Python,
        [".java"] = Java,
        [".kt"] = "Kotlin",
        [".go"] = "Go",
        [".rb"] = "Ruby",
        [".php"] = "PHP",
        [".swift"] = "Swift",
        [".c"] = "C",
        [".h"] = "C/C++ header",
        [".cpp"] = "C++",
        [".cc"] = "C++",
        [".rs"] = "Rust",
        [".html"] = "HTML",
        [".css"] = "CSS",
        [".scss"] = "CSS",
        [".sql"] = "SQL",
        [".vue"] = "Vue",
    };

    /// <summary>Returns the language for a file name, or null when it is not source code.</summary>
    public static string? FromPath(string path) =>
        ByExtension.TryGetValue(Path.GetExtension(path), out var language) ? language : null;

    /// <summary>Languages whose imports Forge can turn into graph edges.</summary>
    public static bool HasImportParser(string language) =>
        language is CSharp or TypeScript or JavaScript or Python or Java;
}
