// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Pulse.Collector.Configuration;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using HoneyDrunk.Telemetry.Sink.Loki.Options;
using HoneyDrunk.Telemetry.Sink.Mimir.Options;
using HoneyDrunk.Telemetry.Sink.PostHog.Options;
using HoneyDrunk.Telemetry.Sink.Sentry.Options;
using HoneyDrunk.Telemetry.Sink.Tempo.Options;
using HoneyDrunk.Vault.Abstractions;
using Microsoft.Extensions.Options;

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// Puts the sinks' configuration and the tracker's totals together into one report.
/// </summary>
/// <param name="tracker">The status tracker.</param>
/// <param name="collector">The collector options.</param>
/// <param name="secrets">The Vault secret store, asked only whether a needed secret exists.</param>
/// <param name="services">The service provider. A sink's options are read only when the sink is enabled.</param>
/// <param name="clock">The clock.</param>
internal sealed class CollectorStatusReader(
    CollectorStatusTracker tracker,
    IOptions<PulseCollectorOptions> collector,
    ISecretStore secrets,
    IServiceProvider services,
    TimeProvider clock)
{
    private const int SchemaVersion = 1;
    private const string On = "on";
    private const string Off = "off";
    private const string Incomplete = "incomplete";
    private const string Responses = "responses";
    private const string Handoff = "handoff";

    /// <summary>Makes the report.</summary>
    /// <returns>The report.</returns>
    public async Task<CollectorStatusReport> ReadAsync()
    {
        var options = collector.Value;
        var sinks = new SinkStatus[]
        {
            new(CollectorStatusTracker.Tempo, TempoState(options), Responses, [CollectorStatusTracker.Traces]),
            new(CollectorStatusTracker.Loki, LokiState(options), Responses, [CollectorStatusTracker.Logs]),
            new(CollectorStatusTracker.Mimir, MimirState(options), Responses, [CollectorStatusTracker.Metrics]),
            new(CollectorStatusTracker.Sentry, await SentryStateAsync(options).ConfigureAwait(false), Handoff, [CollectorStatusTracker.Errors]),
            new(CollectorStatusTracker.PostHog, await PostHogStateAsync(options).ConfigureAwait(false), Responses, [CollectorStatusTracker.Analytics]),
            AzureMonitorStatus(options),
        };

        return new CollectorStatusReport(
            SchemaVersion,
            clock.GetUtcNow(),
            tracker.InstanceId,
            tracker.StartedAt,
            options.Environment,
            tracker.ReadSignals(),
            [.. sinks.Select(sink => sink.State == Off ? sink : tracker.AddTotals(sink))]);
    }

    private static string EndpointState(bool enabled, string? endpoint)
    {
        if (!enabled)
        {
            return Off;
        }

        return string.IsNullOrWhiteSpace(endpoint) ? Incomplete : On;
    }

    private string TempoState(PulseCollectorOptions options) =>
        options.EnableTempoSink && Read<TempoSinkOptions>() is var sink ? EndpointState(sink.Enabled, sink.Endpoint) : Off;

    private string LokiState(PulseCollectorOptions options) =>
        options.EnableLokiSink && Read<LokiSinkOptions>() is var sink ? EndpointState(sink.Enabled, sink.Endpoint) : Off;

    private string MimirState(PulseCollectorOptions options) =>
        options.EnableMimirSink && Read<MimirSinkOptions>() is var sink ? EndpointState(sink.Enabled, sink.Endpoint) : Off;

    // Azure Monitor has a switch and an address for each signal.
    private SinkStatus AzureMonitorStatus(PulseCollectorOptions options)
    {
        var sink = Read<AzureMonitorSinkOptions>();
        (string name, bool enabled, string? endpoint)[] signals =
        [
            (name: CollectorStatusTracker.Traces, enabled: sink.ExportTraces, endpoint: sink.TracesEndpoint),
            (name: CollectorStatusTracker.Metrics, enabled: sink.ExportMetrics, endpoint: sink.MetricsEndpoint),
            (name: CollectorStatusTracker.Logs, enabled: sink.ExportLogs, endpoint: sink.LogsEndpoint),
        ];
        var exported = signals.Where(signal => signal.enabled).ToList();
        var state = On;
        if (!options.EnableAzureMonitorSink || !sink.Enabled || exported.Count == 0)
        {
            state = Off;
        }
        else if (exported.Exists(signal => string.IsNullOrWhiteSpace(signal.endpoint)))
        {
            state = Incomplete;
        }

        return new SinkStatus(CollectorStatusTracker.AzureMonitor, state, Responses, [.. exported.Select(signal => signal.name)]);
    }

    private async Task<string> SentryStateAsync(PulseCollectorOptions options) =>
        options.EnableSentrySink && Read<SentrySinkOptions>() is { Enabled: true } sink
            ? await SecretStateAsync(sink.DsnSecretName).ConfigureAwait(false)
            : Off;

    private async Task<string> PostHogStateAsync(PulseCollectorOptions options) =>
        options.EnablePostHogSink && Read<PostHogSinkOptions>() is { Enabled: true } sink
            ? await SecretStateAsync(sink.ApiKeySecretName).ConfigureAwait(false)
            : Off;

    private async Task<string> SecretStateAsync(string secretName) =>
        await SecretValidationExtensions.CheckSecretAsync(secrets, secretName).ConfigureAwait(false) is null ? On : Incomplete;

    private T Read<T>()
        where T : class => services.GetRequiredService<IOptions<T>>().Value;
}
