# 2. A scheduled Container Apps job sends the weekly digest via Azure Communication Services Email

Date: 2026-12-02

## Status

Accepted

## Context

[ADR-0001](0001-read-only-viewer-over-existing-sources.md) keeps Mission Control scaled to zero when nobody is looking and notes that a combined weekly digest across projects needs a decision of its own.

The digest must run on a weekly schedule whether or not Mission Control's web app is awake, cover every project in `projects.json` (status and crashes, resource usage and daily telemetry cap, costs with month-end estimate, page views, and packages), and link back into Mission Control.

## Decision

- **Execution**: run the digest as an **Azure Container Apps scheduled job** (`mission-control-digest`) in Mission Control's existing Container Apps environment, using the **same container image** as the web app invoked with `--digest`. This shares all source-reading code, runs even while the web app is scaled to zero, and stays up to date automatically when `.github/workflows/deploy.yml` deploys a new image.
- **Email delivery**: provision **Azure Communication Services Email** with an Azure-managed domain in `infra/terraform/digest.tf`. The job authenticates with the existing `mission-control-reader` user-assigned managed identity (`Communication and Email Service Owner` scoped solely to Mission Control's own Communication Services resource), avoiding SMTP passwords or third-party API keys.
- **Read-only boundary preserved**: `mission-control-reader` still holds **only read-only roles** on every project's resource group (`projects.tf`), and Mission Control still keeps no database of its own.

## Consequences

- Near-zero ongoing cost (Container Apps Job free grant + a few emails per month on ACS Email).
- No extra credentials to rotate for email sending; `az containerapp job start` triggers a manual run anytime.
- `Microsoft.Communication` must be registered once on the subscription before the first `terraform apply` (`docs/deploy.md`).
