// Copyright (c) HoneyDrunk Studios. All rights reserved.

using Azure.Core;
using Azure.Identity;
using HoneyDrunk.Telemetry.Abstractions.Abstractions;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HoneyDrunk.Telemetry.Sink.AzureMonitor.Extensions;

/// <summary>
/// Extension methods for registering Azure Monitor sink services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Azure Monitor sink with options from configuration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="credential">The host's credential, or null for the default Azure credential.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAzureMonitorSink(
        this IServiceCollection services,
        IConfiguration configuration,
        TokenCredential? credential = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.Configure<AzureMonitorSinkOptions>(
            configuration.GetSection(AzureMonitorSinkOptions.SectionName));

        return services.AddAzureMonitorSinkCore(credential);
    }

    /// <summary>
    /// Adds the Azure Monitor sink with options from a delegate.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configureOptions">The options configuration delegate.</param>
    /// <param name="credential">The host's credential, or null for the default Azure credential.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAzureMonitorSink(
        this IServiceCollection services,
        Action<AzureMonitorSinkOptions> configureOptions,
        TokenCredential? credential = null)
    {
        services.Configure(configureOptions);

        return services.AddAzureMonitorSinkCore(credential);
    }

    private static IServiceCollection AddAzureMonitorSinkCore(
        this IServiceCollection services,
        TokenCredential? credential)
    {
        // One credential for the life of the host, because it holds the token cache.
        var hostCredential = credential ?? new DefaultAzureCredential();

        services.AddHttpClient<AzureMonitorSink>((serviceProvider, client) =>
        {
            var options = serviceProvider
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<AzureMonitorSinkOptions>>()
                .Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        }).AddHttpMessageHandler(() => new AzureMonitorTokenHandler(hostCredential));

        services.AddSingleton<ITraceSink>(sp => sp.GetRequiredService<AzureMonitorSink>());
        services.AddSingleton<ILogSink>(sp => sp.GetRequiredService<AzureMonitorSink>());
        services.AddSingleton<IMetricsSink>(sp => sp.GetRequiredService<AzureMonitorSink>());

        return services;
    }
}
