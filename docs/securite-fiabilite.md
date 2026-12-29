# Sécurité et fiabilité

Portée : une démonstration avec des données synthétiques. Les éléments marqués **à faire** seraient
nécessaires avant de traiter de vrais renseignements personnels.

## Menaces et mesures

| Menace | Mesure en place | Reste à faire |
|---|---|---|
| Vol de mot de passe, force brute | Hachage PBKDF2 (ASP.NET Core Identity), 12 caractères minimum, verrouillage après 5 échecs, limite de débit sur la connexion | Authentification multifacteur, fournisseur d'identité (Entra ID), réinitialisation de mot de passe |
| Vol du jeton (XSS) | Politique CSP stricte, échappement d'Angular, jeton d'une heure gardé dans `sessionStorage` | Témoin `HttpOnly` avec protection CSRF ; révocation : un rôle retiré reste valide jusqu'à l'expiration du jeton |
| Accès à un dossier d'autrui (IDOR) | Filtre de visibilité dans chaque requête ; un dossier invisible répond 404 ; tests d'intégration | |
| Fraude interne | Séparation des tâches dans le domaine, et non seulement dans l'interface ; l'administrateur ne lit pas les dossiers | Double contrôle sur les changements de rôles et de politique |
| Falsification de l'historique | Journal en ajout seulement (contexte EF et déclencheurs PostgreSQL), chaîne de hachage vérifiable | Un propriétaire de la base peut retirer les déclencheurs et recalculer la chaîne : copier les empreintes vers un stockage immuable et utiliser un rôle applicatif sans droits de modification de schéma |
| Décisions concurrentes | Jeton de concurrence (`xmin`) : un écran périmé reçoit 409 | |
| Injection SQL | Requêtes paramétrées d'EF Core ; motifs de recherche échappés | |
| Injection de formules CSV | Cellules commençant par `= + - @` préfixées d'une apostrophe | |
| Déni de service | Limite de 300 requêtes par minute par utilisateur ou adresse, pagination plafonnée, corps limité à 64 ko par le proxy | Pare-feu applicatif (Front Door) |
| Dépendance vulnérable | `dotnet list package --vulnerable` et `npm audit` en intégration continue, aussi chaque semaine ; les avertissements NuGet font échouer la compilation | Analyse des images de conteneurs |
| Fuite de secrets | Aucun secret dans le dépôt ; en démo, clé de signature aléatoire à chaque démarrage ; dans Azure, Key Vault et identité managée | Rotation planifiée |

La limite de débit est conservée en mémoire : avec plusieurs instances de l'API, il faudrait la
déplacer au point d'entrée.

## Renseignements personnels

- Les journaux applicatifs contiennent des identifiants, pas de noms, de revenus ni de courriels.
- Le journal d'audit contient des noms et les commentaires des décisions : sa durée de conservation
  est **à définir**.
- Chiffrement en transit et au repos fourni par la plateforme Azure ; en local, HTTP sur la machine
  seulement.

## Sauvegardes et reprise

- Local : `sh scripts/backup.sh` produit un `pg_dump`, le restaure dans une base temporaire et compare
  le nombre de lignes.
- Azure (décrit dans Bicep, **non exécuté**) : sauvegardes automatiques du serveur PostgreSQL avec
  restauration à un instant donné (7 jours en préproduction, 35 en production, copie géographique et
  haute disponibilité par zones en production).
- Objectifs proposés : perte de données maximale de 15 minutes, reprise en moins de 4 heures. À
  vérifier par un exercice de restauration chaque trimestre.

## Surveillance

- `/health/live` (le processus répond) et `/health/ready` (la base est joignable).
- Journaux structurés en JSON avec identifiant de trace ; une action refusée et une connexion échouée
  produisent un avertissement.
- Azure : journaux dans Log Analytics, alertes sur les redémarrages de l'API et le stockage de la base.
- **À faire :** métriques et traces (OpenTelemetry), alertes sur le taux d'erreurs et la latence,
  objectifs de niveau de service.

## Déploiement

Les migrations s'exécutent au démarrage de l'API, avec une seule instance. Pour plusieurs instances,
il faudrait une étape de migration distincte dans le pipeline (bundle EF) avec un compte séparé.
