// Copyright (c) HoneyDrunk Studios. All rights reserved.

using System.Net;
using System.Net.Http.Headers;

namespace HoneyDrunk.Telemetry.Sink.Shared;

/// <summary>
/// Shared HTTP OTLP export loop for the sinks that forward a payload to an HTTP backend.
/// </summary>
internal static partial class HttpOtlpSinkExporter
{
    /// <summary>
    /// Exports an OTLP payload, trying again after a passing failure.
    /// </summary>
    /// <param name="httpClient">The HTTP client.</param>
    /// <param name="options">The sink options.</param>
    /// <param name="payload">The OTLP payload.</param>
    /// <param name="contentType">The payload content type, which may carry parameters.</param>
    /// <param name="callbacks">Sink-specific log callbacks.</param>
    /// <param name="applyHeaders">Adds the sink's own headers to each request, or null when the client already does.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task ExportAsync(
        HttpClient httpClient,
        IHttpOtlpSinkOptions options,
        ReadOnlyMemory<byte> payload,
        string contentType,
        HttpOtlpSinkLogCallbacks callbacks,
        Func<HttpRequestMessage, CancellationToken, Task>? applyHeaders,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(callbacks);

        if (!options.Enabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(options.Endpoint))
        {
            callbacks.EndpointNotConfigured();
            return;
        }

        var maxRetries = Math.Max(1, options.MaxRetries);
        for (var attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                using var content = new ByteArrayContent(payload.ToArray());
                content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
                using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Endpoint, UriKind.Absolute))
                {
                    Content = content,
                };

                if (applyHeaders is not null)
                {
                    await applyHeaders(request, cancellationToken).ConfigureAwait(false);
                }

                using var response = await httpClient.SendAsync(request, cancellationToken)
                    .ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    callbacks.Exported(payload.Length);
                    return;
                }

                var responseBody = await response.Content
                    .ReadAsStringAsync(cancellationToken)
                    .ConfigureAwait(false);

                callbacks.ExportFailed((int)response.StatusCode, responseBody);
                if (!IsPassing(response.StatusCode) || attempt == maxRetries - 1)
                {
                    return;
                }
            }
            catch (HttpRequestException ex) when (attempt < maxRetries - 1)
            {
                callbacks.ExportRetry(attempt + 1, maxRetries, ex.Message);
            }

            await Task.Delay(GetRetryDelay(attempt + 1), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    // Any other refusal (a bad payload, a missing role) gets the same answer every time.
    private static bool IsPassing(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500;

    private static TimeSpan GetRetryDelay(int attempt) =>
        TimeSpan.FromMilliseconds(100 * Math.Pow(2, attempt));
}
