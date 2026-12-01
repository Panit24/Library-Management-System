# syntax=docker/dockerfile:1
# Multi-stage build for the ASP.NET Core API. Build context: the REPOSITORY ROOT (needs database/seed.sql).
#   build   : restore + publish (SDK image, ~800 MB, never shipped)
#   test    : runs the whole xUnit suite (used by the Compose "test" profile)
#   runtime : minimal ASP.NET runtime image that is actually deployed (~230 MB)

FROM mcr.microsoft.com/dotnet/sdk:8.0.428 AS build
WORKDIR /src/backend

# 1) Restore with only the project files copied: this layer is cached until a dependency changes.
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props backend/LibraryManagement.sln ./
COPY backend/src/Library.Domain/Library.Domain.csproj                 src/Library.Domain/
COPY backend/src/Library.Application/Library.Application.csproj       src/Library.Application/
COPY backend/src/Library.Infrastructure/Library.Infrastructure.csproj src/Library.Infrastructure/
COPY backend/src/Library.Api/Library.Api.csproj                       src/Library.Api/
COPY backend/tests/Directory.Build.props                              tests/
COPY backend/tests/Library.UnitTests/Library.UnitTests.csproj         tests/Library.UnitTests/
COPY backend/tests/Library.IntegrationTests/Library.IntegrationTests.csproj tests/Library.IntegrationTests/
RUN dotnet restore LibraryManagement.sln

# 2) Copy the sources and publish. The root .editorconfig matters: it marks EF migrations as generated code,
#    without it the analyzers (warnings-as-errors) fail the build inside the container only.
COPY .editorconfig /src/.editorconfig
COPY backend/ ./
COPY database/ /src/database/
RUN dotnet publish src/Library.Api/Library.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------------------------------------------------------------------------------------------------------
FROM build AS test
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1
ENTRYPOINT ["dotnet", "test", "LibraryManagement.sln", "--logger", "console;verbosity=normal"]

# ---------------------------------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:8.0.34 AS runtime
# curl is used only by the container HEALTHCHECK.
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish ./
# The app runs as a non-root user: give it a writable folder for Serilog's rolling JSON log files.
RUN mkdir -p /app/logs && chown "$APP_UID" /app/logs
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
EXPOSE 8080
# Run as the image's built-in non-root user (least privilege).
USER $APP_UID
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 \
  CMD curl -fsS http://localhost:8080/health/ready || exit 1
ENTRYPOINT ["dotnet", "Library.Api.dll"]
