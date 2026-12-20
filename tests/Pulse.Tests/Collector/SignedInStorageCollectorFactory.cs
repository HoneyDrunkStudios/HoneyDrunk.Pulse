// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using System.Collections.Concurrent;
using System.Net;

namespace HoneyDrunk.Pulse.Tests.Collector;

/// <summary>
/// Runs the real collector with optional sign-in and the Azure Monitor sink, whose requests are recorded instead of sent.
/// </summary>
public sealed class SignedInStorageCollectorFactory : AuthenticatedCollectorWebApplicationFactory
{
    private readonly Dictionary<string, string?> _previous = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="SignedInStorageCollectorFactory"/> class.
    /// </summary>
    public SignedInStorageCollectorFactory()
        : base(requireAuthentication: false)
    {
        Set("HoneyDrunk__Pulse__Collector__EnableAzureMonitorSink", "true");
        Set("HoneyDrunk__AzureMonitor__TracesEndpoint", "https://test.ingest.monitor.azure.com/traces");
        Set("HoneyDrunk__AzureMonitor__MetricsEndpoint", "https://test.ingest.monitor.azure.com/metrics");
        Set("HoneyDrunk__AzureMonitor__LogsEndpoint", "https://test.ingest.monitor.azure.com/logs");
    }

    /// <summary>
    /// Gets the paths the sink posted to.
    /// </summary>
    public ConcurrentQueue<string> Stored { get; } = new();

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.Configure<HttpClientFactoryOptions>(
            nameof(AzureMonitorSink),
            options => options.HttpMessageHandlerBuilderActions.Add(handlers =>
            {
                // Without the sign-in handler, so no test asks Azure for a token.
                handlers.AdditionalHandlers.Clear();
                handlers.PrimaryHandler = new Recorder(Stored);
            })));
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            foreach (var (name, value) in _previous)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }

    private void Set(string name, string value)
    {
        _previous[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }

    private sealed class Recorder(ConcurrentQueue<string> stored) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            stored.Enqueue(request.RequestUri!.AbsolutePath);
            return Task.FromResult(Accepted());
        }

        // A new response; whoever sent the request disposes it.
        private static HttpResponseMessage Accepted() => new(HttpStatusCode.OK);
    }
}
