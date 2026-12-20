// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// What this collector instance has received of one signal since it started.
/// </summary>
/// <param name="Name">The signal name.</param>
/// <param name="Batches">The number of batches received.</param>
/// <param name="Items">The number of items in those batches.</param>
/// <param name="LastReceivedAt">When the last batch arrived, or null when none has.</param>
public sealed record SignalStatus(string Name, long Batches, long Items, DateTimeOffset? LastReceivedAt);
