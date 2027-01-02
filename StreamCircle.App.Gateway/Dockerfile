FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8443

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Packages.props Directory.Build.props ./
COPY StreamCircle.App.Gateway/StreamCircle.App.Gateway.csproj             StreamCircle.App.Gateway/
COPY StreamCircle.App.ServiceDefaults/StreamCircle.App.ServiceDefaults.csproj StreamCircle.App.ServiceDefaults/

RUN dotnet restore StreamCircle.App.Gateway/StreamCircle.App.Gateway.csproj

COPY StreamCircle.App.Gateway/       StreamCircle.App.Gateway/
COPY StreamCircle.App.ServiceDefaults/ StreamCircle.App.ServiceDefaults/

# The commit this image is built from (the deploy workflow passes github.sha). It ends up in the assembly version
# (1.0.0+<commit>) and is reported as service.version by OpenTelemetry. Empty when built by hand.
ARG SOURCE_REVISION_ID=
RUN dotnet publish StreamCircle.App.Gateway/StreamCircle.App.Gateway.csproj \
    -c Release -o /app/publish --no-restore -p:SourceRevisionId=${SOURCE_REVISION_ID}

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/* && \
groupadd --system --gid 1001 appgroup && \
    useradd  --system --uid 1001 --gid appgroup appuser && \
    mkdir -p /logs && chown appuser:appgroup /logs
# Non-root user — cert files at /etc/ssl/cloudflare must be readable by GID 1001
# On the host: chown root:1001 /etc/ssl/cloudflare/*.pem /etc/ssl/cloudflare/*.key
#              chmod 640 /etc/ssl/cloudflare/*.pem /etc/ssl/cloudflare/*.key
#RUN groupadd --system --gid 1001 appgroup && \
    #useradd  --system --uid 1001 --gid appgroup appuser && \
    #mkdir -p /logs && chown appuser:appgroup /logs

USER appuser

ENTRYPOINT ["dotnet", "StreamCircle.App.Gateway.dll"]
