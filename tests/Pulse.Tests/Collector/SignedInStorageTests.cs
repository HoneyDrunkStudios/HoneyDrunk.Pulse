// Copyright (c) HoneyDrunk Studios. All rights reserved.

using AwesomeAssertions;
using Google.Protobuf;
using OpenTelemetry.Proto.Collector.Logs.V1;
using OpenTelemetry.Proto.Collector.Metrics.V1;
using OpenTelemetry.Proto.Collector.Trace.V1;
using OpenTelemetry.Proto.Logs.V1;
using OpenTelemetry.Proto.Metrics.V1;
using OpenTelemetry.Proto.Trace.V1;
using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;

namespace HoneyDrunk.Pulse.Tests.Collector;

/// <summary>
/// With optional sign-in, anyone may send, but only a signed-in sender reaches Azure Monitor, which costs money per byte.
/// </summary>
/// <param name="factory">The collector fixture.</param>
[Collection(CollectorEnvVarCollection.CollectionName)]
public sealed class SignedInStorageTests(SignedInStorageCollectorFactory factory) : IClassFixture<SignedInStorageCollectorFactory>
{
    /// <summary>A sender without a token is still accepted, and its batch is not stored.</summary>
    /// <param name="signal">The signal.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData("traces")]
    [InlineData("metrics")]
    [InlineData("logs")]
    public async Task WithoutATokenABatchIsAcceptedAndNotStored(string signal)
    {
        var (status, stored) = await SendAsync(CreateRequest(signal, token: null));

        status.Should().Be(HttpStatusCode.OK);
        stored.Should().BeEmpty();
    }

    /// <summary>A signed-in sender's batch is stored.</summary>
    /// <param name="signal">The signal.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData("traces")]
    [InlineData("metrics")]
    [InlineData("logs")]
    public async Task WithAValidTokenABatchIsStored(string signal)
    {
        var (status, stored) = await SendAsync(CreateRequest(signal, factory.CreateAccessToken()));

        status.Should().Be(HttpStatusCode.OK);
        stored.Should().Equal("/" + signal);
    }

    /// <summary>The same rule holds on the gRPC route.</summary>
    /// <param name="signedIn">Whether the sender has a token.</param>
    /// <returns>The test task.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyASignedInGrpcBatchIsStored(bool signedIn)
    {
        var message = Payload("traces");
        var frame = new byte[message.Length + 5];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), message.Length);
        message.CopyTo(frame, 5);
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/opentelemetry.proto.collector.trace.v1.TraceService/Export", UriKind.Relative))
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = new ByteArrayContent(frame),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        request.Headers.TE.Add(new TransferCodingWithQualityHeaderValue("trailers"));
        request.Headers.Authorization = signedIn ? new AuthenticationHeaderValue("Bearer", factory.CreateAccessToken()) : null;

        var (status, stored) = await SendAsync(request);

        status.Should().Be(HttpStatusCode.OK);
        stored.Should().HaveCount(signedIn ? 1 : 0);
    }

    /// <summary>A sender that tries to sign in and fails is told so, instead of losing its batches quietly.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task ABadTokenIsRefused()
    {
        string[] tokens =
        [
            "not-a-jwt",
            factory.CreateAccessToken(audience: "unrelated-api"),
            factory.CreateAccessToken(expires: DateTime.UtcNow.AddMinutes(-2)),
            factory.CreateAccessToken(useUntrustedKey: true),
        ];

        foreach (var token in tokens)
        {
            using var request = CreateRequest("traces", token);
            var (status, stored) = await SendAsync(request);

            status.Should().Be(HttpStatusCode.Unauthorized);
            stored.Should().BeEmpty();
        }
    }

    private static HttpRequestMessage CreateRequest(string signal, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/otlp/v1/{signal}", UriKind.Relative))
        {
            Content = new ByteArrayContent(Payload(signal)),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-protobuf");
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);

        return request;
    }

    private static byte[] Payload(string signal)
    {
        IMessage message = signal switch
        {
            "traces" => new ExportTraceServiceRequest { ResourceSpans = { new ResourceSpans { ScopeSpans = { new ScopeSpans { Spans = { new Span { Name = "work" } } } } } } },
            "metrics" => new ExportMetricsServiceRequest { ResourceMetrics = { new ResourceMetrics { ScopeMetrics = { new ScopeMetrics { Metrics = { new Metric { Name = "count" } } } } } } },
            _ => new ExportLogsServiceRequest { ResourceLogs = { new ResourceLogs { ScopeLogs = { new ScopeLogs { LogRecords = { new LogRecord { SeverityText = "Information" } } } } } } },
        };

        return message.ToByteArray();
    }

    private async Task<(HttpStatusCode status, string[] stored)> SendAsync(HttpRequestMessage request)
    {
        using (request)
        {
            using var client = factory.CreateClient();
            factory.Stored.Clear();
            using var response = await client.SendAsync(request);
            await response.Content.ReadAsByteArrayAsync();

            return (status: response.StatusCode, stored: [.. factory.Stored]);
        }
    }
}
