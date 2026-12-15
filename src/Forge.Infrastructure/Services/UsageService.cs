using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Forge.Infrastructure.Llm;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class UsageService(ForgeDbContext db, ILlmClient llm)
{
    public async Task<UsageDto> GetAsync(int projectId, CancellationToken ct = default)
    {
        var rows = await db.LlmUsages.AsNoTracking().Where(u => u.ProjectId == projectId).ToListAsync(ct);
        var byFeature = rows.GroupBy(u => u.Feature)
            .Select(g => new FeatureUsageDto(g.Key, g.Count(), g.Sum(u => u.InputTokens + u.OutputTokens)))
            .OrderByDescending(f => f.Tokens).ToList();
        return new UsageDto(rows.Count, rows.Count(u => u.CacheHit), rows.Sum(u => u.InputTokens), rows.Sum(u => u.OutputTokens),
            byFeature, llm.IsConfigured);
    }
}
