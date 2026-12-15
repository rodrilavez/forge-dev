using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Forge.Infrastructure.Queue;
using Forge.Infrastructure.Scanning;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class AnalysisService(ForgeDbContext db, RepoScanner scanner, IAnalysisQueue queue, LifecycleService lifecycle)
{
    /// <summary>Creates a job and puts it on the queue. Returns immediately (HTTP 202).</summary>
    public async Task<AnalysisJobDto> QueueAsync(int projectId, CancellationToken ct = default)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
            throw new NotFoundException($"Project {projectId} not found.");
        var job = new AnalysisJob { ProjectId = projectId };
        db.AnalysisJobs.Add(job);
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(job.Id, ct);
        return job.ToDto();
    }

    public async Task<AnalysisJobDto> GetJobAsync(Guid jobId, CancellationToken ct = default) =>
        (await db.AnalysisJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new NotFoundException($"Analysis job {jobId} not found.")).ToDto();

    /// <summary>Used by the MCP tool so the agent gets the result in a single call.</summary>
    public async Task<AnalysisJobDto> WaitForJobAsync(Guid jobId, TimeSpan timeout, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var job = await GetJobAsync(jobId, ct);
            if (job.Status is JobStatus.Done or JobStatus.Failed || DateTime.UtcNow > deadline) return job;
            await Task.Delay(250, ct);
        }
    }

    /// <summary>The actual work, executed by the background worker.</summary>
    public async Task RunAsync(int projectId, CancellationToken ct = default)
    {
        var project = await db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId, ct);
        var scan = scanner.Scan(project.RepoPath);
        var graph = CodeGraphBuilder.Build(scan.SourceFiles);
        var findings = AnalysisRules.Evaluate(scan.Facts, graph);

        var report = new AnalysisReport
        {
            ProjectId = projectId,
            FileCount = scan.Facts.FileCount,
            FolderCount = scan.Facts.FolderCount,
            Languages = scan.Facts.Languages.ToDictionary(),
            HasTests = scan.Facts.HasTests,
            HasReadme = scan.Facts.HasReadme,
            HasCi = scan.Facts.HasCi,
            HasGitignore = scan.Facts.HasGitignore,
            Findings = findings,
        };

        // Replace the previous graph in one transaction so readers never see half a graph.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CodeEdges.Where(e => e.ProjectId == projectId).ExecuteDeleteAsync(ct);
        await db.CodeNodes.Where(n => n.ProjectId == projectId).ExecuteDeleteAsync(ct);

        var nodes = graph.Nodes.Select(n => new CodeNode
        {
            ProjectId = projectId, Path = n.Path, Language = n.Language, FanIn = n.FanIn, FanOut = n.FanOut,
        }).ToList();
        db.CodeNodes.AddRange(nodes);
        db.AnalysisReports.Add(report);
        await db.SaveChangesAsync(ct);

        var idByPath = nodes.ToDictionary(n => n.Path, n => n.Id);
        db.CodeEdges.AddRange(graph.Edges.Select(e => new CodeEdge
        {
            ProjectId = projectId, FromNodeId = idByPath[e.From], ToNodeId = idByPath[e.To],
        }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await lifecycle.SetAutomaticAsync(projectId, PhaseGates.Analyzed, true, ct);
    }

    public async Task<AnalysisReport?> FindLatestAsync(int projectId, CancellationToken ct = default) =>
        await db.AnalysisReports.AsNoTracking().Include(r => r.Findings)
            .Where(r => r.ProjectId == projectId).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);

    public async Task<AnalysisReportDto> GetLatestAsync(int projectId, CancellationToken ct = default)
    {
        var r = await FindLatestAsync(projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} has no analysis yet. Run one first.");
        return new AnalysisReportDto(r.CreatedAt, r.FileCount, r.FolderCount, r.Languages, r.HasTests, r.HasReadme,
            r.HasCi, r.HasGitignore, r.Findings.Select(f => f.ToDto()).ToList());
    }

    /// <summary>
    /// Without a path: the most central files. With a path: only that file's direct neighbors.
    /// Either way the agent receives a few lines instead of the whole repository.
    /// </summary>
    public async Task<CodeGraphViewDto> GetGraphAsync(int projectId, string? path, int top = 10, CancellationToken ct = default)
    {
        var nodes = await db.CodeNodes.AsNoTracking().Where(n => n.ProjectId == projectId).ToListAsync(ct);
        var edgeCount = await db.CodeEdges.CountAsync(e => e.ProjectId == projectId, ct);
        if (nodes.Count == 0) throw new NotFoundException($"Project {projectId} has no code graph yet. Run an analysis first.");

        static CodeNodeDto Dto(CodeNode n) => new(n.Path, n.Language, n.FanIn, n.FanOut);

        if (string.IsNullOrWhiteSpace(path))
        {
            var central = nodes.OrderByDescending(n => n.FanIn).ThenByDescending(n => n.FanOut).ThenBy(n => n.Path)
                .Take(Math.Clamp(top, 1, 50)).Select(Dto).ToList();
            return new CodeGraphViewDto(null, central, [], [], nodes.Count, edgeCount);
        }

        var normalized = path.Replace('\\', '/').TrimStart('/');
        var focus = nodes.FirstOrDefault(n => n.Path.Equals(normalized, StringComparison.OrdinalIgnoreCase))
            ?? nodes.Where(n => n.Path.EndsWith(normalized, StringComparison.OrdinalIgnoreCase)).OrderBy(n => n.Path.Length).FirstOrDefault()
            ?? throw new NotFoundException($"File '{path}' is not in the code graph.");

        var byId = nodes.ToDictionary(n => n.Id);
        var edges = await db.CodeEdges.AsNoTracking()
            .Where(e => e.ProjectId == projectId && (e.FromNodeId == focus.Id || e.ToNodeId == focus.Id)).ToListAsync(ct);
        var imports = edges.Where(e => e.FromNodeId == focus.Id).Select(e => byId[e.ToNodeId].Path).OrderBy(p => p).ToList();
        var importedBy = edges.Where(e => e.ToNodeId == focus.Id).Select(e => byId[e.FromNodeId].Path).OrderBy(p => p).ToList();
        return new CodeGraphViewDto(focus.Path, [Dto(focus)], imports, importedBy, nodes.Count, edgeCount);
    }

    public async Task<List<GraphNode>> CentralFilesAsync(int projectId, int top, CancellationToken ct = default) =>
        (await db.CodeNodes.AsNoTracking().Where(n => n.ProjectId == projectId && n.FanIn > 0)
            .OrderByDescending(n => n.FanIn).ThenBy(n => n.Path).Take(top).ToListAsync(ct))
        .Select(n => new GraphNode(n.Path, n.Language, n.FanIn, n.FanOut)).ToList();
}
