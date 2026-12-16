using Forge.Infrastructure.Data;
using Forge.Infrastructure.Llm;
using Forge.Infrastructure.Queue;
using Forge.Infrastructure.Scanning;
using Forge.Infrastructure.Services;
using Forge.Infrastructure.Skills;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Forge.Infrastructure;

public static class DependencyInjection
{
    /// <summary>All infrastructure wiring in one place. Swapping SQLite for SQL Server happens here only.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<ForgeDbContext>(o =>
            o.UseSqlite(config.GetConnectionString("Forge") ?? "Data Source=forge.db"));

        services.Configure<LlmOptions>(config.GetSection("Llm"));
        services.Configure<SkillOptions>(config.GetSection("Skills"));
        services.AddHttpClient<ILlmClient, LlmClient>(c => c.Timeout = TimeSpan.FromSeconds(90));

        services.AddSingleton<IAnalysisQueue, ChannelAnalysisQueue>();
        services.AddHostedService<AnalysisWorker>();

        services.AddSingleton<RepoScanner>();
        services.AddSingleton<SkillCatalog>();
        services.AddScoped<LifecycleService>();
        services.AddScoped<ProjectService>();
        services.AddScoped<AnalysisService>();
        services.AddScoped<TicketService>();
        services.AddScoped<TeamService>();
        services.AddScoped<SprintService>();
        services.AddScoped<ContextService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<UsageService>();
        services.AddScoped<IntakeSuggestionService>();
        services.AddScoped<AutoSetupService>();
        services.AddScoped<ChatService>();
        services.AddScoped<ProjectReviewService>();
        services.AddScoped<DemoSeeder>();
        return services;
    }
}
