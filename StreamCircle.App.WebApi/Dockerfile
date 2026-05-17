FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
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

RUN dotnet publish StreamCircle.App.WebApi/StreamCircle.App.WebApi.csproj \
    -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

# Non-root user for security
RUN addgroup --system --gid 1001 appgroup && \
    adduser  --system --uid 1001 --ingroup appgroup appuser
USER appuser

ENTRYPOINT ["dotnet", "StreamCircle.App.WebApi.dll"]
