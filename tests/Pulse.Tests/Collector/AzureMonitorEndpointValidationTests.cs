// Copyright (c) HoneyDrunk Studios. All rights reserved.

using AwesomeAssertions;
using HoneyDrunk.Pulse.Collector.Configuration;
using HoneyDrunk.Telemetry.Sink.AzureMonitor.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HoneyDrunk.Pulse.Tests.Collector;

/// <summary>Tests the start-up check on the Azure Monitor sink's addresses.</summary>
public sealed class AzureMonitorEndpointValidationTests
{
    private static readonly PulseCollectorOptions Enabled = new() { EnableAzureMonitorSink = true };

    /// <summary>Every signal that is switched on needs an address, and each missing one is named.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task MissingAddressesStopANonDevelopmentStartAndAreNamed()
    {
        await using var app = Build("Production", options => options.ExportMetrics = false);

        var act = () => app.ValidateSinkEndpoints(Enabled);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*HoneyDrunk:AzureMonitor:TracesEndpoint*HoneyDrunk:AzureMonitor:LogsEndpoint*")
            .Which.Message.Should().NotContain("MetricsEndpoint");
    }

    /// <summary>Development warns and starts, and a full set of addresses starts anywhere.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task DevelopmentAndConfiguredCollectorsStart()
    {
        await using var development = Build("Development", _ => { });
        await using var production = Build("Production", options =>
        {
            options.TracesEndpoint = "https://traces.ingest.monitor.azure.com";
            options.LogsEndpoint = "https://logs.ingest.monitor.azure.com";
            options.MetricsEndpoint = "https://metrics.ingest.monitor.azure.com";
        });

        var inDevelopment = () => development.ValidateSinkEndpoints(Enabled);
        var inProduction = () => production.ValidateSinkEndpoints(Enabled);

        inDevelopment.Should().NotThrow();
        inProduction.Should().NotThrow();
    }

    private static WebApplication Build(string environment, Action<AzureMonitorSinkOptions> configure)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Services.Configure(configure);
        return builder.Build();
    }
}
