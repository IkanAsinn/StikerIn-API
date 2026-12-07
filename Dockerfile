# syntax=docker/dockerfile:1

# Built by .github/workflows/build-deploy.yml and pushed to GHCR. Dokploy only
# pulls the image; it never builds it.

# The build stage follows the runner's architecture: `dotnet publish` emits
# framework-dependent IL, so it is architecture-neutral and never needs
# emulation even when the target platform differs.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until the project file changes.
COPY StikerinApi/StikerinApi.csproj StikerinApi/
RUN dotnet restore StikerinApi/StikerinApi.csproj

COPY . .
RUN dotnet publish StikerinApi/StikerinApi.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Stamped by the workflow so the running image can be traced back to the commit
# that produced it. OTEL_RESOURCE_ATTRIBUTES is read by OpenTelemetry automatically,
# so every trace, metric and log carries service.version = <commit>.
ARG GIT_COMMIT=unknown
ENV GIT_COMMIT=$GIT_COMMIT
ENV OTEL_RESOURCE_ATTRIBUTES=service.version=$GIT_COMMIT

COPY --from=build /app/publish .

# Dokploy routes traffic to the port the container listens on. Set explicitly
# so it isn't left to image defaults.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# The official aspnet image runs as the non-root "app" user (UID 1654).
USER $APP_UID

ENTRYPOINT ["dotnet", "StikerinApi.dll"]
