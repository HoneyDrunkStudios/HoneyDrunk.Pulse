// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Pulse.Collector.Configuration;
using HoneyDrunk.Pulse.Collector.Reporting;
using HoneyDrunk.Vault.Abstractions;
using HoneyDrunk.Vault.Models;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace HoneyDrunk.Pulse.Collector.Endpoints;

/// <summary>
/// The collector's read-only report on itself, for an operator console.
/// </summary>
public static class StatusEndpoints
{
    /// <summary>
    /// Maps <c>GET /v1/status</c> when a read token is configured. Without one the route does not exist.
    /// </summary>
    /// <remarks>
    /// The read token is its own Vault secret. An ingestion token is for telemetry producers and does not open this route.
    /// </remarks>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="options">The collector options.</param>
    /// <returns>The endpoint route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapStatusEndpoint(this IEndpointRouteBuilder endpoints, PulseCollectorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.StatusReadTokenSecretName))
        {
            return endpoints;
        }

        var secret = new SecretIdentifier(options.StatusReadTokenSecretName);
        endpoints.MapGet("/v1/status", async (HttpContext context, ISecretStore secrets, CollectorStatusReader reader) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!await IsAllowedAsync(context.Request, secrets, secret, context.RequestAborted).ConfigureAwait(false))
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
                return Results.Unauthorized();
            }

            return Results.Ok(await reader.ReadAsync().ConfigureAwait(false));
        })
            .WithName("Status")
            .WithTags("Status");

        return endpoints;
    }

    private static async Task<bool> IsAllowedAsync(
        HttpRequest request, ISecretStore secrets, SecretIdentifier name, CancellationToken cancellationToken)
    {
        if (!AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var header)
            || !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(header.Parameter))
        {
            return false;
        }

        // Read on each request, so a rotated token takes effect without a restart.
        var expected = await secrets.TryGetSecretAsync(name, cancellationToken).ConfigureAwait(false);
        return expected.IsSuccess
            && !string.IsNullOrWhiteSpace(expected.Value?.Value)
            && CryptographicOperations.FixedTimeEquals(Hash(header.Parameter), Hash(expected.Value.Value));
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
