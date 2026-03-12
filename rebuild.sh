# !/bin/sh

# 1. Rebuild and push the gateway image
docker compose -f deployment/docker/docker-compose.yml build mcpgateway
docker push localhost:5000/microsoft-mcpgateway-service:latest

# 2. Apply the manifest (picks up imagePullPolicy: Always)
kubectl apply -f deployment/k8s/local-deployment.yml

# 3. Force pod replacement with new image
kubectl rollout restart deployment mcpgateway -n adapter

# 4. Wait for rollout
kubectl rollout status deployment mcpgateway -n adapter