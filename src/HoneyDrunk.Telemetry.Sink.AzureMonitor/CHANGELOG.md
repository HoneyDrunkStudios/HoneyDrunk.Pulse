# Changelog

All notable changes to HoneyDrunk.Telemetry.Sink.AzureMonitor will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `AzureMonitorSinkOptions.OnBatchSkipped`: a callback for a batch that was left out because it is not binary protobuf

### Changed

- The sink now sends. It forwards OTLP traces, logs and metrics to Azure Monitor's own ingestion endpoints and signs in with the host's Microsoft Entra identity. Until now it only logged that a batch had arrived.
- **Breaking:** configure `TracesEndpoint`, `LogsEndpoint` and `MetricsEndpoint` instead of a connection string. `AddAzureMonitorSinkWithConnectionString`, `ConnectionStringSecretKey`, `CloudRoleName`, `CloudRoleInstance` and `SamplingRatio` are removed; none of them had any effect on what was sent.

## [0.4.2] - 2026-11-05

### Changed

- Refresh NuGet dependencies and adopt upstream package releases in dependency order. Preserve target frameworks and public contracts.

| Dependency | Previous | Updated |
| --- | --- | --- |
| OpenTelemetry.Instrumentation.Process | 1.14.0-beta.2 | 1.20.1-rc.1 |
| Azure.Monitor.OpenTelemetry.Exporter | 1.9.0 | 1.10.0 |
| Grpc.AspNetCore | 2.84.0 | 2.85.0 |
| Grpc.Tools | 2.84.0 | 2.85.0 |
| HoneyDrunk.Kernel | 0.8.1 | 0.8.2 |
| HoneyDrunk.Kernel.Abstractions | 0.8.1 | 0.8.2 |
| HoneyDrunk.Standards | 0.3.0 | 0.4.3 |
| HoneyDrunk.Standards.Tests | 0.3.0 | 0.4.3 |
| HoneyDrunk.Transport | 0.7.2 | 0.7.3 |
| HoneyDrunk.Transport.AzureServiceBus | 0.7.2 | 0.7.3 |
| HoneyDrunk.Transport.InMemory | 0.7.2 | 0.7.3 |
| HoneyDrunk.Vault | 0.8.1 | 0.8.2 |
| HoneyDrunk.Vault.EventGrid | 0.8.1 | 0.8.2 |
| HoneyDrunk.Vault.Providers.AppConfiguration | 0.8.1 | 0.8.2 |
| HoneyDrunk.Vault.Providers.AzureKeyVault | 0.8.1 | 0.8.2 |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.12 | 10.0.14 |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.12 | 10.0.14 |
| Microsoft.CodeAnalysis.NetAnalyzers | 10.0.401 | 10.0.403 |
| Microsoft.Extensions.Configuration.Abstractions | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Hosting | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Http | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Logging.Abstractions | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.12 | 10.0.14 |
| OpenTelemetry | 1.19.1 | 1.20.1 |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.19.1 | 1.20.1 |
| OpenTelemetry.Extensions.Hosting | 1.19.1 | 1.20.1 |
| OpenTelemetry.Instrumentation.AspNetCore | 1.19.0 | 1.20.1 |
| OpenTelemetry.Instrumentation.Http | 1.19.0 | 1.20.2 |
| OpenTelemetry.Instrumentation.Runtime | 1.19.0 | 1.20.1 |
| Sentry | 6.11.1 | 6.12.1 |

## [0.4.1] - 2026-09-26

### Changed

- Refresh dependency and shared build-tooling versions; preserve target frameworks and existing public contracts. See the [repository dependency changes](../../CHANGELOG.md).

## [0.4.0] - 2026-05-28

### Changed

- `ServiceCollectionExtensions`: the two `AddAzureMonitorSink` overloads moved adjacent (Sonar S4136).

### Internal

- Bumped `Azure.Monitor.OpenTelemetry.Exporter` `1.7.0 -> 1.8.1`.
- Bumped `Microsoft.Extensions.*` `10.0.7 -> 10.0.8`.
- See the [repo CHANGELOG](../../HoneyDrunk.Pulse/CHANGELOG.md) for the full release notes.

## [Unreleased]

### Changed

- Refreshed HoneyDrunk.Standards to 0.2.9 for ADR-0047 testing tooling alignment.

## [0.3.0] - 2026-05-18

### Changed

- Aligned package version to 0.3.0 for the coordinated Kernel adoption release.

## [0.2.0] - 2026-05-04

### Changed

- Released 0.2.0 as part of the ADR-0026 tenancy rollout and solution-wide package version alignment.

## [0.1.0] - 2026-02-21

### Added

- `AzureMonitorSink` implementing `ITraceSink`, `ILogSink`, and `IMetricsSink`
- OTLP data forwarding to Application Insights via Azure Monitor OpenTelemetry Exporter
- Connection string configuration via `AzureMonitorSinkOptions`
- `AddAzureMonitorSink` service registration extension
- Depends on Azure.Monitor.OpenTelemetry.Exporter 1.6.0
