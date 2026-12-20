// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Telemetry.Abstractions.Abstractions;

namespace HoneyDrunk.Pulse.Collector.Ingestion;

/// <summary>
/// Passes a batch on to storage that costs money per byte only when the sender of the current request signed in.
/// </summary>
/// <remarks>
/// Without this, anyone who can reach an open collector could fill the store and run up the bill.
/// </remarks>
/// <typeparam name="TSink">The storage sink.</typeparam>
/// <param name="sink">The sink that stores the batch.</param>
/// <param name="requests">Gives the request being handled.</param>
public sealed class SignedInStorageSink<TSink>(TSink sink, IHttpContextAccessor requests) : ITraceSink, ILogSink, IMetricsSink
    where TSink : ITraceSink, ILogSink, IMetricsSink
{
    private bool IsSignedIn => requests.HttpContext?.User.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    Task ITraceSink.ExportAsync(ReadOnlyMemory<byte> traceData, string contentType, CancellationToken cancellationToken) =>
        IsSignedIn ? ((ITraceSink)sink).ExportAsync(traceData, contentType, cancellationToken) : Task.CompletedTask;

    /// <inheritdoc />
    Task ILogSink.ExportAsync(ReadOnlyMemory<byte> logData, string contentType, CancellationToken cancellationToken) =>
        IsSignedIn ? ((ILogSink)sink).ExportAsync(logData, contentType, cancellationToken) : Task.CompletedTask;

    /// <inheritdoc />
    Task IMetricsSink.ExportAsync(ReadOnlyMemory<byte> metricData, string contentType, CancellationToken cancellationToken) =>
        IsSignedIn ? ((IMetricsSink)sink).ExportAsync(metricData, contentType, cancellationToken) : Task.CompletedTask;

    /// <inheritdoc />
    Task ITraceSink.FlushAsync(CancellationToken cancellationToken) => ((ITraceSink)sink).FlushAsync(cancellationToken);

    /// <inheritdoc />
    Task ILogSink.FlushAsync(CancellationToken cancellationToken) => ((ILogSink)sink).FlushAsync(cancellationToken);

    /// <inheritdoc />
    Task IMetricsSink.FlushAsync(CancellationToken cancellationToken) => ((IMetricsSink)sink).FlushAsync(cancellationToken);
}
