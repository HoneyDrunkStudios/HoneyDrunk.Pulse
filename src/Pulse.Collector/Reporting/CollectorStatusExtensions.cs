// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Pulse.Collector.Configuration;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using HoneyDrunk.Telemetry.Sink.Loki.Implementation;
using HoneyDrunk.Telemetry.Sink.Mimir.Implementation;
using HoneyDrunk.Telemetry.Sink.PostHog.Implementation;
using HoneyDrunk.Telemetry.Sink.PostHog.Options;
using HoneyDrunk.Telemetry.Sink.Sentry.Options;
using HoneyDrunk.Telemetry.Sink.Tempo.Implementation;
using HoneyDrunk.Vault.Abstractions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// Registers the collector's report on itself.
/// </summary>
public static class CollectorStatusExtensions
{
    /// <summary>
    /// Adds the status tracker and has the HTTP sinks' clients count their backends' answers.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddCollectorStatus(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<CollectorStatusTracker>();
        services.AddScoped(provider => new CollectorStatusReader(
            provider.GetRequiredService<CollectorStatusTracker>(),
            provider.GetRequiredService<IOptions<PulseCollectorOptions>>(),
            provider.GetRequiredService<ISecretStore>(),
            provider,
            provider.GetRequiredService<TimeProvider>()));

        // A typed client is registered under its type's name, so these add to the clients the sinks registered.
        services.CountResponses(nameof(TempoSink), CollectorStatusTracker.Tempo);
        services.CountResponses(nameof(LokiSink), CollectorStatusTracker.Loki);
        services.CountResponses(nameof(MimirSink), CollectorStatusTracker.Mimir);
        services.CountResponses(nameof(PostHogSink), CollectorStatusTracker.PostHog);
        services.CountResponses(nameof(AzureMonitorSink), CollectorStatusTracker.AzureMonitor);

        // These sinks keep a failure, or what they skip, to themselves, so they report through their options.
        services.AddOptions<PostHogSinkOptions>().Configure<CollectorStatusTracker>((options, tracker) =>
            options.OnSendFailed = error => tracker.RecordNotSent(CollectorStatusTracker.PostHog, error));
        services.AddOptions<SentrySinkOptions>().Configure<CollectorStatusTracker>((options, tracker) =>
            options.OnCaptured = () => tracker.RecordHandedOver(CollectorStatusTracker.Sentry));
        services.AddOptions<AzureMonitorSinkOptions>().Configure<CollectorStatusTracker>((options, tracker) =>
            options.OnBatchSkipped = () => tracker.RecordNotSent(CollectorStatusTracker.AzureMonitor));
        return services;
    }

    private static void CountResponses(this IServiceCollection services, string clientName, string sink) =>
        services.AddHttpClient(clientName).AddHttpMessageHandler(provider =>
            new SinkResponseHandler(sink, provider.GetRequiredService<CollectorStatusTracker>()));
}
