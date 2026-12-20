// Copyright (c) HoneyDrunk Studios. All rights reserved.

using AwesomeAssertions;
using HoneyDrunk.Telemetry.Abstractions.Abstractions;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using HoneyDrunk.Telemetry.Sink.Sentry.Options;
using HoneyDrunk.Telemetry.Sink.Tempo.Implementation;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace HoneyDrunk.Pulse.Tests.Collector;

/// <summary>
/// Tests for <c>GET /v1/status</c>: who may read it, and whether it tells the truth about the sinks.
/// </summary>
[Collection(CollectorEnvVarCollection.CollectionName)]
public class StatusEndpointTests
{
    private static readonly Uri StatusUri = new("/v1/status", UriKind.Relative);

    // One span named "a", in protobuf.
    private static readonly byte[] OneSpan = [0x0A, 0x07, 0x12, 0x05, 0x12, 0x03, 0x2A, 0x01, 0x61];

    /// <summary>Without a configured read token the route does not exist.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_WithoutConfiguredToken_IsNotFound()
    {
        using var factory = new CollectorWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(StatusUri);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>A missing, wrong or differently schemed credential is refused, with nothing about the collector.</summary>
    /// <param name="authorization">The Authorization header, or null for none.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("Bearer")]
    [InlineData("Bearer wrong")]
    [InlineData("Basic " + StatusCollectorWebApplicationFactory.ReadToken)]
    public async Task Status_WithoutTheToken_IsUnauthorized(string? authorization)
    {
        using var factory = new StatusCollectorWebApplicationFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, StatusUri);
        if (authorization is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("sinks");
    }

    /// <summary>A rotated token is used at once, and the old one stops working.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_AfterRotation_TakesOnlyTheNewToken()
    {
        using var factory = new StatusCollectorWebApplicationFactory();
        using var client = factory.CreateClient();
        using var before = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        factory.RotateReadToken("rotated-token");

        using var old = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        using var rotated = await GetAsync(client, "rotated-token");

        before.StatusCode.Should().Be(HttpStatusCode.OK);
        old.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        rotated.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>The report has the contract's members, and a sink that cannot send is not shown as on.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_ReportsEachSinksState()
    {
        using var factory = new StatusCollectorWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        using var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        Names(report.RootElement).Should().Equal(
            "schemaVersion", "generatedAt", "instanceId", "startedAt", "environment", "signals", "sinks");
        report.RootElement.GetProperty("schemaVersion").GetInt32().Should().Be(1);
        Names(report.RootElement.GetProperty("signals")[0]).Should().Equal("name", "batches", "items", "lastReceivedAt");
        Names(report.RootElement.GetProperty("sinks")[0]).Should().Equal(
            "name", "state", "evidence", "signals", "accepted", "failed", "lastAcceptedAt", "lastFailedAt", "lastFailure");
        State(report, "tempo").Should().Be("on");
        State(report, "loki").Should().Be("incomplete", "it is enabled and has no endpoint");
        State(report, "posthog").Should().Be("incomplete", "it is enabled and its API key is not in Vault");
        State(report, "sentry").Should().Be("off", "the collector enables it but the sink's own switch is off");
        State(report, "mimir").Should().Be("off");
        State(report, "azure-monitor").Should().Be("off");
    }

    /// <summary>
    /// A backend that refuses an export is reported as a failure. The sink itself logs the refusal and returns
    /// normally, so ingestion still succeeds.
    /// </summary>
    /// <param name="answer">The backend's answer.</param>
    /// <param name="accepted">The expected successes.</param>
    /// <param name="failed">The expected failures.</param>
    /// <param name="lastFailure">The expected failure code.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK, 1, 0, null)]
    [InlineData(HttpStatusCode.Unauthorized, 0, 1, "http-401")]
    [InlineData(null, 0, 1, "no-answer")]
    public async Task Status_AfterExport_ReportsTheBackendsAnswer(HttpStatusCode? answer, long accepted, long failed, string? lastFailure)
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = AnswerTempo(root, answer);
        using var client = factory.CreateClient();

        using var ingested = await PostTracesAsync(client);
        using var response = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        using var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        ingested.StatusCode.Should().Be(HttpStatusCode.OK);
        var traces = report.RootElement.GetProperty("signals")[0];
        traces.GetProperty("batches").GetInt64().Should().Be(1);
        traces.GetProperty("items").GetInt64().Should().Be(2);
        var tempo = Sink(report, "tempo");
        tempo.GetProperty("accepted").GetInt64().Should().Be(accepted);
        tempo.GetProperty("failed").GetInt64().Should().Be(failed);
        tempo.GetProperty("lastFailure").GetString().Should().Be(lastFailure);
    }

    /// <summary>An export that fails before any request is made counts as a failure, not as an unused sink.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_WhenTheSinkCannotSend_ReportsNotSent()
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = AnswerTempo(root, HttpStatusCode.OK);
        using var client = factory.CreateClient();
        root.BreakSecret("Tempo--BasicAuth");

        using var ingested = await PostTracesAsync(client);
        using var response = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        using var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        ingested.StatusCode.Should().Be(HttpStatusCode.OK);
        Sink(report, "tempo").GetProperty("accepted").GetInt64().Should().Be(0);
        Sink(report, "tempo").GetProperty("failed").GetInt64().Should().Be(1);
        Sink(report, "tempo").GetProperty("lastFailure").GetString().Should().Be("not-sent");
    }

    /// <summary>A PostHog batch that cannot be sent is a failure, though the sink keeps it and returns normally.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_WhenPostHogCannotSend_ReportsNotSent()
    {
        using var factory = new StatusCollectorWebApplicationFactory();
        using var client = factory.CreateClient();

        using var ingested = await PostAsync(client, "/otlp/v1/analytics", """{"events":[{"eventName":"a","distinctId":"b"}]}"""u8);
        using var response = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        using var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        ingested.StatusCode.Should().Be(HttpStatusCode.OK);
        Sink(report, "posthog").GetProperty("failed").GetInt64().Should().Be(1);
        Sink(report, "posthog").GetProperty("lastFailure").GetString().Should().Be("not-sent");
    }

    /// <summary>An error report counts as handed to Sentry only when the sink says the SDK took it.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_AfterAnErrorReport_CountsOnlyWhatSentryTook()
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.PostConfigure<SentrySinkOptions>(options => options.Enabled = true);
            services.Replace(ServiceDescriptor.Singleton(Substitute.For<IErrorSink>()));
        }));
        using var client = factory.CreateClient();

        using var ingested = await PostAsync(client, "/otlp/v1/errors", "{}"u8);
        using var empty = await ReadReportAsync(client);
        factory.Services.GetRequiredService<IOptions<SentrySinkOptions>>().Value.OnCaptured!();
        using var taken = await ReadReportAsync(client);

        ingested.IsSuccessStatusCode.Should().BeTrue();
        empty.RootElement.GetProperty("signals")[4].GetProperty("batches").GetInt64().Should().Be(1);
        Sink(empty, "sentry").GetProperty("accepted").GetInt64().Should().Be(0);
        Sink(taken, "sentry").GetProperty("accepted").GetInt64().Should().Be(1);
    }

    /// <summary>Azure Monitor needs an address for every signal that is switched on, and is off without any signal.</summary>
    /// <param name="exportLogs">Whether logs, which have no address here, are switched on.</param>
    /// <param name="exportTraces">Whether traces, which have an address, are switched on.</param>
    /// <param name="state">The expected state.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData(false, true, "on")]
    [InlineData(true, true, "incomplete")]
    [InlineData(false, false, "off")]
    public async Task Status_ReportsAzureMonitorsSignals(bool exportLogs, bool exportTraces, string state)
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = AnswerAzureMonitor(root, HttpStatusCode.OK, options =>
        {
            options.ExportLogs = exportLogs;
            options.ExportTraces = exportTraces;
        });
        using var client = factory.CreateClient();

        using var report = await ReadReportAsync(client);

        State(report, "azure-monitor").Should().Be(state);
        Sink(report, "azure-monitor").GetProperty("evidence").GetString().Should().Be("responses");
        Sink(report, "azure-monitor").GetProperty("signals").EnumerateArray().Select(signal => signal.GetString())
            .Should().Equal(new[] { exportTraces ? "traces" : null, exportLogs ? "logs" : null }.OfType<string>());
    }

    /// <summary>Azure Monitor's answer is counted, and so is a JSON batch, which it cannot take and is never sent.</summary>
    /// <param name="contentType">The batch's content type.</param>
    /// <param name="answer">Azure Monitor's answer.</param>
    /// <param name="accepted">The expected successes.</param>
    /// <param name="lastFailure">The expected failure code.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData("application/x-protobuf", HttpStatusCode.OK, 1, null)]
    [InlineData("application/x-protobuf", HttpStatusCode.Forbidden, 0, "http-403")]
    [InlineData("application/json", HttpStatusCode.OK, 0, "not-sent")]
    public async Task Status_AfterAzureMonitorExport_ReportsWhatHappened(
        string contentType, HttpStatusCode answer, long accepted, string? lastFailure)
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = AnswerAzureMonitor(root, answer);
        using var client = factory.CreateClient();

        // One span named "a", as JSON or as the same OTLP message in protobuf. Only a signed-in sender's batch is stored.
        using var ingested = contentType == "application/json"
            ? await PostTracesAsync(client, root.CreateAccessToken())
            : await PostAsync(client, "/otlp/v1/traces", OneSpan, contentType, root.CreateAccessToken());
        using var report = await ReadReportAsync(client);

        ingested.StatusCode.Should().Be(HttpStatusCode.OK);
        var sink = Sink(report, "azure-monitor");
        sink.GetProperty("accepted").GetInt64().Should().Be(accepted);
        sink.GetProperty("failed").GetInt64().Should().Be(1 - accepted);
        sink.GetProperty("lastFailure").GetString().Should().Be(lastFailure);
    }

    /// <summary>An export that fails inside the Azure Monitor sink is counted under its name, although the sink is wrapped.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_WhenAzureMonitorHasABadAddress_ReportsNotSent()
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = AnswerAzureMonitor(root, HttpStatusCode.OK, options => options.TracesEndpoint = "not-an-address");
        using var client = factory.CreateClient();

        using var ingested = await PostAsync(client, "/otlp/v1/traces", OneSpan, "application/x-protobuf", root.CreateAccessToken());
        using var report = await ReadReportAsync(client);

        Sink(report, "azure-monitor").GetProperty("lastFailure").GetString().Should().Be("not-sent");
    }

    /// <summary>A batch from a sender that did not sign in is not meant for Azure Monitor, so it counts neither way.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Status_AfterAnAnonymousBatch_CountsNothingForAzureMonitor()
    {
        using var root = new StatusCollectorWebApplicationFactory();
        using var factory = AnswerAzureMonitor(root, HttpStatusCode.OK);
        using var client = factory.CreateClient();

        using var ingested = await PostAsync(client, "/otlp/v1/traces", OneSpan, "application/x-protobuf");
        using var report = await ReadReportAsync(client);

        ingested.StatusCode.Should().Be(HttpStatusCode.OK);
        Sink(report, "azure-monitor").GetProperty("accepted").GetInt64().Should().Be(0);
        Sink(report, "azure-monitor").GetProperty("failed").GetInt64().Should().Be(0);
    }

    private static async Task<JsonDocument> ReadReportAsync(HttpClient client)
    {
        using var response = await GetAsync(client, StatusCollectorWebApplicationFactory.ReadToken);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> PostTracesAsync(HttpClient client, string? token = null) => PostAsync(
        client, "/otlp/v1/traces", """{"resourceSpans":[{"scopeSpans":[{"spans":[{"name":"a"},{"name":"b"}]}]}]}"""u8, token);

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, ReadOnlySpan<byte> json, string? token = null) =>
        PostAsync(client, path, json.ToArray(), "application/json", token);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, byte[] batch, string contentType, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = new ByteArrayContent(batch) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static WebApplicationFactory<Pulse.Collector.Program> AnswerTempo(
        StatusCollectorWebApplicationFactory root, HttpStatusCode? answer) =>
        root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddHttpClient(nameof(TempoSink)).ConfigurePrimaryHttpMessageHandler(() => new StubHandler(answer))));

    // Traces only, at an address of Azure Monitor's. The sign-in is left out; it would ask Microsoft Entra for a token.
    private static WebApplicationFactory<Pulse.Collector.Program> AnswerAzureMonitor(
        StatusCollectorWebApplicationFactory root, HttpStatusCode answer, Action<AzureMonitorSinkOptions>? configure = null) =>
        root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.PostConfigure<AzureMonitorSinkOptions>(options =>
            {
                options.Enabled = true;
                options.ExportLogs = false;
                options.ExportMetrics = false;
                options.TracesEndpoint = "https://dce-test.eastus2-1.ingest.monitor.azure.com/otlp/v1/traces";
                configure?.Invoke(options);
            });
            services.AddHttpClient(nameof(AzureMonitorSink))
                .ConfigureAdditionalHttpMessageHandlers((handlers, _) =>
                    handlers.Remove(handlers.OfType<AzureMonitorTokenHandler>().Single()))
                .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(answer));
        }));

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, StatusUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string[] Names(JsonElement element) => [.. element.EnumerateObject().Select(member => member.Name)];

    private static JsonElement Sink(JsonDocument report, string name) =>
        report.RootElement.GetProperty("sinks").EnumerateArray().Single(sink => sink.GetProperty("name").GetString() == name);

    private static string? State(JsonDocument report, string name) => Sink(report, name).GetProperty("state").GetString();

    private sealed class StubHandler(HttpStatusCode? answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return new HttpResponseMessage(answer ?? throw new HttpRequestException("refused"));
        }
    }
}
