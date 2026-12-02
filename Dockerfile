# Mission Control in one image: the page built with Vite, served by the ASP.NET Core server. Built
# and pushed to GitHub Container Registry by .github/workflows/deploy.yml, and run on Azure Container
# Apps (docs/deploy.md). Build it locally with: docker build -t mission-control .

FROM node:25-bookworm-slim AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS server
WORKDIR /src
# Project files first, so a change to the code alone doesn't restore the packages again.
COPY global.json projects.json ./
COPY server/Directory.Build.props server/
COPY server/src/MissionControl.Server/MissionControl.Server.csproj server/src/MissionControl.Server/
RUN dotnet restore server/src/MissionControl.Server
COPY server/src/MissionControl.Server/ server/src/MissionControl.Server/
RUN dotnet publish server/src/MissionControl.Server -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
LABEL org.opencontainers.image.source=https://github.com/phillipbritain/mission-control
WORKDIR /app
COPY --from=server /app ./
COPY --from=web /src/web/dist ./wwwroot/
# The image's own non-root user; the app listens on its default port, 8080.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MissionControl.Server.dll"]
