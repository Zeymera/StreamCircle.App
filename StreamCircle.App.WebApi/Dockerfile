FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080
ENV HTTP_PORTS=8080

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy project files first for layer caching
COPY Directory.Packages.props Directory.Build.props ./
COPY StreamCircle.App.WebApi/StreamCircle.App.WebApi.csproj             StreamCircle.App.WebApi/
COPY StreamCircle.App.Infrastructure/StreamCircle.App.Infrastructure.csproj StreamCircle.App.Infrastructure/
COPY StreamCircle.App.Domain/StreamCircle.App.Domain.csproj             StreamCircle.App.Domain/
COPY StreamCircle.App.Contracts/StreamCircle.App.Contracts.csproj       StreamCircle.App.Contracts/
COPY StreamCircle.App.ServiceDefaults/StreamCircle.App.ServiceDefaults.csproj StreamCircle.App.ServiceDefaults/

RUN dotnet restore StreamCircle.App.WebApi/StreamCircle.App.WebApi.csproj

COPY StreamCircle.App.WebApi/       StreamCircle.App.WebApi/
COPY StreamCircle.App.Infrastructure/ StreamCircle.App.Infrastructure/
COPY StreamCircle.App.Domain/       StreamCircle.App.Domain/
COPY StreamCircle.App.Contracts/    StreamCircle.App.Contracts/
COPY StreamCircle.App.ServiceDefaults/ StreamCircle.App.ServiceDefaults/

# The commit this image is built from (the deploy workflow passes github.sha). It ends up in the assembly version
# (1.0.0+<commit>) and is reported as service.version by OpenTelemetry. Empty when built by hand.
ARG SOURCE_REVISION_ID=
RUN dotnet publish StreamCircle.App.WebApi/StreamCircle.App.WebApi.csproj \
    -c Release -o /app/publish --no-restore -p:SourceRevisionId=${SOURCE_REVISION_ID}

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

RUN apt-get update && \
    apt-get install -y --no-install-recommends curl libheif1 libfontconfig1 ffmpeg && \
    rm -rf /var/lib/apt/lists/* && \
    groupadd --system --gid 1001 appgroup && \
    useradd  --system --uid 1001 --gid appgroup appuser && \
    mkdir -p /logs && chown appuser:appgroup /logs
USER appuser

ENTRYPOINT ["dotnet", "StreamCircle.App.WebApi.dll"]
