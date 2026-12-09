# Build context: repository root

FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute AS base
# Ubuntu 26.04 (Resolute), CVE-2026-109518: bootstrap Ubuntu's APT fix with retries disabled, as Canonical recommends.
# USN-9730-1: the patched glibc source packages are required in this stage.
RUN apt-get -o Acquire::Retries=0 update \
    && apt-get -o Acquire::Retries=0 install -y --no-install-recommends --only-upgrade '?source-package(^apt$)' \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' apt)" ge 3.2.1ubuntu0.1 \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libapt-pkg7.0)" ge 3.2.1ubuntu0.1 \
    && DEBIAN_FRONTEND=noninteractive apt-get -o Acquire::Retries=0 install -y \
        --no-install-recommends --only-upgrade '?source-package(^glibc$)' \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libc6)" ge 2.43-2ubuntu2.8 \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libc-bin)" ge 2.43-2ubuntu2.8 \
    && rm -rf /var/lib/apt/lists/*
# Run as a non-root user. mcr.microsoft.com/dotnet/aspnet:11.0-resolute defines APP_UID, but pinning the
# numeric UID explicitly removes the dependency on that base-image detail and prevents the
# directive from collapsing to USER "" if APP_UID ever becomes unset (CodeQL flags the latter
# as a hardening risk).
USER 1654
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0.101-resolute AS build
# The SDK stage has an independent OS package set and needs the same bootstrap fix.
# USN-9730-1: the patched glibc source packages are required in this stage.
RUN apt-get -o Acquire::Retries=0 update \
    && apt-get -o Acquire::Retries=0 install -y --no-install-recommends --only-upgrade '?source-package(^apt$)' \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' apt)" ge 3.2.1ubuntu0.1 \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libapt-pkg7.0)" ge 3.2.1ubuntu0.1 \
    && DEBIAN_FRONTEND=noninteractive apt-get -o Acquire::Retries=0 install -y \
        --no-install-recommends --only-upgrade '?source-package(^glibc$)' \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libc6)" ge 2.43-2ubuntu2.8 \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libc-bin)" ge 2.43-2ubuntu2.8 \
    && rm -rf /var/lib/apt/lists/*
ARG BUILD_CONFIGURATION=Release
ARG DOTNET_CLI_TELEMETRY_OPTOUT=1
WORKDIR /workspace

COPY ["global.json", "Directory.Build.props", "./"]

COPY ["src/Pulse.Collector/HoneyDrunk.Pulse.Collector.csproj", "src/Pulse.Collector/"]
COPY ["src/HoneyDrunk.Pulse.Contracts/HoneyDrunk.Pulse.Contracts.csproj", "src/HoneyDrunk.Pulse.Contracts/"]
COPY ["src/HoneyDrunk.Telemetry.Abstractions/HoneyDrunk.Telemetry.Abstractions.csproj", "src/HoneyDrunk.Telemetry.Abstractions/"]
COPY ["src/HoneyDrunk.Telemetry.OpenTelemetry/HoneyDrunk.Telemetry.OpenTelemetry.csproj", "src/HoneyDrunk.Telemetry.OpenTelemetry/"]
COPY ["src/HoneyDrunk.Telemetry.Sink.AzureMonitor/HoneyDrunk.Telemetry.Sink.AzureMonitor.csproj", "src/HoneyDrunk.Telemetry.Sink.AzureMonitor/"]
COPY ["src/HoneyDrunk.Telemetry.Sink.Loki/HoneyDrunk.Telemetry.Sink.Loki.csproj", "src/HoneyDrunk.Telemetry.Sink.Loki/"]
COPY ["src/HoneyDrunk.Telemetry.Sink.Mimir/HoneyDrunk.Telemetry.Sink.Mimir.csproj", "src/HoneyDrunk.Telemetry.Sink.Mimir/"]
COPY ["src/HoneyDrunk.Telemetry.Sink.PostHog/HoneyDrunk.Telemetry.Sink.PostHog.csproj", "src/HoneyDrunk.Telemetry.Sink.PostHog/"]
COPY ["src/HoneyDrunk.Telemetry.Sink.Sentry/HoneyDrunk.Telemetry.Sink.Sentry.csproj", "src/HoneyDrunk.Telemetry.Sink.Sentry/"]
COPY ["src/HoneyDrunk.Telemetry.Sink.Tempo/HoneyDrunk.Telemetry.Sink.Tempo.csproj", "src/HoneyDrunk.Telemetry.Sink.Tempo/"]
RUN dotnet restore "src/Pulse.Collector/HoneyDrunk.Pulse.Collector.csproj"

# Recursive copy is bounded by .dockerignore at the build-context root, which
# excludes bin/, obj/, TestResults/, .git/, .vs/, .env*, secrets.json,
# appsettings.Development.json, *.pfx, *.snk, and test projects (Sonar S6470).
COPY . .
WORKDIR "/workspace/src/Pulse.Collector"
RUN dotnet build "HoneyDrunk.Pulse.Collector.csproj" -c "$BUILD_CONFIGURATION" -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "HoneyDrunk.Pulse.Collector.csproj" -c "$BUILD_CONFIGURATION" -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "HoneyDrunk.Pulse.Collector.dll"]
