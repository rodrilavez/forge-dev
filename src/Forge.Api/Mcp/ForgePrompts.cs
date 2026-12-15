using System.ComponentModel;
using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Services;
using Forge.Infrastructure.Skills;
using ModelContextProtocol.Server;

namespace Forge.Api.Mcp;

/// <summary>
/// Skills served over MCP as prompts. The client loads them from Forge, so nothing is installed on the user's machine.
/// </summary>
[McpServerPromptType]
public static class ForgePrompts
{
    [McpServerPrompt(Name = "load_skill"), Description("Load a Forge skill checklist (security, qa, design, backend, architecture) to guide a review or an implementation.")]
    public static string LoadSkill(SkillCatalog skills, [Description("Skill name: security, qa, design, backend or architecture")] string skill)
    {
        try
        {
            var s = skills.Get(skill);
            return $"Apply the following skill. Follow its checklist and report in the format it asks for.\n\n{s.Content}";
        }
        catch (NotFoundException ex)
        {
            return ex.Message;
        }
    }

    [McpServerPrompt(Name = "start_ticket"), Description("Start working on the next ticket of a project the professional way: read context, plan, then implement according to the build mode.")]
    public static string StartTicket([Description("Project id")] int projectId) =>
        $"""
        You are working on Forge project {projectId}.
        1. Call get_next_task for project {projectId} and read the guidance; respect the build mode it states.
        2. Call query_code_graph (with the files the ticket mentions) to see only the relevant part of the codebase.
        3. Read CLAUDE.md and docs/spec.md in the repository before proposing changes.
        4. Propose a short plan and wait for approval. Then work in small steps with tests.
        5. When done, call update_task_status to move the ticket to InReview and run_review with mode 'host'.
        """;

    [McpServerPrompt(Name = "run_agent_team"), Description(
        "Run the next ticket through the Forge agent team (architect → developer → QA → security → code review), " +
        "respecting the project's build mode. Requires the context files to be applied so .claude/agents exists.")]
    public static async Task<string> RunAgentTeam(ProjectService projects, [Description("Project id")] int projectId)
    {
        try
        {
            var project = await projects.FindAsync(projectId);
            return AgentTeamTemplates.Orchestration(project);
        }
        catch (NotFoundException ex)
        {
            return ex.Message;
        }
    }
}
