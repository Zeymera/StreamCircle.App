FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
ENV HTTP_PORTS=8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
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

RUN dotnet publish StreamCircle.App.Web/StreamCircle.App.Web.csproj \
    -c Release -o /app/publish --no-restore

# blazor.web.js is not auto-published on Linux in .NET 10 — find it in the
# SDK/NuGet cache and copy it explicitly so UseStaticFiles can serve it.
RUN mkdir -p /app/publish/wwwroot/_framework && \
    SRC=$(find /root/.nuget /usr/share/dotnet -name "blazor.web.js" \
          -not -name "*.br" -not -name "*.gz" 2>/dev/null | head -1) && \
    if [ -n "$SRC" ]; then \
        cp "$SRC" /app/publish/wwwroot/_framework/blazor.web.js && \
        echo "blazor.web.js copied from: $SRC"; \
    else \
        echo "ERROR: blazor.web.js not found in SDK" && exit 1; \
    fi

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

RUN groupadd --system --gid 1001 appgroup && \
    useradd  --system --uid 1001 --gid appgroup appuser
USER appuser

ENTRYPOINT ["dotnet", "StreamCircle.App.Web.dll"]
