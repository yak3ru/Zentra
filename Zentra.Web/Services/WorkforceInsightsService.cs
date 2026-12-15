using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Zentra.Web.Services;

public record WorkforceAggregateCount(
    string Status,
    string RequestType,
    int Count);

public record WorkforceInsightResult(
    bool Ok,
    string Message);

public interface IWorkforceInsightsService
{
    bool IsEnabled { get; }

    Task<WorkforceInsightResult> GenerateAsync(
        int year,
        IReadOnlyList<WorkforceAggregateCount> counts,
        CancellationToken cancellationToken = default);
}

public class WorkforceInsightsService(
    HttpClient httpClient,
    IConfiguration config
) : IWorkforceInsightsService
{
    private const string SystemPrompt =
        "Summarize aggregate workforce request counts in 2–4 plain-text sentences. " +
        "Do not infer individual behavior, make employment decisions, rank employees, or claim causality. " +
        "Flag limited data.";

    private const int MinimumRequestCount = 5;

    public bool IsEnabled =>
        config.GetValue<bool>("AI:Enabled") &&
        !string.IsNullOrWhiteSpace(config["AI:ApiKey"]) &&
        !string.IsNullOrWhiteSpace(config["AI:Model"]);

    public async Task<WorkforceInsightResult> GenerateAsync(
        int year,
        IReadOnlyList<WorkforceAggregateCount> counts,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return new WorkforceInsightResult(
                false,
                "AI insights are disabled or not configured. Reports remain available.");
        }

        if (counts.Sum(c => c.Count) < MinimumRequestCount)
        {
            return new WorkforceInsightResult(
                false,
                "Not enough aggregate data to generate an insight.");
        }

        var model = config["AI:Model"]!.Trim();
        var apiKey = config["AI:ApiKey"]!.Trim();
        var endpoint = ResolveEndpoint(config["AI:Endpoint"], model);
        var timeoutSeconds = Math.Clamp(
            config.GetValue<int?>("AI:TimeoutSeconds") ?? 20,
            1,
            120);

        // Privacy control (FR-20 / RPT-UP-006):
        // Transmit only the selected year and anonymous aggregate counts by request type and status.
        // Never send employee names, personnel IDs, department names, or request reasons.
        var orderedTotals = counts
            .OrderBy(c => c.RequestType, StringComparer.Ordinal)
            .ThenBy(c => c.Status, StringComparer.Ordinal)
            .Select(c => new
            {
                status = c.Status,
                requestType = c.RequestType,
                count = c.Count
            })
            .ToList();

        var aggregatePayload = JsonSerializer.Serialize(new
        {
            year,
            totals = orderedTotals
        });

        try
        {
            using var request = BuildHttpRequest(endpoint, model, apiKey, aggregatePayload);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            using var response = await httpClient.SendAsync(request, timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                return new WorkforceInsightResult(
                    false,
                    "AI service unavailable. Reports remain available.");
            }

            var rawBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            var summary = ExtractSummary(rawBody);

            if (string.IsNullOrWhiteSpace(summary))
            {
                return new WorkforceInsightResult(
                    false,
                    "AI service unavailable. Reports remain available.");
            }

            return new WorkforceInsightResult(true, summary.Trim());
        }
        catch (Exception ex) when (
            ex is HttpRequestException or
            OperationCanceledException or
            JsonException or
            KeyNotFoundException or
            InvalidOperationException or
            IndexOutOfRangeException or
            UriFormatException)
        {
            return new WorkforceInsightResult(
                false,
                "AI service unavailable. Reports remain available.");
        }
    }

    private static string ResolveEndpoint(string? configuredEndpoint, string model)
    {
        if (!string.IsNullOrWhiteSpace(configuredEndpoint))
        {
            return configuredEndpoint
                .Trim()
                .Replace("{model}", Uri.EscapeDataString(model), StringComparison.OrdinalIgnoreCase);
        }

        if (model.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase))
        {
            return $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";
        }

        return "https://api.openai.com/v1/chat/completions";
    }

    private static HttpRequestMessage BuildHttpRequest(
        string endpoint,
        string model,
        string apiKey,
        string aggregatePayload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint);

        if (endpoint.Contains(":generateContent", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Add("x-goog-api-key", apiKey);
            request.Content = JsonContent.Create(new
            {
                systemInstruction = new
                {
                    parts = new[]
                    {
                        new { text = SystemPrompt }
                    }
                },
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[]
                        {
                            new { text = aggregatePayload }
                        }
                    }
                }
            });
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Content = JsonContent.Create(new
            {
                model,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = SystemPrompt
                    },
                    new
                    {
                        role = "user",
                        content = aggregatePayload
                    }
                }
            });
        }

        return request;
    }

    private static string? ExtractSummary(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return null;
        }

        using var document = JsonDocument.Parse(rawBody);
        var root = document.RootElement;

        // OpenAI-compatible chat completion response: choices[0].message.content
        if (root.TryGetProperty("choices", out var choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0 &&
            choices[0].TryGetProperty("message", out var message) &&
            message.TryGetProperty("content", out var content) &&
            content.ValueKind == JsonValueKind.String)
        {
            return content.GetString();
        }

        // Google Gemini may include thinking parts and incomplete candidates.
        if (root.TryGetProperty("candidates", out var candidates) &&
            candidates.ValueKind == JsonValueKind.Array &&
            candidates.GetArrayLength() > 0)
        {
            var candidate = candidates[0];
            if (candidate.TryGetProperty("finishReason", out var finishReason) &&
                (finishReason.ValueKind != JsonValueKind.String ||
                 finishReason.GetString() != "STOP"))
            {
                return null;
            }

            if (!candidate.TryGetProperty("content", out var candidateContent) ||
                !candidateContent.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var summaryParts = new List<string>();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("thought", out var thought) &&
                    thought.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                if (part.TryGetProperty("text", out var text) &&
                    text.ValueKind == JsonValueKind.String)
                {
                    summaryParts.Add(text.GetString() ?? "");
                }
            }

            return string.Concat(summaryParts).Trim();
        }

        // Optional simple mock provider response: { "summary": "..." } or { "message": "..." }
        if (root.TryGetProperty("summary", out var summary) &&
            summary.ValueKind == JsonValueKind.String)
        {
            return summary.GetString();
        }

        if (root.TryGetProperty("message", out var fallbackMessage) &&
            fallbackMessage.ValueKind == JsonValueKind.String)
        {
            return fallbackMessage.GetString();
        }

        return null;
    }
}
