FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080
ENV HTTP_PORTS=8080

# Compiles the Tailwind utility classes used across the .razor files into a static
# wwwroot/css/tailwind.css *before* `dotnet publish` runs, since the dotnet SDK image below
# has no Node/npm and wwwroot content is globbed once at MSBuild evaluation time - a target
# hook inside the .csproj can't reliably inject a freshly generated file into that same
# evaluation. See StreamCircle.App.Web.csproj's TailwindBuild target for the local-dev path.
FROM node:20-alpine AS css-build
WORKDIR /src/StreamCircle.App.Web
COPY StreamCircle.App.Web/package.json StreamCircle.App.Web/package-lock.json ./
RUN npm ci
COPY StreamCircle.App.Web/ ./
RUN npm run build:css

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Packages.props Directory.Build.props ./
COPY StreamCircle.App.Web/StreamCircle.App.Web.csproj                   StreamCircle.App.Web/
COPY StreamCircle.App.Infrastructure/StreamCircle.App.Infrastructure.csproj StreamCircle.App.Infrastructure/
COPY StreamCircle.App.Domain/StreamCircle.App.Domain.csproj             StreamCircle.App.Domain/
COPY StreamCircle.App.Contracts/StreamCircle.App.Contracts.csproj       StreamCircle.App.Contracts/
COPY StreamCircle.App.ServiceDefaults/StreamCircle.App.ServiceDefaults.csproj StreamCircle.App.ServiceDefaults/

RUN dotnet restore StreamCircle.App.Web/StreamCircle.App.Web.csproj

COPY StreamCircle.App.Web/       StreamCircle.App.Web/
COPY StreamCircle.App.Infrastructure/ StreamCircle.App.Infrastructure/
COPY StreamCircle.App.Domain/    StreamCircle.App.Domain/
COPY StreamCircle.App.Contracts/ StreamCircle.App.Contracts/
COPY StreamCircle.App.ServiceDefaults/ StreamCircle.App.ServiceDefaults/
COPY --from=css-build /src/StreamCircle.App.Web/wwwroot/css/tailwind.css StreamCircle.App.Web/wwwroot/css/tailwind.css

# The commit this image is built from (the deploy workflow passes github.sha). It ends up in the assembly version
# (1.0.0+<commit>) and is reported as service.version by OpenTelemetry. Empty when built by hand.
ARG SOURCE_REVISION_ID=
RUN dotnet publish StreamCircle.App.Web/StreamCircle.App.Web.csproj \
    -c Release -o /app/publish --no-restore -p:SourceRevisionId=${SOURCE_REVISION_ID}

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/* && \
    groupadd --system --gid 1001 appgroup && \
    useradd  --system --uid 1001 --gid appgroup appuser && \
    mkdir -p /logs && chown appuser:appgroup /logs
USER appuser

ENTRYPOINT ["dotnet", "StreamCircle.App.Web.dll"]
