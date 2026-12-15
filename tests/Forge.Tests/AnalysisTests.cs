using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;
using Forge.Infrastructure.Llm;
using Forge.Infrastructure.Scanning;

namespace Forge.Tests;

public class RepoScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "forge-test-" + Guid.NewGuid().ToString("N"));

    public RepoScannerTests()
    {
        Write("src/ui/Menu.ts", "import { db } from '../db/client';\n// TODO: refactor\nconst q = \"SELECT * FROM x WHERE id=\" + id;");
        Write("src/db/client.ts", "export const db = {};\nconst password = \"hunter2hunter2\";");
        Write("src/app.test.ts", "test('x', () => {});");
        Write("node_modules/lib/index.js", "const password = \"should-be-skipped\";");
        Write("README.md", "# Demo");
        Write(".gitignore", "node_modules");
    }

    [Fact]
    public void Scan_CollectsFactsAndSkipsDependencyFolders()
    {
        var result = new RepoScanner().Scan(_root);
        var facts = result.Facts;

        Assert.True(facts.HasTests);
        Assert.True(facts.HasReadme);
        Assert.True(facts.HasGitignore);
        Assert.False(facts.HasCi);
        Assert.Equal(3, facts.Languages["TypeScript"]);
        Assert.Equal(1, facts.TodoCount);
        Assert.Single(facts.Secrets); // the node_modules one is skipped
        Assert.Equal("src/db/client.ts", facts.Secrets[0].Path);
        Assert.Single(facts.SqlConcatenations);
    }

    [Fact]
    public void AnalysisRules_ProduceSecurityAndLayeringFindings()
    {
        var scan = new RepoScanner().Scan(_root);
        var graph = CodeGraphBuilder.Build(scan.SourceFiles);

        var findings = AnalysisRules.Evaluate(scan.Facts, graph);

        Assert.Equal(Severity.High, findings[0].Severity); // most severe first
        Assert.Contains(findings, f => f.Area == FindingArea.Security && f.FilePath == "src/db/client.ts");
        Assert.Contains(findings, f => f.Title == "UI depends directly on data access");
        Assert.Contains(findings, f => f.Title == "No CI pipeline");
        Assert.DoesNotContain(findings, f => f.Title == "No tests found");
    }

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}

public class ContextTemplatesTests
{
    [Fact]
    public void Backlog_CreatesTicketsFromFindingsAndIntake()
    {
        var project = new Project { Name = "Demo", RepoPath = "/tmp", CoreJob = "Lend books" };
        var report = new AnalysisReport
        {
            HasTests = false, HasReadme = true, HasCi = false, HasGitignore = true,
            Findings = [new Finding { Area = FindingArea.Security, Severity = Severity.High, Title = "x", Detail = "y", FilePath = "a.java" }],
        };

        var backlog = ContextTemplates.Backlog(project, report);

        Assert.Contains(backlog, t => t.Title == "Remove hard-coded credentials" && t.Skill == SkillArea.Security);
        Assert.Contains(backlog, t => t.Skill == SkillArea.QA);
        Assert.Contains(backlog, t => t.Title == "Add a CI pipeline" && t.Phase == Phase.Deploy);
        Assert.Contains(backlog, t => t.Title.Contains("Lend books"));
        Assert.DoesNotContain(backlog, t => t.Title == "Write the README");
    }

    [Fact]
    public void Build_UsesTheLlmSpecWhenGiven_AndTemplateOtherwise()
    {
        var project = new Project { Name = "Demo", RepoPath = "/tmp" };

        var withLlm = ContextTemplates.Build(project, null, [], [], specOverride: "# LLM spec");
        var withoutLlm = ContextTemplates.Build(project, null, [], []);

        Assert.Equal("# LLM spec", withLlm.Single(f => f.Path == ContextTemplates.Spec).Content);
        Assert.Contains("[to be defined]", withoutLlm.Single(f => f.Path == ContextTemplates.Spec).Content);
        Assert.Equal(4, withoutLlm.Count);
    }
}

public class LlmClientTests
{
    [Fact]
    public void Hash_IsStableAndSensitiveToEveryInput()
    {
        var a = LlmClient.Hash("model", "system", "prompt");

        Assert.Equal(a, LlmClient.Hash("model", "system", "prompt"));
        Assert.NotEqual(a, LlmClient.Hash("model2", "system", "prompt"));
        Assert.NotEqual(a, LlmClient.Hash("model", "system", "prompt!"));
    }

    [Fact]
    public void Options_AreNotConfiguredWithoutProviderAndKey()
    {
        Assert.False(new LlmOptions().IsConfigured);
        Assert.False(new LlmOptions { Provider = "anthropic" }.IsConfigured);
        Assert.True(new LlmOptions { Provider = "anthropic", ApiKey = "k" }.IsConfigured);
    }
}
