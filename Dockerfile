# syntax=docker/dockerfile:1.7
# Single image: the React SPA is built first and embedded in the ASP.NET Core API's wwwroot,
# so the whole app is served from one origin (one Render service, no CORS, same-site cookies).

# ---------- 1. Frontend build ----------
FROM node:24-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

# ---------- 2. Backend build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first (cached layer) using only project and build-configuration files.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/GhmaasBaladi.Domain/GhmaasBaladi.Domain.csproj src/GhmaasBaladi.Domain/
COPY src/GhmaasBaladi.Application/GhmaasBaladi.Application.csproj src/GhmaasBaladi.Application/
COPY src/GhmaasBaladi.Infrastructure/GhmaasBaladi.Infrastructure.csproj src/GhmaasBaladi.Infrastructure/
COPY src/GhmaasBaladi.Api/GhmaasBaladi.Api.csproj src/GhmaasBaladi.Api/
RUN dotnet restore src/GhmaasBaladi.Api/GhmaasBaladi.Api.csproj
COPY src/ src/
# Embed the SPA before publishing so static assets are fingerprinted and pre-compressed.
COPY --from=web /web/dist/ src/GhmaasBaladi.Api/wwwroot/
RUN dotnet publish src/GhmaasBaladi.Api/GhmaasBaladi.Api.csproj -c Release -o /app --no-restore

# ---------- 3. Runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
# Render routes traffic to port 10000 by default.
ENV ASPNETCORE_HTTP_PORTS=10000 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    TZ=UTC
EXPOSE 10000
COPY --from=build /app ./
# Writable folder for locally stored audio (used until object storage is configured).
RUN mkdir -p /app/data/media && chown -R $APP_UID /app/data
USER $APP_UID
ENTRYPOINT ["dotnet", "GhmaasBaladi.Api.dll"]
