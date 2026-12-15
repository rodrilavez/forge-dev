using Forge.Core.Enums;
using Forge.Core.Rules;
using Forge.Infrastructure;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Forge.Infrastructure.Llm;
using Forge.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Forge.Tests;

public class IntakeHeuristicsTests
{
    private static RepoDigestInput Input(string? readme, Dictionary<string, string>? manifests = null, Dictionary<string, int>? languages = null) =>
        new("shop", readme, manifests ?? [], languages ?? new() { ["TypeScript"] = 10 }, [], []);

    [Fact]
    public void Suggest_TakesCoreJobFromFirstReadmeParagraph_AndStackFromManifests()
    {
        var readme = "# Shop\n\n![badge](x)\n\nAn online store where small businesses sell handmade products.\n\n## Setup";
        var manifests = new Dictionary<string, string> { ["package.json"] = """{ "dependencies": { "react": "19", "express": "5", "pg": "8" } } postgres""" };

        var draft = IntakeHeuristics.Suggest(Input(readme, manifests));

        Assert.Equal("An online store where small businesses sell handmade products.", draft.CoreJob);
        Assert.Equal("React + Express + PostgreSQL", draft.TargetStack);
        Assert.Null(draft.Audience); // never invented by rules
    }

    [Fact]
    public void Suggest_FallsBackToLanguages_WhenNoFrameworkIsRecognized()
    {
        var draft = IntakeHeuristics.Suggest(Input(null, languages: new() { ["Java"] = 7 }));

        Assert.Equal("Java", draft.TargetStack);
        Assert.Null(draft.CoreJob);
    }

    [Theory]
    [InlineData("""{"audience":"Students","coreJob":"Lend books","outOfScope":null,"targetStack":"Java"}""")]
    [InlineData("Here you go:\n```json\n{\"audience\":\"Students\",\"coreJob\":\"Lend books\",\"targetStack\":\"Java\"}\n```")]
    public void ParseLlmJson_ReadsPlainAndFencedJson(string text)
    {
        var draft = IntakeHeuristics.ParseLlmJson(text);

        Assert.Equal("Students", draft?.Audience);
        Assert.Equal("Lend books", draft?.CoreJob);
        Assert.Null(draft?.OutOfScope);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("I cannot tell.")]
    [InlineData("{ not json }")]
    [InlineData("""{"audience":null,"coreJob":null,"targetStack":null}""")]
    public void ParseLlmJson_ReturnsNull_WhenUnusable(string? text)
    {
        Assert.Null(IntakeHeuristics.ParseLlmJson(text));
    }
}

/// <summary>End-to-end tests of the automatic pipeline and the chat, on a real SQLite database and a fake LLM.</summary>
public sealed class AutomationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly string _repo = Path.Combine(Path.GetTempPath(), "forge-auto-" + Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _services;
    private readonly FakeLlm _llm = new();

    public AutomationTests()
    {
        _connection.Open();
        Directory.CreateDirectory(Path.Combine(_repo, "src/ui"));
        Directory.CreateDirectory(Path.Combine(_repo, "src/db"));
        File.WriteAllText(Path.Combine(_repo, "src/ui/Menu.ts"), "import { db } from '../db/client';\n");
        File.WriteAllText(Path.Combine(_repo, "src/db/client.ts"), "export const db = {};\nconst password = \"hunter2hunter2\";\n");
        File.WriteAllText(Path.Combine(_repo, "README.md"), "# Lib\n\nA tool that lends books to students of the campus library.\n");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);
        services.AddDbContext<ForgeDbContext>(o => o.UseSqlite(_connection)); // same connection for every scope
        services.AddSingleton<ILlmClient>(_llm);
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ForgeDbContext>().Database.EnsureCreated();
    }

    private async Task<int> CreateProjectAsync(IServiceProvider sp) =>
        (await sp.GetRequiredService<ProjectService>().CreateAsync(new CreateProjectRequest("Lib", _repo))).Id;

    [Fact]
    public async Task AutoSetup_WithoutApproval_StopsAtTheSpecReviewGate()
    {
        using var scope = _services.CreateScope();
        var sp = scope.ServiceProvider;
        var id = await CreateProjectAsync(sp);

        var result = await sp.GetRequiredService<AutoSetupService>().RunAsync(id, approveReviews: false);

        Assert.Equal(Phase.Spec, result.Phase);
        Assert.Equal(["Spec reviewed by the owner"], result.Pending);
        Assert.Equal("waiting", result.Steps.Last().Status);
        Assert.True(File.Exists(Path.Combine(_repo, ".claude/agents/developer.md")));
        var board = await sp.GetRequiredService<SprintService>().ListAsync(id);
        Assert.Single(board);
        var tickets = await sp.GetRequiredService<TicketService>().ListAsync(id);
        Assert.Contains(tickets, t => t.Title == "Remove hard-coded credentials" && t.SprintId == board[0].Id);
    }

    [Fact]
    public async Task AutoSetup_WithApproval_ReachesBuild_AndUsesTheLlmIntake()
    {
        _llm.Answer = """{"audience":"Campus students","coreJob":"Lend and return books","outOfScope":"Payments","targetStack":"TypeScript"}""";
        using var scope = _services.CreateScope();
        var sp = scope.ServiceProvider;
        var id = await CreateProjectAsync(sp);

        var result = await sp.GetRequiredService<AutoSetupService>().RunAsync(id, approveReviews: true);
        var project = await sp.GetRequiredService<ProjectService>().GetAsync(id);

        Assert.Equal(Phase.Build, result.Phase);
        Assert.Equal("Campus students", project.Intake.Audience);
        Assert.True(project.ContextGenerated);
        Assert.Equal(1, project.SprintCount);
    }

    [Fact]
    public async Task Chat_GroundsTheAnswerInProjectFacts_AndStoresHistory()
    {
        _llm.Answer = "Start with T-1: remove the hard-coded password.";
        using var scope = _services.CreateScope();
        var sp = scope.ServiceProvider;
        var id = await CreateProjectAsync(sp);
        await sp.GetRequiredService<AutoSetupService>().RunAsync(id, approveReviews: false);
        var chat = sp.GetRequiredService<ChatService>();

        var reply = await chat.SendAsync(id, "What should I fix first?");

        Assert.True(reply.Configured);
        Assert.Equal("Start with T-1: remove the hard-coded password.", reply.Assistant?.Content);
        Assert.Contains("Hard-coded credential committed", _llm.LastSystem);   // findings are in the context
        Assert.Contains("Remove hard-coded credentials", _llm.LastSystem);     // tickets too
        Assert.Equal(2, (await chat.HistoryAsync(id)).Count);
    }

    [Fact]
    public async Task Chat_WithoutLlm_ExplainsHowToConfigure_AndStoresNothing()
    {
        _llm.Configured = false;
        using var scope = _services.CreateScope();
        var sp = scope.ServiceProvider;
        var id = await CreateProjectAsync(sp);
        var chat = sp.GetRequiredService<ChatService>();

        var reply = await chat.SendAsync(id, "hi");

        Assert.False(reply.Configured);
        Assert.Contains("Llm:ApiKey", reply.Notice);
        Assert.Empty(await chat.HistoryAsync(id));
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
        Directory.Delete(_repo, recursive: true);
    }

    private sealed class FakeLlm : ILlmClient
    {
        public bool Configured { get; set; } = true;
        public string? Answer { get; set; }
        public string LastSystem { get; private set; } = "";
        public bool IsConfigured => Configured;

        public Task<string?> CompleteAsync(string feature, int? projectId, string system, string prompt, CancellationToken ct = default)
        {
            LastSystem = system;
            return Task.FromResult(feature == "intake-suggest" && Answer is not null && !Answer.TrimStart().StartsWith('{') ? null : Answer);
        }
    }
}
