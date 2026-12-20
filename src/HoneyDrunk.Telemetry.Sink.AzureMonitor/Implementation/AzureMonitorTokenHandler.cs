// Copyright (c) HoneyDrunk Studios. All rights reserved.

using Azure.Core;
using System.Net.Http.Headers;

namespace HoneyDrunk.Telemetry.Sink.AzureMonitor.Implementation;

/// <summary>
/// Signs each request in to Azure Monitor with the host's Microsoft Entra identity.
/// </summary>
/// <remarks>
/// The credential keeps and renews the token. A request to any other address is refused before a token is asked for,
/// so a wrong setting cannot hand the host's identity to another server.
/// </remarks>
/// <param name="credential">The host's credential.</param>
public sealed class AzureMonitorTokenHandler(TokenCredential credential) : DelegatingHandler
{
    private const string IngestionHostSuffix = ".ingest.monitor.azure.com";

    private static readonly TokenRequestContext TokenRequest = new(["https://monitor.azure.com/.default"]);

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.RequestUri is not { IsAbsoluteUri: true } address
            || address.Scheme != Uri.UriSchemeHttps
            || !address.Host.EndsWith(IngestionHostSuffix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The Azure Monitor sink sends only to an https address under ingest.monitor.azure.com.");
        }

        var token = await credential.GetTokenAsync(TokenRequest, cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
