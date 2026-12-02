# Glossary

Mission Control's terms. Use them in code, comments, docs and on screen.

- **Project**: one personal project Mission Control shows, such as ScoreMap, listed once in `projects.json`. Each has a GitHub repository, a live site and Azure resources (a resource group, a Container App and an Application Insights resource).
- **Source**: a service Mission Control reads a project's data from: Application Insights (with its Log Analytics workspace), Azure Monitor, Azure Cost Management or GitHub. Mission Control only reads sources (ADR-0001).
- **Status page**: a project's page in Mission Control: whether its site is up and its current revision, its page views and viewer heat map, its resource usage and costs, its recent crashes and exceptions, its logs, and its packages.
- **Alert**: a warning a source sends by itself, such as an Azure Monitor alert rule or a Dependabot security alert, whether or not Mission Control is running. An alert may link into Mission Control; Mission Control raises none of its own.
- **Digest**: a weekly email summary of every project's status, crashes, resource usage, costs, page views and packages, sent by a scheduled Container Apps job whether or not Mission Control is awake.
