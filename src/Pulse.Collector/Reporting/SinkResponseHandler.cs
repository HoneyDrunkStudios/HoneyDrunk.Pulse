// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// Counts what a sink's backend really answered. The sinks log a refused export and return normally, so the pipeline
/// cannot tell a refusal from a delivery; the HTTP exchange can. It changes neither the request nor the response.
/// </summary>
/// <param name="sink">The sink name.</param>
/// <param name="tracker">The status tracker.</param>
internal sealed class SinkResponseHandler(string sink, CollectorStatusTracker tracker) : DelegatingHandler
{
    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            tracker.RecordResponse(sink, (int)response.StatusCode, response.IsSuccessStatusCode);
            return response;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            tracker.RecordNoAnswer(sink);
            throw;
        }
    }
}
