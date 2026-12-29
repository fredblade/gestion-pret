# Loan application management

An internal tool for a **fictional** financial institution: an applicant files a request, an analyst reviews it
with a rule-by-rule explained score, a manager decides, and every step leaves a verifiable trace. Portfolio
project; all data is synthetic.

[Version française](README.fr.md) · [Business analysis](docs/analyse-affaires.md) (French) ·
[Security and reliability](docs/securite-fiabilite.md) (French) · [Azure deployment](infra/README.md)

![Decision screen with score explanation](docs/images/decision.png)

## The business problem

Requests tracked by email and spreadsheets lead to uneven decisions that are hard to justify, with no separation
of duties and no reliable history. The tool enforces one path (draft → submitted → under review → pending
approval → approved or refused), applies the same credit policy to everyone and prevents the person who
recommends from deciding.

## Run

Only Docker is required.

```bash
docker compose up -d --build --wait
```

The first start builds the images and generates data, which takes a few minutes. Open <http://localhost:4300>;
API documentation is at <http://localhost:8085/scalar/v1>. Ports are open on the local machine only.
`docker compose down -v` deletes the data. The interface is in French.

| Account | Role |
|---|---|
| `demandeur@demo.test` | Applicant |
| `analyste@demo.test` (or `analyste2@demo.test`) | Analyst |
| `gestionnaire@demo.test` | Manager |
| `admin@demo.test` | Administrator |

Demo password: `Demo-Pret-2026!` (change it with `DEMO_PASSWORD`, see `.env.example`).

## Architecture

```mermaid
flowchart LR
    U[Browser] --> W[nginx<br/>Angular 22]
    W -- /api --> A[ASP.NET Core API<br/>.NET 10]
    A --> S[Application services]
    S --> D[Domain<br/>state machine · scoring engine · audit]
    S --> E[EF Core]
    E --> P[(PostgreSQL 17)]
    A --> B[Credit bureau<br/>simulator]
```

| Folder | Content |
|---|---|
| `src/GestionPret.Domain` | Dependency-free business rules: states, roles, score, audit chain |
| `src/GestionPret.Infrastructure` | EF Core, migrations, demo data |
| `src/GestionPret.Api` | Endpoints, authentication, exports, dashboard |
| `web` | Angular interface in French |
| `tests`, `e2e` | xUnit tests, smoke test and browser walkthrough |
| `infra`, `.github`, `azure-pipelines.yml` | Bicep and pipelines |

### Worth a look

- **The state machine fits in one table**:
  [`LoanWorkflow.cs`](src/GestionPret.Domain/Applications/LoanWorkflow.cs).
- **The score is explainable**: each rule returns its value, the bracket reached and the points. The policy is
  versioned and the evaluation is frozen with the file.
- **The audit trail is append-only**, protected by PostgreSQL triggers and a hash chain.
- **Impact analysis**: before publishing a policy, the administrator sees how many files would change outcome.

## Measured results

| Check | Result |
|---|---|
| .NET tests (unit, and integration on a real PostgreSQL) | 73 passing |
| Angular tests (Vitest) | 16 passing |
| End-to-end smoke test, four roles and their refusals | 26 checks passing |
| Headless browser walkthrough (Playwright) | passing, no console errors |
| `dotnet format`, ESLint, `bicep build`, `actionlint` | clean |
| Vulnerable NuGet and npm packages | none at the time of the check |
| Backup and restore (`scripts/backup.sh`) | identical row counts |
| GitHub Actions | passing |

### What the demo data shows

These figures come from the seeded data generator and illustrate the tool.

- At startup: 157 submitted requests, 66 approved, 77 refused (46.2% approval rate).
- Median decision time: 3.4 days; 4 overrides of the engine's recommendation.
- Approval rate rises with score: 0% (20 to 39), 14% (40 to 59), 60% (60 to 79), 94% (80 and above).
- The total debt ratio is the rule that costs the most points.
- Simulation: raising the approval threshold from 72 to 85 and the review threshold from 50 to 60 would change the
  outcome of 43 of 157 files; recommended approvals would drop from 55 to 24.

SQL queries are in [`docs/sql/analyses.sql`](docs/sql/analyses.sql).

![Manager dashboard](docs/images/tableau-de-bord.png)

| Applicant form | Work queue | Policy simulation |
|---|---|---|
| ![Form](docs/images/formulaire.png) | ![Work queue](docs/images/file-de-travail.png) | ![Simulation](docs/images/simulation-politique.png) |

## Check it yourself

```bash
# .NET tests in a container (integration tests start their own PostgreSQL)
docker run --rm -v "$PWD:/src" -w /src -v /var/run/docker.sock:/var/run/docker.sock \
  -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
  mcr.microsoft.com/dotnet/sdk:10.0 dotnet test GestionPret.slnx

# Interface
cd web && npm ci && npm run lint && npm test -- --watch=false && npm run build

# End to end, with the stack running
node e2e/smoke.mjs
cd e2e && npm install && npx playwright install chromium && npm run walkthrough
```

In Git Bash, prefix the `docker run` command with `MSYS_NO_PATHCONV=1`. To develop the interface: `npm start` in
`web` (the proxy targets the API on port 8085).

## Skills demonstrated

| Skill | Where |
|---|---|
| Needs analysis, solution definition | `docs/analyse-affaires.md` (weighted options, user stories, backlog) |
| Quality of solutions and deliverables | three levels of tests, acceptance criteria, continuous integration |
| Digital tool development | API, interface, rules engine |
| C#, .NET | `src/`, `tests/` |
| TypeScript, JavaScript, Angular | `web/`, `e2e/` |
| SQL, data analysis and visualisation, Excel | `docs/sql/`, dashboard, CSV and Excel exports |
| Analytical models, experimentation | versioned scoring policy and impact analysis (rules) |
| Azure, infrastructure | `infra/main.bicep` |
| Automation, pipelines, scripts | `.github/workflows/ci.yml`, `azure-pipelines.yml`, `scripts/backup.sh` |
| Security, reliability, performance | roles, separation of duties, audit, rate limiting, probes |
| GitHub, Azure DevOps, Agile, Scrum | commit history, pipelines, iteration backlog |
