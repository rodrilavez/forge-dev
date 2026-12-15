namespace Forge.Core.Rules;

/// <summary>A source file given to the graph builder. Path is relative to the repo root with forward slashes.</summary>
public sealed record SourceFile(string Path, string Language, string Content);

public sealed record GraphNode(string Path, string Language, int FanIn, int FanOut);

public sealed record GraphEdge(string From, string To);

public sealed record CodeGraph(IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphEdge> Edges)
{
    /// <summary>Files ordered by how many others depend on them.</summary>
    public IEnumerable<GraphNode> MostCentral(int top) =>
        Nodes.OrderByDescending(n => n.FanIn).ThenByDescending(n => n.FanOut).ThenBy(n => n.Path).Take(top);
}

/// <summary>
/// Builds a dependency graph of a repository: one node per source file, one edge per import
/// that resolves to another file of the same repo. External libraries are ignored.
/// This is what lets an AI agent read a small subgraph instead of the whole codebase.
/// </summary>
public static class CodeGraphBuilder
{
    private static readonly string[] JsExtensions = [".ts", ".tsx", ".js", ".jsx", ".mjs", ".cjs"];

    public static CodeGraph Build(IReadOnlyCollection<SourceFile> files)
    {
        var paths = files.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);

        // Java: fully qualified class name → file. C#: namespace → files.
        var javaTypes = new Dictionary<string, string>(StringComparer.Ordinal);
        var javaPackages = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var csNamespaces = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            var declaration = ImportParser.ParseDeclaration(f.Language, f.Content);
            if (declaration is null) continue;
            if (f.Language == Languages.Java)
            {
                javaTypes[$"{declaration}.{System.IO.Path.GetFileNameWithoutExtension(f.Path)}"] = f.Path;
                Add(javaPackages, declaration, f.Path);
            }
            else if (f.Language == Languages.CSharp)
            {
                Add(csNamespaces, declaration, f.Path);
            }
        }

        var edges = new HashSet<GraphEdge>();
        foreach (var f in files)
        {
            if (!Languages.HasImportParser(f.Language)) continue;
            foreach (var spec in ImportParser.Parse(f.Language, f.Content))
            {
                foreach (var target in Resolve(f, spec, paths, javaTypes, javaPackages, csNamespaces))
                {
                    if (target != f.Path) edges.Add(new GraphEdge(f.Path, target));
                }
            }
        }

        var fanIn = edges.GroupBy(e => e.To).ToDictionary(g => g.Key, g => g.Count());
        var fanOut = edges.GroupBy(e => e.From).ToDictionary(g => g.Key, g => g.Count());
        var nodes = files
            .Select(f => new GraphNode(f.Path, f.Language, fanIn.GetValueOrDefault(f.Path), fanOut.GetValueOrDefault(f.Path)))
            .OrderBy(n => n.Path)
            .ToList();

        return new CodeGraph(nodes, edges.OrderBy(e => e.From).ThenBy(e => e.To).ToList());
    }

    private static IEnumerable<string> Resolve(
        SourceFile from, string spec, HashSet<string> paths,
        Dictionary<string, string> javaTypes, Dictionary<string, List<string>> javaPackages,
        Dictionary<string, List<string>> csNamespaces)
    {
        switch (from.Language)
        {
            case Languages.TypeScript or Languages.JavaScript:
                if (!spec.StartsWith('.')) yield break; // package import, not our file
                var basePath = Normalize(Combine(Directory(from.Path), spec));
                var candidates = new List<string> { basePath };
                candidates.AddRange(JsExtensions.Select(ext => basePath + ext));
                candidates.AddRange(JsExtensions.Select(ext => basePath + "/index" + ext));
                var hit = candidates.FirstOrDefault(paths.Contains);
                if (hit is not null) yield return hit;
                break;

            case Languages.Python:
                foreach (var p in ResolvePython(from, spec, paths)) yield return p;
                break;

            case Languages.Java:
                if (spec.EndsWith(".*"))
                {
                    if (javaPackages.TryGetValue(spec[..^2], out var inPackage))
                        foreach (var p in inPackage) yield return p;
                }
                else if (javaTypes.TryGetValue(spec, out var type))
                {
                    yield return type;
                }
                else if (spec.Contains('.') && javaTypes.TryGetValue(spec[..spec.LastIndexOf('.')], out var outer))
                {
                    yield return outer; // static import of a member: com.x.Y.method
                }
                break;

            case Languages.CSharp:
                if (csNamespaces.TryGetValue(spec, out var inNamespace))
                    foreach (var p in inNamespace) yield return p;
                break;
        }
    }

    private static IEnumerable<string> ResolvePython(SourceFile from, string spec, HashSet<string> paths)
    {
        var dots = spec.TakeWhile(c => c == '.').Count();
        var modulePath = spec[dots..].Replace('.', '/');

        if (dots > 0)
        {
            var dir = Directory(from.Path);
            for (var i = 1; i < dots; i++) dir = Directory(dir);
            var basePath = Normalize(Combine(dir, modulePath));
            foreach (var candidate in new[] { basePath + ".py", basePath + "/__init__.py" })
                if (paths.Contains(candidate)) { yield return candidate; yield break; }
            yield break;
        }

        // Absolute import: the module can live under the root or under a source folder like src/.
        var suffixes = new[] { modulePath + ".py", modulePath + "/__init__.py" };
        var match = paths
            .Where(p => suffixes.Any(s => p == s || p.EndsWith("/" + s, StringComparison.Ordinal)))
            .OrderBy(p => p.Length)
            .FirstOrDefault();
        if (match is not null) yield return match;
    }

    private static void Add(Dictionary<string, List<string>> map, string key, string value)
    {
        if (!map.TryGetValue(key, out var list)) map[key] = list = [];
        list.Add(value);
    }

    private static string Directory(string path)
    {
        var i = path.LastIndexOf('/');
        return i < 0 ? "" : path[..i];
    }

    private static string Combine(string dir, string relative) =>
        dir.Length == 0 ? relative : dir + "/" + relative;

    /// <summary>Resolves "." and ".." segments: "src/a/../b" → "src/b".</summary>
    private static string Normalize(string path)
    {
        var stack = new List<string>();
        foreach (var part in path.Split('/'))
        {
            if (part is "" or ".") continue;
            if (part == "..") { if (stack.Count > 0) stack.RemoveAt(stack.Count - 1); continue; }
            stack.Add(part);
        }
        return string.Join('/', stack);
    }
}
