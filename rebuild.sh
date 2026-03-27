# !/bin/sh

# 1. Rebuild and push the gateway image

dotnet publish dotnet/Microsoft.McpGateway.Service/src/Microsoft.McpGateway.Service.csproj -c Release /p:PublishProfile=localhost_5000.pubxml

dotnet publish dotnet/Microsoft.McpGateway.Tools/src/Microsoft.McpGateway.Tools.csproj -c Release /p:PublishProfile=localhost_5000.pubxml


# 2. Apply the manifest (picks up imagePullPolicy: Always)
kubectl apply -f deployment/k8s/local-deployment.yml

# 3. Force pod replacement with new image
kubectl rollout restart deployment mcpgateway -n adapter

# 4. Wait for rollout
kubectl rollout status deployment mcpgateway -n adapter