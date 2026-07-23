# Build with context = src/. Example:
#   docker build --file mcp/Mcp.Gateway/Dockerfile -t mcp-gateway:latest ./src

# --- build stage ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy csproj files first for restore-layer caching.
COPY mcp/Mcp.Gateway/*.csproj                     mcp/Mcp.Gateway/
COPY jenkins/Jenkins.Contracts/*.csproj           jenkins/Jenkins.Contracts/
COPY deployment/Deployment.Contracts/*.csproj     deployment/Deployment.Contracts/
COPY metering/Metering.Contracts/*.csproj         metering/Metering.Contracts/
COPY Aspire/Cicd.Aspire.ServiceDefaults/*.csproj  Aspire/Cicd.Aspire.ServiceDefaults/
RUN dotnet restore mcp/Mcp.Gateway/Mcp.Gateway.csproj

# Copy the rest and publish.
COPY mcp/ mcp/
COPY jenkins/Jenkins.Contracts/ jenkins/Jenkins.Contracts/
COPY deployment/Deployment.Contracts/ deployment/Deployment.Contracts/
COPY metering/Metering.Contracts/ metering/Metering.Contracts/
COPY Aspire/Cicd.Aspire.ServiceDefaults/ Aspire/Cicd.Aspire.ServiceDefaults/
RUN dotnet publish mcp/Mcp.Gateway/Mcp.Gateway.csproj -c Release -o /app/publish --no-restore

# --- runtime stage ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER app

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=5 \
    CMD curl -fsS http://localhost:8080/ || exit 1

ENTRYPOINT ["dotnet", "Mcp.Gateway.dll"]
