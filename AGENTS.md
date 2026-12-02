# Mission Control

A private dashboard, the single place to see every personal project. Setup, the code's layout and the test commands are in `README.md`; domain terms are in `GLOSSARY.md`, and key decisions in `docs/adr/`.

## Working

- **A small change** is built directly on one branch with one PR.
- **After each edit**, run the type check, lint and tests for the part you changed (README's "Test").
- **Use the glossary's terms** in code, comments, docs and on screen, and **American spelling** (color, behavior, center); names and outside data keep theirs.
- **Read-only**: Mission Control only reads its sources and keeps nothing of its own (ADR-0001). A feature that would write to a source, or store data, needs a new decision first.

## Pull requests

- **Branch from `origin/main`**, named for its issue when it has one.
- **`main` changes only through a pull request**, squash-merged once the checks (`web`, `server` and `attribution`) pass. The user merges every pull request.
- **No AI credit**: no commit authored or committed as an AI tool, and no `Co-Authored-By` trailer naming one, in commits or the PR's title and description. The `attribution` check fails the PR otherwise.
- **Working an issue**, move its card on the ScoreMap project board (GitHub Project 1 for `phillipbritain`): to **In progress** when starting, and to **In review** when opening its pull request. The commands are in ScoreMap's `docs/agents/issue-tracker.md`.

## Docs

- **Deploying, Terraform, the sign-in and its secrets**: `docs/deploy.md`.
