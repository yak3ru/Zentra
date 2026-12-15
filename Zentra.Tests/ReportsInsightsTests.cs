using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;
using Zentra.Web.Models;
using Zentra.Web.Services;

namespace Zentra.Tests;

public class ReportsInsightsTests
{
    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler
    ) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }
        public int CallCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequest = request;
            if (request.Content is not null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return await handler(request, cancellationToken);
        }
    }

    private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

    private static List<WorkforceAggregateCount> SampleCounts(int total = 6) =>
    [
        new(States.Approved, RequestKinds.Leave, total - 2),
        new(States.Pending, RequestKinds.Overtime, 2)
    ];

    [Fact]
    public void ManilaYearBoundary_GroupsByManilaDateNotUtc()
    {
        // 2026-01-01 00:30 Asia/Manila is 2025-12-31 16:30 UTC
        var boundaryUtc = new DateTime(2025, 12, 31, 16, 30, 0, DateTimeKind.Utc);
        var formatted = Rules.Local(boundaryUtc);

        Assert.StartsWith("01 Jan 2026", formatted);

        var start2026Utc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(new DateTime(2026, 1, 1), DateTimeKind.Unspecified),
            Rules.ManilaZone);
        var end2026Utc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(new DateTime(2027, 1, 1), DateTimeKind.Unspecified),
            Rules.ManilaZone);

        Assert.True(boundaryUtc >= start2026Utc && boundaryUtc < end2026Utc);
    }

    [Theory]
    [InlineData("false", "key", "gpt-4o-mini")]
    [InlineData("true", "", "gpt-4o-mini")]
    [InlineData("true", "key", "")]
    public async Task Insights_WhenDisabledOrMissingConfig_ReturnsNoticeWithoutCallingProvider(
        string enabled,
        string apiKey,
        string model)
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new InvalidOperationException("Provider should not be called."));
        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = enabled,
            ["AI:ApiKey"] = apiKey,
            ["AI:Model"] = model
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts());

        Assert.False(service.IsEnabled);
        Assert.False(result.Ok);
        Assert.Contains("disabled or not configured", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Insights_WhenFewerThanFiveRequests_ReturnsInsufficientDataWithoutCallingProvider()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new InvalidOperationException("Provider should not be called."));
        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = "true",
            ["AI:ApiKey"] = "test-secret-key",
            ["AI:Model"] = "gpt-4o-mini"
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts(4));

        Assert.True(service.IsEnabled);
        Assert.False(result.Ok);
        Assert.Contains("Not enough aggregate data", result.Message);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Insights_SendsOnlyAnonymousAggregatesAndReturnsSummary()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            var payload = JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new
                    {
                        message = new
                        {
                            content = "In 2026, most submitted requests were approved leave entries with limited pending overtime."
                        }
                    }
                }
            });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
        });

        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = "true",
            ["AI:ApiKey"] = "test-secret-key",
            ["AI:Model"] = "gpt-4o-mini"
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts(7));

        Assert.True(result.Ok);
        Assert.Contains("2026", result.Message);
        Assert.Equal(1, handler.CallCount);
        Assert.NotNull(handler.LastRequestBody);

        // Verify FR-20 / RPT-UP-006 privacy: only year and aggregate type/status counts are sent.
        using var outbound = JsonDocument.Parse(handler.LastRequestBody!);
        var userContent = outbound.RootElement
            .GetProperty("messages")[1]
            .GetProperty("content")
            .GetString()!;

        using var aggregateDoc = JsonDocument.Parse(userContent);
        Assert.Equal(2026, aggregateDoc.RootElement.GetProperty("year").GetInt32());
        var totals = aggregateDoc.RootElement.GetProperty("totals");
        Assert.Equal(2, totals.GetArrayLength());

        foreach (var item in totals.EnumerateArray())
        {
            var propNames = item.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.Equal(["count", "requestType", "status"], propNames);
        }
    }

    [Fact]
    public async Task Insights_WhenProviderFailsOrTimesOut_ReturnsFriendlyUnavailableWithoutSecrets()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = "true",
            ["AI:ApiKey"] = "super-secret-api-key",
            ["AI:Model"] = "gpt-4o-mini"
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts(6));

        Assert.False(result.Ok);
        Assert.Contains("unavailable", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("super-secret-api-key", result.Message);
    }

    [Fact]
    public async Task Insights_SupportsGeminiEndpointFormat()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            var payload = JsonSerializer.Serialize(new
            {
                candidates = new[]
                {
                    new
                    {
                        content = new
                        {
                            parts = new[]
                            {
                                new { text = "Aggregate 2026 workforce activity shows steady leave approvals." }
                            }
                        }
                    }
                }
            });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
        });

        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = "true",
            ["AI:ApiKey"] = "gemini-test-key",
            ["AI:Model"] = "gemini-2.5-flash"
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts(6));

        Assert.True(result.Ok);
        Assert.Contains("generativelanguage.googleapis.com", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("gemini-test-key", handler.LastRequest.Headers.GetValues("x-goog-api-key").Single());
    }
    [Theory]
    [InlineData("MAX_TOKENS")]
    [InlineData("SAFETY")]
    public async Task Insights_RejectsIncompleteGeminiResponse(string finishReason)
    {
        var payload = JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new { finishReason, content = new { parts = new[] { new { text = "For" } } } }
            }
        });
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            }));
        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = "true",
            ["AI:ApiKey"] = "test-key",
            ["AI:Model"] = "gemini-test"
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts());

        Assert.False(result.Ok);
        Assert.Contains("unavailable", result.Message);
    }

    [Fact]
    public async Task Insights_CombinesVisibleGeminiParts()
    {
        const string payload = """
            {"candidates":[{"finishReason":"STOP","content":{"parts":[
                {"thought":true,"text":"Hidden reasoning"},
                {"text":"First sentence. "},{"text":"Second sentence."}]}}]}
            """;
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            }));
        var config = BuildConfig(new()
        {
            ["AI:Enabled"] = "true",
            ["AI:ApiKey"] = "test-key",
            ["AI:Model"] = "gemini-test"
        });

        var service = new WorkforceInsightsService(new HttpClient(handler), config);
        var result = await service.GenerateAsync(2026, SampleCounts());

        Assert.True(result.Ok);
        Assert.Equal("First sentence. Second sentence.", result.Message);
    }
}
