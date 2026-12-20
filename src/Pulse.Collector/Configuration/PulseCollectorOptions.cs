// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Pulse.Collector.Configuration;

/// <summary>
/// Configuration options for the Pulse Collector service.
/// </summary>
public sealed class PulseCollectorOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "HoneyDrunk:Pulse:Collector";

    /// <summary>
    /// Gets or sets the service name for telemetry.
    /// </summary>
    public string ServiceName { get; set; } = "Pulse.Collector";

    /// <summary>
    /// Gets or sets the Studio identifier for Grid identity.
    /// </summary>
    public string StudioId { get; set; } = "honeydrunk";

    /// <summary>
    /// Gets or sets the environment name.
    /// </summary>
    public string Environment { get; set; } = "development";

    /// <summary>
    /// Gets or sets a value indicating whether Transport event publishing is enabled.
    /// </summary>
    public bool EnableTransportPublishing { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the PostHog sink is enabled.
    /// Default is false; sinks must be explicitly enabled.
    /// </summary>
    public bool EnablePostHogSink { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Sentry sink is enabled.
    /// Default is false; sinks must be explicitly enabled.
    /// </summary>
    public bool EnableSentrySink { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Tempo sink is enabled.
    /// Default is false; sinks must be explicitly enabled.
    /// </summary>
    public bool EnableTempoSink { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Loki sink is enabled.
    /// Default is false; sinks must be explicitly enabled.
    /// </summary>
    public bool EnableLokiSink { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Mimir sink is enabled.
    /// Default is false; sinks must be explicitly enabled.
    /// </summary>
    public bool EnableMimirSink { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Azure Monitor sink is enabled.
    /// Default is false; sinks must be explicitly enabled.
    /// </summary>
    public bool EnableAzureMonitorSink { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to require authentication for OTLP endpoints.
    /// When enabled, a JWT authority and audience must be configured in every environment.
    /// </summary>
    public bool RequireOtlpAuthentication { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether anonymous OTLP ingestion is deliberately allowed
    /// outside Development. Only use behind an independently authenticated, network-isolated gateway.
    /// This does not bypass authentication when <see cref="RequireOtlpAuthentication"/> is enabled.
    /// </summary>
    public bool AllowUnauthenticatedOtlpInNonDevelopment { get; set; }

    /// <summary>
    /// Gets or sets the HTTPS OpenID Connect authority used to validate OTLP bearer tokens.
    /// </summary>
    public string? OtlpAuthenticationAuthority { get; set; }

    /// <summary>
    /// Gets or sets the dedicated collector audience required in OTLP bearer tokens.
    /// </summary>
    public string? OtlpAuthenticationAudience { get; set; }

    /// <summary>
    /// Gets or sets the name of the Vault secret that holds the bearer token for <c>GET /v1/status</c>.
    /// Default is empty, and then the status route does not exist.
    /// </summary>
    public string StatusReadTokenSecretName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the transport adapter to use.
    /// Valid values: "InMemory" (Development only), "AzureServiceBus".
    /// </summary>
    public string TransportAdapter { get; set; } = "InMemory";

    /// <summary>
    /// Gets or sets the Azure Service Bus queue or topic name.
    /// Required when TransportAdapter is "AzureServiceBus".
    /// </summary>
    public string? ServiceBusQueueOrTopicName { get; set; }

    /// <summary>
    /// Gets or sets the maximum batch size for processing.
    /// </summary>
    public int MaxBatchSize { get; set; } = 1000;

    /// <summary>
    /// Gets or sets the processing timeout in seconds.
    /// </summary>
    public int ProcessingTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Gets a value indicating whether the collector checks the tokens of senders that present one.
    /// It must when every sender has to sign in, and when the Azure Monitor sink stores only what signed-in senders send.
    /// </summary>
    internal bool UsesOtlpAuthentication => RequireOtlpAuthentication || EnableAzureMonitorSink;
}
