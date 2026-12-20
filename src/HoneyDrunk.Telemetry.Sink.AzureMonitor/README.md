# HoneyDrunk.Telemetry.Sink.AzureMonitor

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)

> Azure Monitor sink for HoneyDrunk telemetry. Forwards OTLP traces, metrics, and logs to Azure Monitor's own OTLP ingestion endpoints, where Application Insights and Log Analytics read them.

## Installation

```bash
dotnet add package HoneyDrunk.Telemetry.Sink.AzureMonitor
```

## Configuration

```json
{
  "HoneyDrunk": {
    "AzureMonitor": {
      "TracesEndpoint": "https://<logs-endpoint>/datacollectionRules/<rule-immutable-id>/streams/Microsoft-OTLP-Traces/otlp/v1/traces",
      "LogsEndpoint": "https://<logs-endpoint>/datacollectionRules/<rule-immutable-id>/streams/Microsoft-OTLP-Logs/otlp/v1/logs",
      "MetricsEndpoint": "https://<metrics-endpoint>/datacollectionRules/<rule-immutable-id>/streams/Custom-Metrics-Otel/otlp/v1/metrics"
    }
  }
}
```

These are addresses, not credentials, and there is no connection string. The host signs in with its Microsoft Entra
identity (`DefaultAzureCredential`, or the credential passed to `AddAzureMonitorSink`). Give that identity the
`Monitoring Metrics Publisher` role on the data collection rule. Microsoft describes the resources in
[Ingest OTLP data into Azure Monitor](https://learn.microsoft.com/azure/azure-monitor/containers/opentelemetry-protocol-ingestion).

| Setting | Default | Meaning |
|---------|---------|---------|
| `Enabled` | `true` | Switches the whole sink |
| `ExportTraces`, `ExportLogs`, `ExportMetrics` | `true` | Switch one signal. A signal that is on needs its address |
| `TimeoutSeconds` | `30` | Timeout for one request |
| `MaxRetries` | `3` | Attempts for one batch |

### Metrics

The sink does not convert metrics, and Application Insights' own charts need delta temporality and exponential
histograms. The OpenTelemetry SDK sends cumulative counters and fixed buckets unless the sender changes it, so either set
this in the service that sends the metrics, or set `ExportMetrics` to `false`:

```csharp
builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics
    .AddView(instrument => instrument.GetType().GetGenericTypeDefinition() == typeof(Histogram<>)
        ? new Base2ExponentialBucketHistogramConfiguration()
        : null)
    .AddOtlpExporter((_, reader) => reader.TemporalityPreference = MetricReaderTemporalityPreference.Delta));
```

## Behavior

- Implements `ITraceSink`, `ILogSink`, and `IMetricsSink` in a single sink, and forwards each batch unchanged.
- Sends binary protobuf only, because Azure Monitor refuses OTLP JSON. A JSON batch is logged as a warning and skipped.
- Tries again after a timeout answer, 429 or a server error. Any other refusal is logged once.
- Refuses to ask for a token for an address that is not `https` under `ingest.monitor.azure.com`.

## Dependencies

| Package | Version |
|---------|---------|
| `Azure.Identity` | 1.21.0 |

## Related Projects

| Package | Description |
|---------|-------------|
| [HoneyDrunk.Telemetry.Abstractions](https://github.com/HoneyDrunkStudios/HoneyDrunk.Pulse) | Sink interfaces |
| [HoneyDrunk.Telemetry.Sink.Tempo](https://github.com/HoneyDrunkStudios/HoneyDrunk.Pulse) | Grafana Tempo trace sink |
| [HoneyDrunk.Telemetry.Sink.Loki](https://github.com/HoneyDrunkStudios/HoneyDrunk.Pulse) | Grafana Loki log sink |
| [HoneyDrunk.Telemetry.Sink.Mimir](https://github.com/HoneyDrunkStudios/HoneyDrunk.Pulse) | Grafana Mimir metrics sink |

## License

[MIT](https://opensource.org/licenses/MIT)

---

<p align="center"><strong>Built with 🍯 by HoneyDrunk Studios</strong></p>
<p align="center">
  <a href="https://github.com/HoneyDrunkStudios">GitHub</a>
</p>
