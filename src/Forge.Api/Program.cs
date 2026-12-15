using System.Text.Json.Serialization;
using Forge.Api;
using Forge.Api.Endpoints;
using Forge.Api.Errors;
using Forge.Infrastructure;
using Forge.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

// Paths in configuration are relative to the repository root, wherever the app is started from.
var repoRoot = RepoRoot.Find(builder.Environment.ContentRootPath);
builder.Configuration["ConnectionStrings:Forge"] = RepoRoot.ResolveConnectionString(repoRoot, builder.Configuration.GetConnectionString("Forge"));
builder.Configuration["Skills:Path"] = Path.Combine(repoRoot, builder.Configuration["Skills:Path"] ?? "skills");
Directory.CreateDirectory(Path.Combine(repoRoot, "data"));

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ForgeExceptionHandler>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Second front door: the MCP server, in the same process, calling the same services.
builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "forge", Version = "1.0.0" })
    .WithHttpTransport()
    .WithToolsFromAssembly()
    .WithPromptsFromAssembly();

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles(); // the React build (web/ → wwwroot)

app.MapOpenApi();
app.MapForgeEndpoints();
app.MapMcp("/mcp");
app.MapFallbackToFile("index.html");

using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<DemoSeeder>();
    await seeder.SeedAsync(
        Path.Combine(repoRoot, app.Configuration["Forge:SamplePath"] ?? "samples/uni-library-system"),
        Path.Combine(repoRoot, app.Configuration["Forge:WorkFolder"] ?? "data/repos"),
        app.Configuration.GetValue("Forge:SeedDemo", true));
}

app.Run();
