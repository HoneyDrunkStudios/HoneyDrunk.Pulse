// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Pulse.Collector.Ingestion;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;
using HoneyDrunk.Telemetry.Sink.Loki.Implementation;
using HoneyDrunk.Telemetry.Sink.Mimir.Implementation;
using HoneyDrunk.Telemetry.Sink.Tempo.Implementation;
using System.Globalization;

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// Counts what this collector instance receives and what its sinks answer. It holds totals, times and failure codes
/// only: no payload, source, tenant, endpoint or error text.
/// </summary>
/// <param name="clock">The clock.</param>
public sealed class CollectorStatusTracker(TimeProvider clock)
{
    /// <summary>The traces signal.</summary>
    public const string Traces = "traces";

    /// <summary>The metrics signal.</summary>
    public const string Metrics = "metrics";

    /// <summary>The logs signal.</summary>
    public const string Logs = "logs";

    /// <summary>The analytics events signal.</summary>
    public const string Analytics = "analytics";

    /// <summary>The error reports signal.</summary>
    public const string Errors = "errors";

    /// <summary>The Tempo sink.</summary>
    public const string Tempo = "tempo";

    /// <summary>The Loki sink.</summary>
    public const string Loki = "loki";

    /// <summary>The Mimir sink.</summary>
    public const string Mimir = "mimir";

    /// <summary>The Sentry sink.</summary>
    public const string Sentry = "sentry";

    /// <summary>The PostHog sink.</summary>
    public const string PostHog = "posthog";

    /// <summary>The Azure Monitor sink.</summary>
    public const string AzureMonitor = "azure-monitor";

    /// <summary>The failure code for a request that got no answer: unreachable, timed out or cancelled.</summary>
    public const string NoAnswer = "no-answer";

    /// <summary>The failure code for an export that failed before a request was made.</summary>
    public const string NotSent = "not-sent";

    /// <summary>The failure code for an event the client library would not take.</summary>
    public const string NotHandedOver = "not-handed-over";

    private static readonly string[] SignalNames = [Traces, Metrics, Logs, Analytics, Errors];

    private readonly Dictionary<string, ActivityEntry> _signals =
        SignalNames.ToDictionary(name => name, _ => new ActivityEntry(), StringComparer.Ordinal);

    private readonly Dictionary<string, ActivityEntry> _sinks =
        new[] { Tempo, Loki, Mimir, Sentry, PostHog, AzureMonitor }
            .ToDictionary(name => name, _ => new ActivityEntry(), StringComparer.Ordinal);

    /// <summary>Gets the random identifier of this process.</summary>
    public string InstanceId { get; } = Guid.NewGuid().ToString("N")[..12];

    /// <summary>Gets when this instance started counting.</summary>
    public DateTimeOffset StartedAt { get; } = clock.GetUtcNow();

    /// <summary>Names an OTLP sink.</summary>
    /// <param name="sink">The sink.</param>
    /// <returns>The sink name, or null for a sink the collector does not report on.</returns>
    public static string? NameOf(object sink) => sink switch
    {
        TempoSink => Tempo,
        LokiSink => Loki,
        MimirSink => Mimir,
        AzureMonitorSink or SignedInStorageSink<AzureMonitorSink> => AzureMonitor,
        _ => null,
    };

    /// <summary>Counts a received batch.</summary>
    /// <param name="signal">The signal name.</param>
    /// <param name="items">How many items the batch carried.</param>
    public void RecordReceived(string signal, long items) => _signals[signal].Succeed(clock.GetUtcNow(), items);

    /// <summary>Counts a backend's HTTP answer.</summary>
    /// <param name="sink">The sink name.</param>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="success">Whether the code means success.</param>
    public void RecordResponse(string sink, int statusCode, bool success)
    {
        if (success)
        {
            _sinks[sink].Succeed(clock.GetUtcNow());
        }
        else
        {
            _sinks[sink].Fail(clock.GetUtcNow(), string.Create(CultureInfo.InvariantCulture, $"http-{statusCode}"));
        }
    }

    /// <summary>Counts a request that got no answer.</summary>
    /// <param name="sink">The sink name.</param>
    public void RecordNoAnswer(string sink) => _sinks[sink].Fail(clock.GetUtcNow(), NoAnswer);

    /// <summary>Counts an export that failed inside the sink, before its backend was asked.</summary>
    /// <param name="sink">The sink name. Null, for a sink the collector does not report on, counts nothing.</param>
    /// <param name="error">What it threw. A failed request is left out, because the request itself was counted.</param>
    public void RecordNotSent(string? sink, Exception error)
    {
        if (sink is not null && error is not (HttpRequestException or OperationCanceledException))
        {
            RecordNotSent(sink);
        }
    }

    /// <summary>Counts a batch a sink left out without asking its backend.</summary>
    /// <param name="sink">The sink name.</param>
    public void RecordNotSent(string sink) => _sinks[sink].Fail(clock.GetUtcNow(), NotSent);

    /// <summary>Counts an event a client library took to send later.</summary>
    /// <param name="sink">The sink name.</param>
    public void RecordHandedOver(string sink) => _sinks[sink].Succeed(clock.GetUtcNow());

    /// <summary>Counts an event that could not be given to the client library.</summary>
    /// <param name="sink">The sink name.</param>
    public void RecordNotHandedOver(string sink) => _sinks[sink].Fail(clock.GetUtcNow(), NotHandedOver);

    /// <summary>Reads every signal's totals.</summary>
    /// <returns>The signals, always in the same order.</returns>
    public IReadOnlyList<SignalStatus> ReadSignals() => [.. SignalNames.Select(name => _signals[name].ToSignal(name))];

    /// <summary>Adds a sink's totals to its configuration.</summary>
    /// <param name="sink">The sink, without totals.</param>
    /// <returns>The sink with its totals.</returns>
    public SinkStatus AddTotals(SinkStatus sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        return _sinks[sink.Name].ToSink(sink);
    }
}
