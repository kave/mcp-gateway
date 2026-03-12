# Build context: dotnet/
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Packages.props .

# Copy project files first for layer-cached restore
COPY Microsoft.McpGateway.Management/src/Microsoft.McpGateway.Management.csproj \
     Microsoft.McpGateway.Management/src/
COPY Microsoft.McpGateway.Tools/src/Microsoft.McpGateway.Tools.csproj \
     Microsoft.McpGateway.Tools/src/

RUN dotnet restore Microsoft.McpGateway.Tools/src/Microsoft.McpGateway.Tools.csproj

COPY Microsoft.McpGateway.Management/src/ Microsoft.McpGateway.Management/src/
COPY Microsoft.McpGateway.Tools/src/ Microsoft.McpGateway.Tools/src/

RUN dotnet publish Microsoft.McpGateway.Tools/src/Microsoft.McpGateway.Tools.csproj \
    -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Microsoft.McpGateway.Tools.dll"]
