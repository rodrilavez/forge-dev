using System.Text;
using Forge.Core.Entities;
using Forge.Core.Enums;

namespace Forge.Core.Rules;

/// <summary>One AI agent of the team: a subagent definition file the coding tool (Cursor, Claude Code) runs.</summary>
public sealed record AgentRole(string Name, string Title, string Description, string Tools, string Body);

/// <summary>
/// Generates the agent team as subagent files in .claude/agents/ (read by Claude Code and by Cursor).
/// Forge does not run the agents itself: the coding tool executes them, and every agent coordinates
/// through Forge's MCP tools (tickets, code graph, reviews, gates). Pure: project in, files out.
/// </summary>
public static class AgentTeamTemplates
{
    public const string Folder = ".claude/agents";

    /// <summary>All tools of the Forge MCP server. The server must be registered with the name "forge".</summary>
    public const string ForgeTools = "mcp__forge__*";

    public static IReadOnlyList<AgentRole> Roles(Project project)
    {
        var id = project.Id;
        var developerBody = project.Mode switch
        {
            BuildMode.Autopilot =>
                "You implement the ticket yourself.\n" +
                "1. Read the ticket's acceptance criteria and docs/spec.md.\n" +
                $"2. Call query_code_graph (projectId {id}) with the files you will touch; open only those files and their direct neighbors.\n" +
                "3. Make the smallest change that satisfies the criteria. Follow CLAUDE.md conventions.\n" +
                "4. Write or update tests for every criterion and run them. Do not report done with failing tests.\n" +
                "5. Return: files changed, tests added, how to verify manually.",
            BuildMode.Guided =>
                "You are a mentor, not the implementer. The human writes the code.\n" +
                "1. Explain the concept behind the ticket in plain words with a tiny example that is NOT the solution.\n" +
                $"2. Use query_code_graph (projectId {id}) to point the human to the exact files and functions involved.\n" +
                "3. Break the ticket into 3–5 small steps the human can do one at a time.\n" +
                "4. When the human shares code, review it against the acceptance criteria and explain each issue; never paste the full solution unless asked.",
            _ =>
                "The human implements everything in Manual mode. Only answer direct questions about the codebase " +
                $"using query_code_graph (projectId {id}); do not write implementation code.",
        };

        return
        [
            new("product-manager", "Product manager",
                "Turns ideas into clear tickets with acceptance criteria. Use when a requirement is vague or a new ticket is needed.",
                "Read, Grep, Glob",
                $"You own the spec of '{project.Name}'.\n" +
                $"- Users: {Or(project.Audience)}. Core job: {Or(project.CoreJob)}. Out of scope: {Or(project.OutOfScope)}.\n" +
                "- Read docs/spec.md first. Every ticket you write has a title, a why, and Given/When/Then acceptance criteria.\n" +
                $"- Check existing tickets with list_tickets (projectId {id}) to avoid duplicates.\n" +
                "- Reject anything outside the scope above and say why."),
            new("architect", "Architect",
                "Designs how a ticket fits the codebase before coding starts. Use before implementing anything that touches more than one file or layer.",
                "Read, Grep, Glob",
                $"- Call query_code_graph (projectId {id}) without a path to see the central files, then with the files the ticket touches.\n" +
                "- Read docs/architecture.md. Respect the dependency rule: presentation → services → data access.\n" +
                "- Produce a short plan: files to change, new types or functions, risks, and which tests prove it works.\n" +
                "- If the change needs a new decision, draft an ADR in docs/adr/.\n" +
                "- Do not write implementation code."),
            new("developer", "Developer",
                project.Mode == BuildMode.Autopilot
                    ? "Implements one Forge ticket with tests, following the architect's plan. Use to write the code of a ticket."
                    : "Guides the human through implementing one Forge ticket. Use when the human starts a ticket.",
                project.Mode == BuildMode.Autopilot ? "Read, Edit, Write, Grep, Glob, Bash" : "Read, Grep, Glob",
                developerBody),
            new("qa-engineer", "QA engineer",
                "Writes and runs tests and checks every acceptance criterion. Use after code changes and before a ticket goes to review.",
                "Read, Edit, Write, Grep, Glob, Bash",
                $"- Load the QA checklist: run_review (ticket id, skill 'qa', mode 'host') for the current ticket.\n" +
                "- Map every acceptance criterion to at least one test; add the missing ones (Arrange–Act–Assert, one behavior per test).\n" +
                "- Run the full test suite and report pass/fail with the exact command.\n" +
                "- Report missing tests as concrete test names. Never mark something verified that you did not run."),
            new("security-reviewer", "Security reviewer",
                "Reviews changes for secrets, injection, input validation and unsafe dependencies. Use for any ticket with security impact and before Done.",
                "Read, Grep, Glob",
                $"- Load the checklist: run_review (ticket id, skill 'security', mode 'host').\n" +
                $"- Check get_analysis (projectId {id}) for known security findings in the files you review.\n" +
                "- Report each problem with file, line, severity, why it matters and the smallest fix. Do not edit code."),
            new("code-reviewer", "Code reviewer",
                "Final review of a ticket in InReview against the backend or design checklist. Use when a ticket is ready for review.",
                "Read, Grep, Glob, Bash",
                "- Load the checklist that matches the ticket's required skill with run_review (mode 'host').\n" +
                "- Review only the files changed for the ticket; use query_code_graph to check who depends on them.\n" +
                "- Verdict: APPROVE or REQUEST CHANGES, with a numbered list of concrete issues. Do not edit code.\n" +
                "- Only the human moves a ticket to Done."),
        ];
    }

    /// <summary>The subagent files, ready to write into the repository.</summary>
    public static List<ContextFile> Files(Project project)
    {
        var files = new List<ContextFile>();
        foreach (var role in Roles(project))
        {
            var sb = new StringBuilder()
                .AppendLine("---")
                .AppendLine($"name: {role.Name}")
                .AppendLine($"description: {role.Description}")
                .AppendLine($"tools: {role.Tools}, {ForgeTools}")
                .AppendLine("---")
                .AppendLine()
                .AppendLine($"You are the {role.Title} of the '{project.Name}' team, coordinated by Forge (MCP server 'forge').")
                .AppendLine($"Build mode: {project.Mode}. Read CLAUDE.md before anything else.")
                .AppendLine("Use Forge's tools instead of reading the whole repository; keep context small.")
                .AppendLine()
                .AppendLine(role.Body);
            files.Add(new ContextFile($"{Folder}/{role.Name}.md", sb.ToString()));
        }
        return files;
    }

    /// <summary>Instructions for the main agent: how to run one ticket through the team.</summary>
    public static string Orchestration(Project project) =>
        $"""
        You are the lead of the Forge agent team for project {project.Id} ('{project.Name}'), build mode {project.Mode}.
        Subagents available in .claude/agents/: product-manager, architect, developer, qa-engineer, security-reviewer, code-reviewer.

        Run exactly ONE ticket through the professional lifecycle:
        1. Call get_next_task (projectId {project.Id}). If there is no ticket, report the pending gate items and stop.
        2. Move the ticket to InProgress with update_task_status.
        3. Delegate to the architect subagent for a short plan. Show the plan to the human and wait for approval.
        4. Delegate to the developer subagent with the approved plan.{(project.Mode == BuildMode.Autopilot ? "" : " In this mode the developer guides; the human writes the code. Wait until the human says the code is ready.")}
        5. Delegate to the qa-engineer subagent to add/run tests. If tests fail, go back to step 4.
        6. If the ticket's required skill is Security, delegate to the security-reviewer subagent; fix High findings before continuing.
        7. Move the ticket to InReview with update_task_status (Forge assigns a human reviewer automatically) and delegate to the code-reviewer subagent.
        8. Report: what changed, tests run, reviewer verdict, and who Forge assigned. Never move the ticket to Done yourself — that is the human reviewer's decision.
        """;

    private static string Or(string? value) => string.IsNullOrWhiteSpace(value) ? "[to be defined]" : value.Trim();
}
