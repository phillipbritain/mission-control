# 1. A read-only viewer over existing sources, with alerts from the sources

Date: 2026-12-01

## Status

Accepted

## Context

Each personal project already sends its telemetry somewhere: ScoreMap sends crashes, exceptions, logs and viewer page views to Application Insights, has Azure Monitor alert rules and a budget alert, and its packages are watched by Dependabot on GitHub. Seeing all of this means visiting several portals per project. Mission Control is to be the one place to look, for every project, from a laptop or a phone.

It could collect and store data itself (polling the projects, keeping history in a database, raising its own alerts), or it could read the sources that already hold the data, when it is opened.

## Decision

Mission Control is a **read-only viewer over the existing sources**: Application Insights and Log Analytics, Azure Monitor, Azure Cost Management and GitHub. It keeps no database and collects nothing itself; each page queries the sources when it is opened.

**Alerts come from the sources**, never from Mission Control. An alert can link into Mission Control, but Mission Control needs not be running for anyone to be warned.

It runs as its own Azure Container App, **scaled to zero** when nobody is looking, behind Container Apps' built-in sign-in that admits only the owner. It reads with a managed identity that holds only read roles on each project's resource group, and a read-only GitHub token.

## Consequences

- Nothing to back up or migrate, and no history to lose: the sources keep their own (App Insights keeps 30 days for ScoreMap).
- Scaling to zero is safe, because no alert depends on Mission Control running; the cost is a few seconds' cold start on opening it.
- History is only as long as each source keeps it. A view that needs longer history, or a combined weekly digest, has to come from the sources too, or needs a new decision.
- Adding a project is one entry in `projects.json`, which also grants the read roles through the Terraform.
- A read role cannot change anything, so a fault in Mission Control cannot harm a project.
