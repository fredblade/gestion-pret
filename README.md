# Gestion des demandes de prêt

Outil interne pour une institution financière **fictive** : un demandeur dépose une demande, un
analyste l'évalue à l'aide d'un score expliqué règle par règle, un gestionnaire décide, et chaque
geste laisse une trace vérifiable. Projet de portfolio ; toutes les données sont synthétiques.

[English version](README.en.md) · [Analyse d'affaires](docs/analyse-affaires.md) ·
[Sécurité et fiabilité](docs/securite-fiabilite.md) · [Déploiement Azure](infra/README.md)

![Écran de décision avec l'explication du score](docs/images/decision.png)

## Le problème d'affaires

Des demandes suivies par courriel et dans des chiffriers donnent des décisions inégales, difficiles
à justifier, sans séparation des tâches ni historique fiable. L'outil impose un parcours
(brouillon → soumise → en analyse → en approbation → approuvée ou refusée), applique la même
politique de crédit à tous et empêche la personne qui recommande de décider.

## Démarrer

Seul Docker est nécessaire.

```bash
docker compose up -d --build --wait
```

Le premier démarrage construit les images et génère les données : comptez quelques minutes.
Ouvrir <http://localhost:4300>. La documentation de l'API est à <http://localhost:8085/scalar/v1>.
Les ports ne sont ouverts que sur la machine locale. `docker compose down -v` efface les données.

| Compte | Rôle |
|---|---|
| `demandeur@demo.test` | Demandeur |
| `analyste@demo.test` (ou `analyste2@demo.test`) | Analyste |
| `gestionnaire@demo.test` | Gestionnaire |
| `admin@demo.test` | Administrateur |

Mot de passe de démonstration : `Demo-Pret-2026!` (modifiable avec `DEMO_PASSWORD`, voir
`.env.example`).

## Architecture

```mermaid
flowchart LR
    U[Navigateur] --> W[nginx<br/>Angular 22]
    W -- /api --> A[API ASP.NET Core<br/>.NET 10]
    A --> S[Services applicatifs]
    S --> D[Domaine<br/>machine à états · moteur de score · journal]
    S --> E[EF Core]
    E --> P[(PostgreSQL 17)]
    A --> B[Bureau de crédit<br/>simulé]
```

| Dossier | Contenu |
|---|---|
| `src/GestionPret.Domain` | Règles d'affaires, sans dépendance : états, rôles, score, chaîne d'audit |
| `src/GestionPret.Infrastructure` | EF Core, migrations, données de démonstration |
| `src/GestionPret.Api` | Points d'entrée, authentification, exports, tableau de bord |
| `web` | Interface Angular en français |
| `tests`, `e2e` | Tests xUnit, test de fumée et parcours dans le navigateur |
| `infra`, `.github`, `azure-pipelines.yml` | Bicep et pipelines |

### Points à regarder

- **La machine à états tient dans un tableau** :
  [`LoanWorkflow.cs`](src/GestionPret.Domain/Applications/LoanWorkflow.cs).
- **Le score est explicable** : chaque règle retourne sa valeur, la tranche atteinte et les points.
  La politique est versionnée et l'évaluation est figée avec le dossier.
- **Le journal est en ajout seulement**, protégé par des déclencheurs PostgreSQL et une chaîne de
  hachage.
- **Analyse d'impact** : avant de publier une politique, l'administrateur voit combien de dossiers
  changeraient d'avis.

## Résultats mesurés

Obtenus sur un PC Windows 11 avec Docker.

| Vérification | Résultat |
|---|---|
| Tests .NET (unitaires et d'intégration sur un vrai PostgreSQL) | 73 réussis |
| Tests Angular (Vitest) | 16 réussis |
| Test de fumée de bout en bout, quatre rôles et leurs refus | 26 vérifications réussies |
| Parcours dans un navigateur sans interface (Playwright) | réussi, aucune erreur dans la console |
| `dotnet format`, ESLint, `bicep build`, `actionlint` | sans erreur |
| Paquets NuGet et npm vulnérables | aucun au moment de la vérification |
| Sauvegarde puis restauration (`scripts/backup.sh`) | nombres de lignes identiques |

### Ce que montrent les données de démonstration

Ces chiffres viennent de données **inventées** par le générateur (graine fixe) : ils illustrent
l'outil et ne disent rien du crédit réel.

- Au démarrage : 157 demandes soumises, 66 approuvées, 77 refusées (taux d'approbation de 46,2 %).
- Délai médian de décision : 3,4 jours ; 4 dérogations à l'avis du moteur.
- Le taux d'approbation monte avec le score : 0 % (20 à 39), 14 % (40 à 59), 60 % (60 à 79),
  94 % (80 et plus). C'est attendu, puisque le générateur suit le plus souvent l'avis du moteur.
- Le ratio d'endettement total est la règle qui coûte le plus de points.
- Simulation : relever le seuil d'approbation de 72 à 85 et le seuil d'examen de 50 à 60 changerait
  l'avis de 43 dossiers sur 157 ; les approbations recommandées passeraient de 55 à 24.

Les requêtes SQL sont dans [`docs/sql/analyses.sql`](docs/sql/analyses.sql).

![Tableau de bord du gestionnaire](docs/images/tableau-de-bord.png)

| Formulaire du demandeur | File de travail | Simulation de politique |
|---|---|---|
| ![Formulaire](docs/images/formulaire.png) | ![File de travail](docs/images/file-de-travail.png) | ![Simulation](docs/images/simulation-politique.png) |

## Vérifier soi-même

```bash
# Tests .NET, dans un conteneur (les tests d'intégration démarrent leur propre PostgreSQL)
docker run --rm -v "$PWD:/src" -w /src -v /var/run/docker.sock:/var/run/docker.sock \
  -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
  mcr.microsoft.com/dotnet/sdk:10.0 dotnet test GestionPret.slnx

# Interface
cd web && npm ci && npm run lint && npm test -- --watch=false && npm run build

# Bout en bout, la pile étant démarrée
node e2e/smoke.mjs
cd e2e && npm install && npx playwright install chromium && npm run walkthrough
```

Sous Git Bash, préfixer la commande `docker run` de `MSYS_NO_PATHCONV=1`. Pour développer
l'interface : `npm start` dans `web` (le mandataire vise l'API sur le port 8085).

## Qualifications de l'offre

| Qualification | Où la voir |
|---|---|
| Analyse des besoins, définition de solutions | `docs/analyse-affaires.md` (options pondérées, récits, carnet) |
| Qualité des solutions et livrables | tests à trois niveaux, critères d'acceptation, intégration continue |
| Développement d'outils numériques | API, interface, moteur de règles |
| C#, .NET | `src/`, `tests/` |
| TypeScript, JavaScript, Angular | `web/`, `e2e/` |
| SQL, analyse et visualisation de données, Excel | `docs/sql/`, tableau de bord, exports CSV et Excel |
| Modèles analytiques, expérimentation | politique de score versionnée et analyse d'impact (règles, pas d'apprentissage automatique) |
| Azure, infrastructure | `infra/main.bicep` (non déployé) |
| Automatisation, pipelines, scripts | `.github/workflows/ci.yml`, `azure-pipelines.yml`, `scripts/backup.sh` |
| Sécurité, fiabilité, performance | rôles, séparation des tâches, audit, limite de débit, sondes ; `docs/securite-fiabilite.md` |
| GitHub, Azure DevOps, Agile, Scrum | historique des commits, pipelines, carnet par itérations |

## Limites

- **Pas encore exécuté contre les services réels** : Azure (Bicep compilé seulement), Azure Pipelines
  et GitHub Actions. Les étapes à suivre pour Azure sont dans [`infra/README.md`](infra/README.md) ;
  GitHub Actions s'exécutera à la première poussée du dépôt.
- Le bureau de crédit est simulé, et les règles de crédit sont inventées.
- Pas d'authentification multifacteur, de fournisseur d'identité, de courriels ni de pièces jointes.
- Le tableau de bord agrège en mémoire : convenable pour des milliers de dossiers, pas des millions.
- Aucun essai de charge : la performance n'a pas été mesurée.
- L'interface est seulement en français et en thème clair.
