# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

MCP Gateway is a reverse proxy and management layer for Model Context Protocol (MCP) servers, enabling scalable, session-aware routing, authorization, and lifecycle management of MCP servers in Kubernetes environments.

## Commands

### Build & Test (.NET)

```bash
# Restore dependencies
dotnet restore dotnet/Microsoft.McpGateway.sln

# Build
dotnet build dotnet/Microsoft.McpGateway.sln --configuration Release

# Run all tests
dotnet test dotnet/Microsoft.McpGateway.sln --configuration Release --verbosity normal

# Run a single test project
dotnet test dotnet/Microsoft.McpGateway.Management/test/Microsoft.McpGateway.Management.Test.csproj

# Run a specific test method
dotnet test dotnet/Microsoft.McpGateway.sln --filter "FullyQualifiedName~TestMethodName"
```

### Local Kubernetes Deployment

```bash
# Start local Docker registry
docker run -d -p 5000:5000 --name registry registry:2.7

# Build and push MCP Gateway service image
dotnet publish dotnet/Microsoft.McpGateway.Service/src/Microsoft.McpGateway.Service.csproj \
  -c Release /p:PublishProfile=localhost_5000.pubxml

# Build and push Tool Gateway Router image
dotnet publish dotnet/Microsoft.McpGateway.Tools/src/Microsoft.McpGateway.Tools.csproj \
  -c Release /p:PublishProfile=localhost_5000.pubxml

# Build and push sample server
docker build -f sample-servers/mcp-example/Dockerfile sample-servers/mcp-example \
  -t localhost:5000/mcp-example:1.0.0 && docker push localhost:5000/mcp-example:1.0.0

# Deploy to local Kubernetes
kubectl apply -f deployment/k8s/local-deployment.yml

# Port forward the gateway
kubectl port-forward -n adapter svc/mcpgateway-service 8000:8000

# Tear down
kubectl delete namespace adapter
```

## Architecture

### Projects

**`dotnet/Microsoft.McpGateway.Service/`** — Main ASP.NET Core API service (control plane + data plane entry point)
- Controllers: `ManagementController` (`/adapters/*`), `ToolManagementController` (`/tools/*`), `AdapterReverseProxyController` (`/adapters/{name}/mcp`, `/mcp`)
- Authentication: Azure Entra ID JWT Bearer in production; `DevAuthHandler` in development
- `McpSubPathAwareAuthenticationHandler`: Implements RFC 8414 resource metadata for MCP OAuth flows

**`dotnet/Microsoft.McpGateway.Management/`** — Core business logic library used by the service
- `Service/`: `AdapterManagementService`, `ToolManagementService` — CRUD + orchestration
- `Deployment/KubernetesAdapterDeploymentManager.cs` — Creates/updates/deletes K8s StatefulSets for MCP server pods
- `Store/`: `IAdapterResourceStore` / `IToolResourceStore` with Redis (dev), Cosmos DB (prod), and in-memory implementations
- `Authorization/SimplePermissionProvider.cs` — RBAC with roles (`mcp.admin`, `mcp.engineer`, etc.), creator checks

**`dotnet/Microsoft.McpGateway.Tools/`** — Tool Gateway Router; runs as its own MCP server in K8s
- Aggregates tool definitions from registered tool servers
- Routes tool execution requests to the appropriate backend via `HttpToolExecutor`

### Key Patterns

**Session-Aware Sticky Routing**: All requests with the same `session_id` are routed to the same MCP server pod. Session-to-pod mappings are stored in Redis/Cosmos via `AdapterSessionRoutingHandler` and `DistributedMemorySessionStore`.

**Transparent HTTP Proxy**: `HttpProxy.cs` strips inbound auth headers and forwards sanitized identity headers (`X-User-Id`, `X-Roles`) to backend MCP servers, then streams responses back.

**Dual Storage**: Development uses Redis for both caching and resource storage. Production uses Azure Cosmos DB for resource storage and Azure Cache for Redis for sessions. Both implement the same `IAdapterResourceStore`/`IToolResourceStore` interfaces.

**Adapter Lifecycle**: `POST /adapters` → validate/store metadata → create K8s StatefulSet → return resource. Status is polled via `GET /adapters/{name}/status`.

### Configuration

- `appsettings.json`: Azure AD tenant/client, Cosmos DB, Application Insights, container registry URL
- `appsettings.Development.json`: Redis on `localhost:6379`, local container registry `localhost:5000`
- Package versions centrally managed in `dotnet/Directory.Packages.props`

### Testing

Tests use MSTest + Moq. Test projects mirror the `src/` structure under `test/` in each project. The Management and Tools projects have the most test coverage.

### CI/CD

- `.github/workflows/main.yml`: Build + test on PR/push
- `.github/workflows/image.yml`: Build and push container images to GHCR on main branch push
