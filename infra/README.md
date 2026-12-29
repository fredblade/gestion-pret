# Déploiement Azure

**Pas encore exécuté contre un abonnement réel.** Les fichiers compilent (`bicep build`), mais aucune
ressource n'a été créée : le déploiement, les rôles, les sondes et les alertes restent à vérifier.

Prérequis : Azure CLI, un abonnement, le droit d'attribuer des rôles sur le groupe de ressources.

```bash
az group create --name rg-gestion-pret-staging --location canadacentral

export DATABASE_PASSWORD='...' JWT_SIGNING_KEY="$(openssl rand -base64 48)"
export ADMIN_EMAIL='admin@exemple.test' ADMIN_PASSWORD='...' ALERT_EMAIL='equipe@exemple.test'

# 1. Infrastructure sans les applications (crée le registre)
az deployment group create -g rg-gestion-pret-staging -p infra/main.bicepparam
ACR=$(az acr list -g rg-gestion-pret-staging --query '[0].name' -o tsv)

# 2. Images
az acr build -r "$ACR" -t api:v1 .
az acr build -r "$ACR" -t web:v1 ./web

# 3. Applications
az deployment group create -g rg-gestion-pret-staging -p infra/main.bicepparam \
  -p deployApps=true imageTag=v1 --query properties.outputs.webUrl.value
```

Région `canadacentral` : les données restent au Canada (Loi 25, résidence des données).
