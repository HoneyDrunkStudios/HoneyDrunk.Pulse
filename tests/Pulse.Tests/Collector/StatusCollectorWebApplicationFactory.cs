// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Vault.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HoneyDrunk.Pulse.Tests.Collector;

/// <summary>
/// Runs the real collector host with a status read token, optional sign-in and chosen sink settings.
/// </summary>
public sealed class StatusCollectorWebApplicationFactory : AuthenticatedCollectorWebApplicationFactory
{
    /// <summary>The status read token the fixture's Vault holds.</summary>
    public const string ReadToken = "fixture-status-read-token";

    private const string SecretName = "Pulse--StatusReadToken";
    private readonly Dictionary<string, string?> _previous = [];
    private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal) { [SecretName] = ReadToken };
    private readonly DictionarySecretStore _store;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatusCollectorWebApplicationFactory"/> class.
    /// </summary>
    public StatusCollectorWebApplicationFactory()
        : base(requireAuthentication: false)
    {
        _store = new DictionarySecretStore(_secrets);

        // Program binds collector options before the factory's configuration callbacks run, so these are set the way
        // the base fixture sets its own: as environment variables, restored on dispose.
        Set("HoneyDrunk__Pulse__Collector__StatusReadTokenSecretName", SecretName);
        Set("HoneyDrunk__Pulse__Collector__EnableTempoSink", "true");
        Set("HoneyDrunk__Pulse__Collector__EnableLokiSink", "true");
        Set("HoneyDrunk__Pulse__Collector__EnableSentrySink", "true");
        Set("HoneyDrunk__Pulse__Collector__EnablePostHogSink", "true");
        Set("HoneyDrunk__Pulse__Collector__EnableAzureMonitorSink", "true");
        Set("HoneyDrunk__Tempo__Endpoint", "https://tempo.test/v1/traces");
        Set("HoneyDrunk__Tempo__MaxRetries", "1");
        Set("HoneyDrunk__Sentry__Enabled", "false");
        Set("HoneyDrunk__AzureMonitor__Enabled", "false");
        Set("HoneyDrunk__PostHog__Enabled", "true");
        Set("HoneyDrunk__PostHog__BatchSize", "1");
    }

    /// <summary>Replaces the status read token, as a rotation in Vault does.</summary>
    /// <param name="value">The new token.</param>
    public void RotateReadToken(string value) => _secrets[SecretName] = value;

    /// <summary>Makes one secret's read throw, as it does when Vault is down.</summary>
    /// <param name="name">The secret name.</param>
    public void BreakSecret(string name) => _store.Unreadable = name;

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.Replace(
            ServiceDescriptor.Singleton<ISecretStore>(_store)));
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        try
        {
            base.Dispose(disposing);
        }
        finally
        {
            if (disposing)
            {
                foreach (var (name, value) in _previous)
                {
                    Environment.SetEnvironmentVariable(name, value);
                }
            }
        }
    }

    private void Set(string name, string value)
    {
        _previous[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }
}
