// Copyright (c) HoneyDrunk Studios. All rights reserved.

using AwesomeAssertions;
using Azure.Core;
using HoneyDrunk.Telemetry.Abstractions.Abstractions;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Extensions;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Net;

namespace HoneyDrunk.Pulse.Tests.Telemetry;

/// <summary>Tests that the Azure Monitor sink forwards each signal to its own ingestion address, signed in as the host.</summary>
public sealed class AzureMonitorSinkTests
{
    private const string Protobuf = "application/x-protobuf";
    private const string Traces = "https://dce-test.eastus2-1.ingest.monitor.azure.com/datacollectionRules/dcr-1/streams/Microsoft-OTLP-Traces/otlp/v1/traces";
    private const string Logs = "https://dce-test.eastus2-1.ingest.monitor.azure.com/datacollectionRules/dcr-1/streams/Microsoft-OTLP-Logs/otlp/v1/logs";
    private const string Metrics = "https://dce-test.eastus2-1.metrics.ingest.monitor.azure.com/datacollectionRules/dcr-1/streams/Custom-Metrics-Otel/otlp/v1/metrics";

    /// <summary>Each signal reaches its own address with the same bytes and a token for Azure Monitor.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task EverySignalIsForwardedUnchangedWithATokenForAzureMonitor()
    {
        using var rig = new Rig();

        await ((ITraceSink)rig.Sink).ExportAsync(new byte[] { 1, 2 }, Protobuf, CancellationToken.None);
        await ((ILogSink)rig.Sink).ExportAsync(new byte[] { 3 }, Protobuf, CancellationToken.None);
        await ((IMetricsSink)rig.Sink).ExportAsync(new byte[] { 4 }, Protobuf, CancellationToken.None);

        rig.Backend.Requests.Select(request => request.Uri).Should().Equal(Traces, Logs, Metrics);
        rig.Backend.Requests.Select(request => request.Authorization).Should().AllBe("Bearer test-access");
        rig.Backend.Requests.Select(request => request.ContentType).Should().AllBe(Protobuf);
        rig.Backend.Requests[0].Body.Should().Equal(1, 2);
        rig.Credential.Scopes.Should().OnlyContain(scope => scope == "https://monitor.azure.com/.default");
    }

    /// <summary>Azure Monitor takes binary OTLP only, so a JSON batch is reported instead of being sent and refused.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task JsonIsReportedAndNotSent()
    {
        using var rig = new Rig();

        await ((ITraceSink)rig.Sink).ExportAsync(new byte[] { 1 }, "application/json; charset=utf-8", CancellationToken.None);

        rig.Backend.Requests.Should().BeEmpty();
        rig.Levels.Should().Equal(LogLevel.Warning);
    }

    /// <summary>A signal with no address is reported and nothing is sent.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task AMissingAddressIsReportedAndNothingIsSent()
    {
        using var rig = new Rig(options => options.TracesEndpoint = null);

        await ((ITraceSink)rig.Sink).ExportAsync(new byte[] { 1 }, Protobuf, CancellationToken.None);

        rig.Backend.Requests.Should().BeEmpty();
        rig.Levels.Should().Equal(LogLevel.Warning);
    }

    /// <summary>The host's token never goes to an address that is not Azure Monitor's.</summary>
    /// <param name="endpoint">An address that must be refused.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData("http://dce-test.eastus2-1.ingest.monitor.azure.com/otlp/v1/traces")]
    [InlineData("https://example.test/otlp/v1/traces")]
    [InlineData("https://ingest.monitor.azure.com.example.test/otlp/v1/traces")]
    [InlineData("https://evil-ingest.monitor.azure.com/otlp/v1/traces")]
    [InlineData("not an address")]
    public async Task AnAddressThatIsNotAzureMonitorsNeverGetsAToken(string endpoint)
    {
        using var rig = new Rig(options => options.TracesEndpoint = endpoint);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ((ITraceSink)rig.Sink).ExportAsync(new byte[] { 1 }, Protobuf, CancellationToken.None));

        rig.Backend.Requests.Should().BeEmpty();
        rig.Credential.Scopes.Should().BeEmpty();
    }

    /// <summary>A refusal such as a missing role is reported once and not repeated.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task ARefusalIsReportedOnceAndNotRetried()
    {
        using var rig = new Rig();
        rig.Backend.Answers.Enqueue(HttpStatusCode.Forbidden);

        await ((ITraceSink)rig.Sink).ExportAsync(new byte[] { 1 }, Protobuf, CancellationToken.None);

        rig.Backend.Requests.Should().ContainSingle();
        rig.Levels.Should().Equal(LogLevel.Warning);
    }

    /// <summary>A busy or failing backend is tried again.</summary>
    /// <param name="status">A passing failure.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ABusyBackendIsTriedAgain(HttpStatusCode status)
    {
        using var rig = new Rig();
        rig.Backend.Answers.Enqueue(status);

        await ((ITraceSink)rig.Sink).ExportAsync(new byte[] { 1 }, Protobuf, CancellationToken.None);

        rig.Backend.Requests.Should().HaveCount(2);
    }

    /// <summary>Switched-off signals do no work, and cancellation and disposal are honored.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task SwitchesCancellationAndDisposalAreHonored()
    {
        var options = new AzureMonitorSinkOptions();
        using var rig = new Rig(configured =>
        {
            options = configured;
            configured.ExportTraces = false;
            configured.ExportLogs = false;
            configured.ExportMetrics = false;
        });
        await ((ITraceSink)rig.Sink).ExportAsync(default, Protobuf, CancellationToken.None);
        await ((ILogSink)rig.Sink).ExportAsync(default, Protobuf, CancellationToken.None);
        await ((IMetricsSink)rig.Sink).ExportAsync(default, Protobuf, CancellationToken.None);
        options.ExportTraces = true;
        options.Enabled = false;
        await ((ITraceSink)rig.Sink).ExportAsync(default, Protobuf, CancellationToken.None);
        await ((ITraceSink)rig.Sink).FlushAsync(CancellationToken.None);
        await ((ILogSink)rig.Sink).FlushAsync(CancellationToken.None);
        await ((IMetricsSink)rig.Sink).FlushAsync(CancellationToken.None);
        rig.Backend.Requests.Should().BeEmpty();
        rig.Levels.Should().BeEmpty();

        options.Enabled = true;
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ((ITraceSink)rig.Sink).ExportAsync(default, Protobuf, cancelled.Token));
        rig.Sink.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => ((ITraceSink)rig.Sink).ExportAsync(default, Protobuf, CancellationToken.None));
    }

    /// <summary>The registration the collector uses sends through the token handler.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task TheRegisteredSinkSignsIn()
    {
        using var backend = new Backend();
        var credential = new StubCredential();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAzureMonitorSink(options => options.TracesEndpoint = Traces, credential);
        services.AddHttpClient<AzureMonitorSink>().ConfigurePrimaryHttpMessageHandler(() => backend);
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<ITraceSink>().ExportAsync(new byte[] { 1 }, Protobuf, CancellationToken.None);

        backend.Requests.Should().ContainSingle().Which.Authorization.Should().Be("Bearer test-access");
        provider.GetRequiredService<ILogSink>().Should().BeOfType<AzureMonitorSink>();
        provider.GetRequiredService<IMetricsSink>().Should().BeOfType<AzureMonitorSink>();
    }

    private sealed record Sent(string Uri, string? Authorization, string? ContentType, byte[] Body);

    private sealed class Rig : IDisposable
    {
        private readonly HttpClient _client;
        private readonly AzureMonitorTokenHandler _handler;
        private readonly ILogger<AzureMonitorSink> _logger = Substitute.For<ILogger<AzureMonitorSink>>();

        public Rig(Action<AzureMonitorSinkOptions>? configure = null)
        {
            _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(call => call.Arg<LogLevel>() >= LogLevel.Warning);
            var options = new AzureMonitorSinkOptions { TracesEndpoint = Traces, LogsEndpoint = Logs, MetricsEndpoint = Metrics };
            configure?.Invoke(options);
            _handler = new AzureMonitorTokenHandler(Credential) { InnerHandler = Backend };
            _client = new HttpClient(_handler);
            Sink = new AzureMonitorSink(_client, Options.Create(options), _logger);
        }

        public Backend Backend { get; } = new();

        public StubCredential Credential { get; } = new();

        public AzureMonitorSink Sink { get; }

        public LogLevel[] Levels =>
            [.. _logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log").Select(call => (LogLevel)call.GetArguments()[0]!)];

        public void Dispose()
        {
            Sink.Dispose();
            _client.Dispose();
            _handler.Dispose();
            Backend.Dispose();
        }
    }

    private sealed class Backend : HttpMessageHandler
    {
        public List<Sent> Requests { get; } = [];

        public Queue<HttpStatusCode> Answers { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new Sent(
                request.RequestUri!.AbsoluteUri,
                request.Headers.Authorization?.ToString(),
                request.Content!.Headers.ContentType?.ToString(),
                await request.Content.ReadAsByteArrayAsync(cancellationToken)));
            return new HttpResponseMessage(Answers.TryDequeue(out var answer) ? answer : HttpStatusCode.OK);
        }
    }

    private sealed class StubCredential : TokenCredential
    {
        public List<string> Scopes { get; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Scopes.AddRange(requestContext.Scopes);
            return new AccessToken("test-access", DateTimeOffset.MaxValue);
        }

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
