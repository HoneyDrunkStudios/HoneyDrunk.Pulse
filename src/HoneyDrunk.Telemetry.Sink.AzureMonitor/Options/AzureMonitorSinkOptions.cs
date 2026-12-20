// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;

/// <summary>
/// Configuration options for the Azure Monitor sink.
/// </summary>
/// <remarks>
/// Each signal has its own address: the data collection endpoint, the data collection rule's immutable ID and the
/// stream name. They are addresses, not credentials. The host signs in with its Microsoft Entra identity, which needs
/// the <c>Monitoring Metrics Publisher</c> role on the data collection rule.
/// </remarks>
public sealed class AzureMonitorSinkOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "HoneyDrunk:AzureMonitor";

    /// <summary>
    /// Gets or sets a value indicating whether the sink is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to export traces to Azure Monitor.
    /// </summary>
    public bool ExportTraces { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to export metrics to Azure Monitor.
    /// </summary>
    public bool ExportMetrics { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to export logs to Azure Monitor.
    /// </summary>
    public bool ExportLogs { get; set; } = true;

    /// <summary>
    /// Gets or sets the HTTPS address that takes OTLP traces, ending in <c>/otlp/v1/traces</c>.
    /// </summary>
    public string? TracesEndpoint { get; set; }

    /// <summary>
    /// Gets or sets the HTTPS address that takes OTLP metrics, ending in <c>/otlp/v1/metrics</c>.
    /// </summary>
    public string? MetricsEndpoint { get; set; }

    /// <summary>
    /// Gets or sets the HTTPS address that takes OTLP logs, ending in <c>/otlp/v1/logs</c>.
    /// </summary>
    public string? LogsEndpoint { get; set; }

    /// <summary>
    /// Gets or sets the HTTP client timeout in seconds.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Gets or sets the maximum number of attempts for one batch.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Gets or sets a callback for a batch that was left out because it is not binary protobuf. The sink does not throw
    /// for it, so this and the log are the only notice. It must not throw.
    /// </summary>
    public Action? OnBatchSkipped { get; set; }
}
