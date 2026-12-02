# Mission Control

A private dashboard, the single place to see every personal project: whether each site is up, its crashes and logs, and its packages. It is a read-only viewer over the projects' own sources (App Insights, Azure Monitor, Azure Cost Management and GitHub), and alerts come from those sources, not from Mission Control (ADR-0001).

## Layout

- `projects.json` — the projects, one entry each (see "Adding a project")
- `server/` — the ASP.NET Core server (.NET 11), solution `server/MissionControl.slnx`
  - `src/MissionControl.Server/` — the server: the project list (`Projects/`), a project's site, viewers, exceptions and logs (`Status/`), resource usage (`Usage/`), costs (`Costs/`), packages (`Packages/`), the weekly digest (`Digest/`), serving the page (`Hosting/`)
  - `src/MissionControl.AppHost/` — the Aspire app host for local runs
  - `tests/MissionControl.Server.Tests/` — the server's tests
- `web/` — the page (TypeScript, React, Vite): the project list, and each project's status page (`StatusPage.tsx`)
- `infra/terraform/` — the Azure resources and the sign-in; deploying is in `docs/deploy.md`

## Run

Needs the .NET 11 SDK, Node 24 or later and the [Aspire CLI](https://aspire.dev/get-started/install-cli/), as ScoreMap does. Then, from the repo's top:

```sh
(cd web && npm install)
aspire start
```

The page is at `http://localhost:5174`. There is no sign-in on a local run: on Azure, Container Apps' built-in sign-in stands in front of the app.

A status page reads the real sources, so a local run needs your own access to them: sign in with `az login` (Reader, Monitoring Reader and Log Analytics Reader on each project's resource group are enough), and give the server the subscription and a read-only GitHub token (`docs/deploy.md`, "Secrets") as user secrets. A section whose source isn't set up says so.

```sh
cd server/src/MissionControl.Server
dotnet user-secrets set Azure:SubscriptionId "$(az account show --query id -o tsv)"
dotnet user-secrets set GitHub:Token <token>
```

## Test

```sh
cd web && npm run lint && npm run build && npm test   # lint, type check and build, unit tests
dotnet test server/MissionControl.slnx                # server tests
```

## Adding a project

Add its entry to `projects.json`:

| Field | What it is |
| --- | --- |
| `name` | Its name on screen, unique |
| `gitHubRepository` | `owner/name` |
| `siteUrl` | Its live site |
| `resourceGroup` | The Azure resource group holding its resources, in Mission Control's subscription |
| `containerApp` | Its Container App in that group |
| `appInsights` | Its Application Insights resource in that group |

Then apply the Terraform (`docs/deploy.md`), which gives Mission Control's reader identity its read-only roles on the new group, and add the repository to the GitHub token's access.
