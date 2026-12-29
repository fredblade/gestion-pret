# Loan application management

An internal tool for a **fictional** financial institution: an applicant files a request, an analyst
reviews it with a rule-by-rule explained score, a manager decides, and every step leaves a
tamper-evident trace. Portfolio project with synthetic data. The UI and main documentation are in
French: [README.md](README.md).

## Run

```bash
docker compose up -d --build --wait
```

Open <http://localhost:4300> (API docs at <http://localhost:8085/scalar/v1>). Demo accounts are
`demandeur`, `analyste`, `gestionnaire` and `admin` `@demo.test`, password `Demo-Pret-2026!`.

## What it shows

- ASP.NET Core (.NET 10) API, EF Core migrations, PostgreSQL, JWT with four roles.
- A state machine with separation of duties, enforced in the domain.
- A versioned, configurable scoring rule engine that explains its result, with what-if analysis.
- Append-only, hash-chained audit trail protected by database triggers.
- Angular 22 front end: applicant form, work queue, decision screen, dashboard, CSV/Excel export.
- 73 .NET tests and 16 Angular tests, an end-to-end smoke check and a headless browser walkthrough.
- Docker Compose, GitHub Actions, Azure Pipelines and Bicep.

## Limits

Azure, Azure Pipelines and GitHub Actions have **not been run against the real services** (Bicep
compiles and the workflow passes `actionlint`). The credit bureau is simulated and the credit rules
are invented. No load testing, MFA or external identity provider.
