// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// One sink's configuration and what came of its exports since this collector instance started.
/// </summary>
/// <param name="Name">The sink name.</param>
/// <param name="State">Whether the sink is <c>on</c>, <c>off</c> or <c>incomplete</c> (on, but missing a setting it needs).</param>
/// <param name="Evidence">
/// What the totals count: <c>responses</c> are the backend's own HTTP answers, <c>handoff</c> means handed to a client
/// library that sends later, and <c>none</c> means the sink forwards nothing.
/// </param>
/// <param name="Signals">The signals the sink takes.</param>
/// <param name="Accepted">The number of successes.</param>
/// <param name="Failed">The number of failures, counting each retry.</param>
/// <param name="LastAcceptedAt">When the last success happened, or null when none has.</param>
/// <param name="LastFailedAt">When the last failure happened, or null when none has.</param>
/// <param name="LastFailure">The last failure's code, or null when none has happened.</param>
public sealed record SinkStatus(
    string Name,
    string State,
    string Evidence,
    IReadOnlyList<string> Signals,
    long Accepted = 0,
    long Failed = 0,
    DateTimeOffset? LastAcceptedAt = null,
    DateTimeOffset? LastFailedAt = null,
    string? LastFailure = null);
