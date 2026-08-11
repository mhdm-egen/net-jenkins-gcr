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
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl for the HEALTHCHECK; the aspnet base image doesn't include it.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER app

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=5 \
    CMD curl -fsS http://localhost:8080/ || exit 1

ENTRYPOINT ["dotnet", "CodeMigration.Api.dll"]
