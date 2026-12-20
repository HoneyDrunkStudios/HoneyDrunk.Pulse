// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// One collector instance's report on itself. Totals live in memory, so they start again with each instance and
/// cover only the instance that answered.
/// </summary>
/// <param name="SchemaVersion">The version of this contract.</param>
/// <param name="GeneratedAt">When the report was made.</param>
/// <param name="InstanceId">A random identifier for this process, which tells one instance's totals from another's.</param>
/// <param name="StartedAt">When this instance started.</param>
/// <param name="Environment">The configured telemetry environment.</param>
/// <param name="Signals">What has been received.</param>
/// <param name="Sinks">Every sink the collector knows, on or off.</param>
public sealed record CollectorStatusReport(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    string InstanceId,
    DateTimeOffset StartedAt,
    string Environment,
    IReadOnlyList<SignalStatus> Signals,
    IReadOnlyList<SinkStatus> Sinks);
