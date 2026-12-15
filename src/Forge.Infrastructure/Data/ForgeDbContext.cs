using System.Text.Json;
using Forge.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Data;

public class ForgeDbContext(DbContextOptions<ForgeDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<AnalysisJob> AnalysisJobs => Set<AnalysisJob>();
    public DbSet<AnalysisReport> AnalysisReports => Set<AnalysisReport>();
    public DbSet<Finding> Findings => Set<Finding>();
    public DbSet<CodeNode> CodeNodes => Set<CodeNode>();
    public DbSet<CodeEdge> CodeEdges => Set<CodeEdge>();
    public DbSet<GateItem> GateItems => Set<GateItem>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<LlmUsage> LlmUsages => Set<LlmUsage>();
    public DbSet<LlmCacheEntry> LlmCache => Set<LlmCacheEntry>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        // Enums stored as text: readable in the database and safe if enum order changes.
        model.Entity<Project>().Property(p => p.Phase).HasConversion<string>();
        model.Entity<Project>().Property(p => p.Mode).HasConversion<string>();
        model.Entity<Project>().Ignore(p => p.HasIntake);

        model.Entity<AnalysisJob>().Property(j => j.Status).HasConversion<string>();
        model.Entity<AnalysisJob>().HasIndex(j => j.ProjectId);

        model.Entity<AnalysisReport>()
            .Property(r => r.Languages)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, int>>(v, (JsonSerializerOptions?)null) ?? new())
            .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<Dictionary<string, int>>(
                (a, b) => JsonSerializer.Serialize(a, (JsonSerializerOptions?)null) == JsonSerializer.Serialize(b, (JsonSerializerOptions?)null),
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null).GetHashCode(),
                v => new Dictionary<string, int>(v)));
        model.Entity<AnalysisReport>().HasIndex(r => r.ProjectId);

        model.Entity<Finding>().Property(f => f.Area).HasConversion<string>();
        model.Entity<Finding>().Property(f => f.Severity).HasConversion<string>();

        model.Entity<CodeNode>().HasIndex(n => new { n.ProjectId, n.Path }).IsUnique();
        model.Entity<CodeEdge>().HasIndex(e => new { e.ProjectId, e.FromNodeId });
        model.Entity<CodeEdge>().HasIndex(e => new { e.ProjectId, e.ToNodeId });

        model.Entity<GateItem>().Property(g => g.Phase).HasConversion<string>();

        model.Entity<Ticket>().Property(t => t.Phase).HasConversion<string>();
        model.Entity<Ticket>().Property(t => t.Status).HasConversion<string>();
        model.Entity<Ticket>().Ignore(t => t.Key);
        model.Entity<Ticket>().HasIndex(t => new { t.ProjectId, t.Number }).IsUnique();
        model.Entity<Ticket>().HasOne(t => t.Author).WithMany().HasForeignKey(t => t.AuthorId).OnDelete(DeleteBehavior.SetNull);
        model.Entity<Ticket>().HasOne(t => t.Reviewer).WithMany().HasForeignKey(t => t.ReviewerId).OnDelete(DeleteBehavior.SetNull);
        model.Entity<Ticket>().HasOne(t => t.Sprint).WithMany().HasForeignKey(t => t.SprintId).OnDelete(DeleteBehavior.SetNull);

        model.Entity<LlmCacheEntry>().HasKey(c => c.Hash);
        model.Entity<LlmUsage>().HasIndex(u => u.ProjectId);
        model.Entity<ChatMessage>().HasIndex(m => m.ProjectId);
    }
}
