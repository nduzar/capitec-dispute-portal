# syntax=docker/dockerfile:1

# ---------------------------------------------------------------------------------------------
# 1. Build the React SPA
# ---------------------------------------------------------------------------------------------
FROM node:24-alpine AS web-build
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

# ---------------------------------------------------------------------------------------------
# 2. Restore and build the .NET solution (project files first so restore is cached)
# ---------------------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props DisputePortal.slnx .editorconfig ./
COPY src/DisputePortal.Domain/DisputePortal.Domain.csproj src/DisputePortal.Domain/
COPY src/DisputePortal.Application/DisputePortal.Application.csproj src/DisputePortal.Application/
COPY src/DisputePortal.Infrastructure/DisputePortal.Infrastructure.csproj src/DisputePortal.Infrastructure/
COPY src/DisputePortal.Api/DisputePortal.Api.csproj src/DisputePortal.Api/
COPY tests/Directory.Build.props tests/
COPY tests/DisputePortal.Domain.Tests/DisputePortal.Domain.Tests.csproj tests/DisputePortal.Domain.Tests/
COPY tests/DisputePortal.Application.Tests/DisputePortal.Application.Tests.csproj tests/DisputePortal.Application.Tests/
COPY tests/DisputePortal.Api.IntegrationTests/DisputePortal.Api.IntegrationTests.csproj tests/DisputePortal.Api.IntegrationTests/
COPY tests/DisputePortal.ArchitectureTests/DisputePortal.ArchitectureTests.csproj tests/DisputePortal.ArchitectureTests/
RUN dotnet restore DisputePortal.slnx

COPY src/ src/
COPY tests/ tests/
RUN dotnet build DisputePortal.slnx -c Release --no-restore

# Optional quality gate: `docker build --target test .` runs every backend test inside the image build.
FROM api-build AS test
RUN dotnet test --solution DisputePortal.slnx -c Release --no-build

FROM api-build AS publish
RUN dotnet publish src/DisputePortal.Api/DisputePortal.Api.csproj -c Release --no-build -o /app/publish \
    && mkdir -p /app/data/keys

# ---------------------------------------------------------------------------------------------
# 3. Runtime: distroless ("chiseled") ASP.NET image — no shell, no package manager, non-root
# ---------------------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS runtime
WORKDIR /app

COPY --from=publish /app/publish ./
COPY --from=web-build /src/web/dist ./wwwroot
# 1654 is the built-in non-root "app" user of the .NET images; it owns the writable data volume.
COPY --from=publish --chown=1654:1654 /app/data /app/data

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__Default="Data Source=/app/data/dispute-portal.db;Cache=Shared" \
    DataProtection__KeysDirectory=/app/data/keys

USER 1654
EXPOSE 8080
VOLUME ["/app/data"]

# Liveness/readiness are served at /health/live and /health/ready for the orchestrator to probe
# (the chiseled image deliberately ships no curl/wget for a Docker HEALTHCHECK).
ENTRYPOINT ["dotnet", "DisputePortal.Api.dll"]
