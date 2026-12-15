using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Forge.Core.Entities;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Forge.Infrastructure.Llm;

public class LlmOptions
{
    /// <summary>"openai" (any OpenAI-compatible endpoint), "azure-openai", "anthropic", or empty for no LLM.</summary>
    public string Provider { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int MaxTokens { get; set; } = 1500;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Provider) && !string.IsNullOrWhiteSpace(ApiKey);
}

public interface ILlmClient
{
    bool IsConfigured { get; }

    /// <summary>Returns the model's text, or null when no LLM is configured or the call fails. Never throws.</summary>
    Task<string?> CompleteAsync(string feature, int? projectId, string system, string prompt, CancellationToken ct = default);
}

/// <summary>
/// Calls the configured LLM over plain HTTP (no vendor SDK), logs every call for token accounting
/// and answers identical prompts from a cache keyed by SHA-256.
/// </summary>
public class LlmClient(
    HttpClient http,
    IOptions<LlmOptions> options,
    ForgeDbContext db,
    ILogger<LlmClient> logger) : ILlmClient
{
    private readonly LlmOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    public async Task<string?> CompleteAsync(string feature, int? projectId, string system, string prompt, CancellationToken ct = default)
    {
        if (!IsConfigured) return null;

        var hash = Hash(_options.Model, system, prompt);
        var cached = await db.LlmCache.AsNoTracking().FirstOrDefaultAsync(c => c.Hash == hash, ct);
        if (cached is not null)
        {
            db.LlmUsages.Add(new LlmUsage { ProjectId = projectId, Feature = feature, Model = _options.Model, CacheHit = true });
            await db.SaveChangesAsync(ct);
            return cached.Response;
        }

        var watch = Stopwatch.StartNew();
        try
        {
            var (text, input, output) = _options.Provider.ToLowerInvariant() switch
            {
                "anthropic" => await CallAnthropicAsync(system, prompt, ct),
                _ => await CallOpenAiCompatibleAsync(system, prompt, ct),
            };
            watch.Stop();

            db.LlmUsages.Add(new LlmUsage
            {
                ProjectId = projectId, Feature = feature, Model = _options.Model,
                InputTokens = input, OutputTokens = output, DurationMs = watch.ElapsedMilliseconds,
            });
            db.LlmCache.Add(new LlmCacheEntry { Hash = hash, Response = text });
            await db.SaveChangesAsync(ct);
            return text;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "LLM call for {Feature} failed; falling back", feature);
            return null;
        }
    }

    private async Task<(string Text, int Input, int Output)> CallOpenAiCompatibleAsync(string system, string prompt, CancellationToken ct)
    {
        var isAzure = _options.Provider.Equals("azure-openai", StringComparison.OrdinalIgnoreCase);
        var url = isAzure ? _options.BaseUrl : _options.BaseUrl.TrimEnd('/') + "/chat/completions";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new
            {
                model = _options.Model,
                max_tokens = _options.MaxTokens,
                messages = new object[]
                {
                    new { role = "system", content = system },
                    new { role = "user", content = prompt },
                },
            }),
        };
        if (isAzure) request.Headers.Add("api-key", _options.ApiKey);
        else request.Headers.Authorization = new("Bearer", _options.ApiKey);

        var json = await SendAsync(request, ct);
        var text = json["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "";
        return (text, json["usage"]?["prompt_tokens"]?.GetValue<int>() ?? 0, json["usage"]?["completion_tokens"]?.GetValue<int>() ?? 0);
    }

    private async Task<(string Text, int Input, int Output)> CallAnthropicAsync(string system, string prompt, CancellationToken ct)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://api.anthropic.com" : _options.BaseUrl.TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/v1/messages")
        {
            Content = JsonContent.Create(new
            {
                model = _options.Model,
                max_tokens = _options.MaxTokens,
                system,
                messages = new object[] { new { role = "user", content = prompt } },
            }),
        };
        request.Headers.Add("x-api-key", _options.ApiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        var json = await SendAsync(request, ct);
        var text = string.Concat(json["content"]?.AsArray()
            .Where(b => b?["type"]?.GetValue<string>() == "text")
            .Select(b => b!["text"]!.GetValue<string>()) ?? []);
        return (text, json["usage"]?["input_tokens"]?.GetValue<int>() ?? 0, json["usage"]?["output_tokens"]?.GetValue<int>() ?? 0);
    }

    private async Task<JsonNode> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"LLM returned {(int)response.StatusCode}: {body[..Math.Min(300, body.Length)]}");
        return JsonNode.Parse(body) ?? throw new JsonException("Empty LLM response");
    }

    public static string Hash(string model, string system, string prompt)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{model}\n{system}\n{prompt}"));
        return Convert.ToHexString(bytes);
    }
}
