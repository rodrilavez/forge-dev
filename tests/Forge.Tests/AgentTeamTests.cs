using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;

namespace Forge.Tests;

public class AgentTeamTests
{
    private static Project NewProject(BuildMode mode) =>
        new() { Id = 7, Name = "Library", RepoPath = "/tmp", Mode = mode, Audience = "Students", CoreJob = "Lend books" };

    [Fact]
    public void Files_CreatesOneSubagentPerRole_WithValidFrontmatter()
    {
        var files = AgentTeamTemplates.Files(NewProject(BuildMode.Guided));

        Assert.Equal(6, files.Count);
        Assert.All(files, f =>
        {
            Assert.StartsWith(".claude/agents/", f.Path);
            Assert.StartsWith("---\nname: ", f.Content.Replace("\r\n", "\n"));
            Assert.Contains("description: ", f.Content);
            Assert.Contains("tools: ", f.Content);
            Assert.Contains("mcp__forge__*", f.Content); // without it, a subagent with a tools list cannot call Forge
        });
    }

    [Fact]
    public void Developer_WritesCodeOnlyInAutopilot()
    {
        var autopilot = AgentTeamTemplates.Roles(NewProject(BuildMode.Autopilot)).Single(r => r.Name == "developer");
        var guided = AgentTeamTemplates.Roles(NewProject(BuildMode.Guided)).Single(r => r.Name == "developer");

        Assert.Contains("Edit", autopilot.Tools);
        Assert.DoesNotContain("Edit", guided.Tools);
        Assert.Contains("mentor", guided.Body);
    }

    [Fact]
    public void Reviewers_CannotEditCode()
    {
        var roles = AgentTeamTemplates.Roles(NewProject(BuildMode.Autopilot));

        foreach (var name in new[] { "architect", "security-reviewer", "code-reviewer", "product-manager" })
            Assert.DoesNotContain("Edit", roles.Single(r => r.Name == name).Tools);
    }

    [Fact]
    public void Orchestration_UsesForgeToolsAndLeavesDoneToTheHuman()
    {
        var text = AgentTeamTemplates.Orchestration(NewProject(BuildMode.Autopilot));

        Assert.Contains("get_next_task (projectId 7)", text);
        Assert.Contains("update_task_status", text);
        Assert.Contains("Never move the ticket to Done yourself", text);
    }
}
