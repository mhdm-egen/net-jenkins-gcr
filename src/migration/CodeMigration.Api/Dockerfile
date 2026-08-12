# Build with context = src/. Example:
#   docker build --file migration/CodeMigration.Api/Dockerfile -t migration-api:latest ./src

# --- build stage ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Shared MSBuild settings for everything under src/ — makes a missing ProjectReference an
# error (MSB9008) so a COPY omitted below fails here instead of as a downstream CS0246.
COPY Directory.Build.props .

# Copy csproj files first for restore-layer caching.
COPY migration/CodeMigration.Domain/*.csproj          migration/CodeMigration.Domain/
COPY migration/CodeMigration.Contracts/*.csproj       migration/CodeMigration.Contracts/
COPY migration/CodeMigration.Application/*.csproj      migration/CodeMigration.Application/
COPY migration/CodeMigration.Infrastructure/*.csproj   migration/CodeMigration.Infrastructure/
COPY migration/CodeMigration.Api/*.csproj              migration/CodeMigration.Api/
COPY Aspire/Cicd.Aspire.ServiceDefaults/*.csproj  Aspire/Cicd.Aspire.ServiceDefaults/
COPY shared/Cicd.IntegrationEvents/*.csproj       shared/Cicd.IntegrationEvents/
COPY shared/Cicd.Messaging/*.csproj               shared/Cicd.Messaging/
RUN dotnet restore migration/CodeMigration.Api/CodeMigration.Api.csproj

# Copy the rest and publish.
COPY migration/ migration/
COPY Aspire/Cicd.Aspire.ServiceDefaults/ Aspire/Cicd.Aspire.ServiceDefaults/
COPY shared/Cicd.IntegrationEvents/ shared/Cicd.IntegrationEvents/
COPY shared/Cicd.Messaging/ shared/Cicd.Messaging/
RUN dotnet publish migration/CodeMigration.Api/CodeMigration.Api.csproj -c Release -o /app/publish --no-restore

# --- runtime stage ---
# Uses the SDK image (not aspnet) on purpose: the engine shells out to `dotnet build` to verify an
# upgrade and drive the AI fix-the-breaks pass, which needs the SDK. Git operations use LibGit2Sharp
# (bundled native libs), so no `git` binary is required. Without the SDK, build-verify degrades to
# "not verified" — switch this back to aspnet:10.0 if you never enable Migration:Recipe:VerifyBuild.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS runtime
WORKDIR /app

# curl for the HEALTHCHECK + a non-root user (the SDK image has no built-in 'app' user).
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && useradd -m -u 1001 appuser

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
EXPOSE 8080
USER appuser

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=5 \
    CMD curl -fsS http://localhost:8080/ || exit 1

ENTRYPOINT ["dotnet", "CodeMigration.Api.dll"]
