// Copyright (c) HoneyDrunk Studios. All rights reserved.

using HoneyDrunk.Vault.Abstractions;
using HoneyDrunk.Vault.Models;
using System.Net.Http.Headers;
using System.Text;

namespace HoneyDrunk.Telemetry.Sink.Shared;

/// <content>
/// The part of the shared exporter that signs in with credentials kept in Vault.
/// </content>
internal static partial class HttpOtlpSinkExporter
{
    /// <summary>
    /// Exports an OTLP payload with the headers and Vault credentials the options name.
    /// </summary>
    /// <param name="httpClient">The HTTP client.</param>
    /// <param name="secretStore">The Vault secret store.</param>
    /// <param name="options">The sink options.</param>
    /// <param name="payload">The OTLP payload.</param>
    /// <param name="contentType">The payload content type.</param>
    /// <param name="callbacks">Sink-specific log callbacks.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task ExportAsync(
        HttpClient httpClient,
        ISecretStore secretStore,
        IHttpOtlpSinkOptions options,
        ReadOnlyMemory<byte> payload,
        string contentType,
        HttpOtlpSinkLogCallbacks callbacks,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secretStore);

        return ExportAsync(
            httpClient,
            options,
            payload,
            contentType,
            callbacks,
            (request, token) => ApplyRequestHeadersAsync(request, secretStore, options, token),
            cancellationToken);
    }

    private static async Task ApplyRequestHeadersAsync(
        HttpRequestMessage request,
        ISecretStore secretStore,
        IHttpOtlpSinkOptions options,
        CancellationToken cancellationToken)
    {
        foreach (var header in options.Headers)
        {
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        var basicAuth = await TryGetSecretValueAsync(secretStore, options.BasicAuthSecretName, cancellationToken)
            .ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(basicAuth))
        {
            request.Headers.Authorization = BuildBasicAuthHeader(basicAuth);
            return;
        }

        var username = await TryGetSecretValueAsync(secretStore, options.UsernameSecretName, cancellationToken)
            .ConfigureAwait(false);
        var password = await TryGetSecretValueAsync(secretStore, options.PasswordSecretName, cancellationToken)
            .ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
        {
            request.Headers.Authorization = BuildBasicAuthHeader($"{username}:{password}");
        }
    }

    private static async Task<string?> TryGetSecretValueAsync(
        ISecretStore secretStore,
        string secretName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(secretName))
        {
            return null;
        }

        var result = await secretStore
            .TryGetSecretAsync(new SecretIdentifier(secretName), cancellationToken)
            .ConfigureAwait(false);

        return result.IsSuccess ? result.Value?.Value : null;
    }

    private static AuthenticationHeaderValue BuildBasicAuthHeader(string value)
    {
        if (AuthenticationHeaderValue.TryParse(value, out var parsed)
            && !string.IsNullOrWhiteSpace(parsed.Scheme))
        {
            return parsed;
        }

        var parameter = value.Contains(':', StringComparison.Ordinal)
            ? Convert.ToBase64String(Encoding.UTF8.GetBytes(value))
            : value;

        return new AuthenticationHeaderValue("Basic", parameter);
    }
}
