using Forge.Core.Enums;
using Forge.Infrastructure.Data;
using Forge.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Forge.Infrastructure.Queue;

/// <summary>Consumer of the analysis queue. Runs in the background for the lifetime of the app.</summary>
public class AnalysisWorker(IAnalysisQueue queue, IServiceScopeFactory scopes, ILogger<AnalysisWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var jobId in queue.ReadAllAsync(stoppingToken))
        {
            // A new scope per job: DbContext is not thread-safe and must not live as long as the worker.
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ForgeDbContext>();
            var analysis = scope.ServiceProvider.GetRequiredService<AnalysisService>();

            var job = await db.AnalysisJobs.FindAsync([jobId], stoppingToken);
            if (job is null) continue;

            job.Status = JobStatus.Running;
            await db.SaveChangesAsync(stoppingToken);
            try
            {
                await analysis.RunAsync(job.ProjectId, stoppingToken);
                job.Status = JobStatus.Done;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Analysis job {JobId} failed", jobId);
                job.Status = JobStatus.Failed;
                job.Error = ex.Message;
            }
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(stoppingToken);
        }
    }
}
