# Azure deployment

Requires the Azure CLI, a subscription and the right to assign roles on the resource group.

```bash
az group create --name rg-gestion-pret-staging --location canadacentral

export DATABASE_PASSWORD='...' JWT_SIGNING_KEY="$(openssl rand -base64 48)"
export ADMIN_EMAIL='admin@exemple.test' ADMIN_PASSWORD='...' ALERT_EMAIL='equipe@exemple.test'

# 1. Infrastructure without the applications (creates the registry)
az deployment group create -g rg-gestion-pret-staging -p infra/main.bicepparam
ACR=$(az acr list -g rg-gestion-pret-staging --query '[0].name' -o tsv)

# 2. Images
az acr build -r "$ACR" -t api:v1 .
az acr build -r "$ACR" -t web:v1 ./web

# 3. Applications
az deployment group create -g rg-gestion-pret-staging -p infra/main.bicepparam \
  -p deployApps=true imageTag=v1 --query properties.outputs.webUrl.value
```

The `canadacentral` region keeps the data in Canada (data residency, Québec Law 25).
