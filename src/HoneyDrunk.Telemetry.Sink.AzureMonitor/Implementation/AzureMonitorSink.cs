// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Telemetry.Abstractions.Abstractions;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using HoneyDrunk.Telemetry.Sink.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;

namespace HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;

/// <summary>
/// Forwards OTLP traces, logs, and metrics to Azure Monitor's own OTLP ingestion endpoints.
/// </summary>
/// <remarks>
/// Azure Monitor takes OTLP over HTTP in binary protobuf only. A JSON batch is reported and not sent.
/// </remarks>
/// <param name="httpClient">The HTTP client, which signs in through <see cref="AzureMonitorTokenHandler"/>.</param>
/// <param name="options">The Azure Monitor sink options.</param>
/// <param name="logger">The logger.</param>
public sealed partial class AzureMonitorSink(
    HttpClient httpClient,
    IOptions<AzureMonitorSinkOptions> options,
    ILogger<AzureMonitorSink> logger) : ITraceSink, ILogSink, IMetricsSink, IDisposable
{
    private const string ProtobufMediaType = "application/x-protobuf";

    private readonly AzureMonitorSinkOptions _options = options.Value;
    private bool _disposed;

    /// <inheritdoc />
    Task ITraceSink.ExportAsync(ReadOnlyMemory<byte> traceData, string contentType, CancellationToken cancellationToken) =>
        ExportAsync(traceData, contentType, "traces", _options.ExportTraces, _options.TracesEndpoint, cancellationToken);

    /// <inheritdoc />
    Task ILogSink.ExportAsync(ReadOnlyMemory<byte> logData, string contentType, CancellationToken cancellationToken) =>
        ExportAsync(logData, contentType, "logs", _options.ExportLogs, _options.LogsEndpoint, cancellationToken);

    /// <inheritdoc />
    Task IMetricsSink.ExportAsync(ReadOnlyMemory<byte> metricData, string contentType, CancellationToken cancellationToken) =>
        ExportAsync(metricData, contentType, "metrics", _options.ExportMetrics, _options.MetricsEndpoint, cancellationToken);

    /// <inheritdoc />
    Task ITraceSink.FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    Task ILogSink.FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    Task IMetricsSink.FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public void Dispose()
    {
        // The HTTP client belongs to its factory.
        _disposed = true;
    }

    private async Task ExportAsync(
        ReadOnlyMemory<byte> data,
        string contentType,
        string signal,
        bool signalEnabled,
        string? endpoint,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled || !signalEnabled)
        {
            return;
        }

        if (!MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
            || !string.Equals(mediaType.MediaType, ProtobufMediaType, StringComparison.OrdinalIgnoreCase))
        {
            LogNotProtobuf(signal);
            _options.OnBatchSkipped?.Invoke();
            return;
        }

        if (!string.IsNullOrWhiteSpace(endpoint) && !Uri.TryCreate(endpoint, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException($"The Azure Monitor address for {signal} is not an absolute URL.");
        }

        await HttpOtlpSinkExporter.ExportAsync(
            httpClient,
            new HttpOtlpSinkOptionsAdapter(
                endpoint,
                enabled: true,
                _options.TimeoutSeconds,
                _options.MaxRetries,
                headers: [],
                new HttpOtlpSinkAuthSecretNames(string.Empty, string.Empty, string.Empty)),
            data,
            contentType,
            new HttpOtlpSinkLogCallbacks(
                byteCount => LogExported(signal, byteCount),
                (statusCode, response) => LogExportFailed(signal, statusCode, response),
                (attempt, maxRetries, error) => LogExportRetry(signal, attempt, maxRetries, error),
                () => LogEndpointNotConfigured(signal)),
            applyHeaders: null,
            cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Debug,
        Message = "Exported {ByteCount} bytes of {Signal} to Azure Monitor")]
    private partial void LogExported(string signal, int byteCount);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Failed to export {Signal} to Azure Monitor. Status: {StatusCode}, Response: {Response}")]
    private partial void LogExportFailed(string signal, int statusCode, string response);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Debug,
        Message = "Retrying Azure Monitor {Signal} export (attempt {Attempt}/{MaxRetries}): {Error}")]
    private partial void LogExportRetry(string signal, int attempt, int maxRetries, string error);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "No Azure Monitor address is configured for {Signal}, skipping export")]
    private partial void LogEndpointNotConfigured(string signal);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Warning,
        Message = "Azure Monitor takes binary protobuf only, skipping a batch of {Signal} in another format")]
    private partial void LogNotProtobuf(string signal);
}
