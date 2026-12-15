using Forge.Infrastructure.Contracts;

namespace Forge.Infrastructure.Skills;

public class SkillOptions
{
    /// <summary>Folder that contains one sub-folder per skill with a SKILL.md file.</summary>
    public string Path { get; set; } = "skills";
}

/// <summary>Reads the skill checklists from disk. Skills are plain markdown so anyone can add one without code.</summary>
public class SkillCatalog(Microsoft.Extensions.Options.IOptions<SkillOptions> options)
{
    private readonly string _root = options.Value.Path;

    public IReadOnlyList<SkillDto> List()
    {
        if (!Directory.Exists(_root)) return [];
        return Directory.EnumerateDirectories(_root)
            .Select(d => Load(System.IO.Path.GetFileName(d)))
            .OfType<SkillDto>()
            .OrderBy(s => s.Name)
            .ToList();
    }

    public SkillDto Get(string name) =>
        Load(name) ?? throw new NotFoundException($"Skill '{name}' not found. Available: {string.Join(", ", List().Select(s => s.Name))}");

    private SkillDto? Load(string name)
    {
        if (name.Contains("..") || name.Contains('/') || name.Contains('\\')) return null;
        var file = System.IO.Path.Combine(_root, name.ToLowerInvariant(), "SKILL.md");
        if (!File.Exists(file)) return null;
        var content = File.ReadAllText(file);
        var title = content.Split('\n').FirstOrDefault(l => l.StartsWith("# "))?[2..].Trim() ?? name;
        return new SkillDto(name.ToLowerInvariant(), title, content);
    }
}
