using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Forge.Infrastructure.Data;

/// <summary>
/// Creates the database and, on first run (when Forge:SeedDemo is true), a demo project with a team and a sprint.
/// The sample repo is copied to a working folder so the demo never modifies the original in /samples.
/// </summary>
public class DemoSeeder(ForgeDbContext db, ILogger<DemoSeeder> logger)
{
    public async Task SeedAsync(string samplePath, string workFolder, bool seedDemo, CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);
        await UpgradeSchemaAsync(ct);
        if (!seedDemo || await db.Projects.AnyAsync(ct) || !Directory.Exists(samplePath)) return;

        var target = Path.Combine(workFolder, Path.GetFileName(samplePath.TrimEnd('/', '\\')));
        CopyDirectory(samplePath, target);

        var project = new Project { Name = "University library system", RepoPath = Path.GetFullPath(target) };
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);

        db.GateItems.AddRange(PhaseGates.DefaultChecklist(project.Id));
        db.TeamMembers.AddRange(
            new TeamMember { ProjectId = project.Id, Name = "Ana García", Email = "ana.garcia@example.com", Skills = SkillArea.Backend | SkillArea.Security },
            new TeamMember { ProjectId = project.Id, Name = "Luis Pérez", Email = "luis.perez@example.com", Skills = SkillArea.Frontend | SkillArea.Design },
            new TeamMember { ProjectId = project.Id, Name = "Sofía Ramírez", Email = "sofia.ramirez@example.com", Skills = SkillArea.QA | SkillArea.Backend });
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.Sprints.Add(new Sprint
        {
            ProjectId = project.Id, Name = "Sprint 1", Goal = "Make the library system safe and testable",
            StartDate = today, EndDate = today.AddDays(13),
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded demo project at {Path}", target);
    }

    /// <summary>
    /// EnsureCreated does not add tables to an existing database. Until we move to EF migrations (ADR 0002),
    /// tables added after the first release are created here if missing.
    /// </summary>
    private async Task UpgradeSchemaAsync(CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "ChatMessages" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ChatMessages" PRIMARY KEY AUTOINCREMENT,
                "ProjectId" INTEGER NOT NULL,
                "Role" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS "IX_ChatMessages_ProjectId" ON "ChatMessages" ("ProjectId");
            """, ct);
    }

    private static void CopyDirectory(string source, string destination)
    {
        foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(source, destination));
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(source, destination), overwrite: true);
    }
}
