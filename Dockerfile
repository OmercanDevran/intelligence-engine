# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files
COPY intelligence-engine.sln ./
COPY global.json ./
COPY Directory.Build.props ./
COPY src/IntelligenceEngine.Api/IntelligenceEngine.Api.csproj src/IntelligenceEngine.Api/
COPY src/IntelligenceEngine.Core/IntelligenceEngine.Core.csproj src/IntelligenceEngine.Core/
COPY src/IntelligenceEngine.Pipeline/IntelligenceEngine.Pipeline.csproj src/IntelligenceEngine.Pipeline/
COPY src/IntelligenceEngine.Slices/IntelligenceEngine.Slices.csproj src/IntelligenceEngine.Slices/
COPY src/IntelligenceEngine.Mcp/IntelligenceEngine.Mcp.csproj src/IntelligenceEngine.Mcp/

# Restore dependencies
RUN dotnet restore src/IntelligenceEngine.Api/IntelligenceEngine.Api.csproj

# Copy remaining source
COPY src/ src/

# Publish
RUN dotnet publish src/IntelligenceEngine.Api/IntelligenceEngine.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN mkdir -p /data && chmod 777 /data
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "IntelligenceEngine.Api.dll"]
