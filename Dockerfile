# Stage 1: Build Angular 22 production SPA bundle
FROM node:22-alpine AS web-build
WORKDIR /src/clinicflow.client
COPY clinicflow.client/package*.json ./
RUN npm ci
COPY clinicflow.client/ ./
RUN npm run build

# Stage 2: Publish .NET 10 Backend (without triggering MSBuild SpaProxy)
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS server-build
WORKDIR /src
COPY ClinicFlow.Server/ClinicFlow.Server.csproj ./ClinicFlow.Server/
RUN dotnet restore ./ClinicFlow.Server/ClinicFlow.Server.csproj -p:BuildProjectReferences=false
COPY ClinicFlow.Server/ ./ClinicFlow.Server/
RUN dotnet publish ./ClinicFlow.Server/ClinicFlow.Server.csproj \
    -c Release \
    -o /app/publish \
    -p:BuildProjectReferences=false \
    -p:UseAppHost=false \
    --no-restore

# Stage 3: Minimal Non-Root ASP.NET Core Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
RUN apk add --no-cache icu-libs tzdata

WORKDIR /app
ENV PORT=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

COPY --from=server-build /app/publish ./
COPY --from=web-build /src/clinicflow.client/dist/clinicflow.client/browser ./wwwroot

RUN mkdir -p /app/wwwroot/uploads/doctor-avatars /app/App_Data/uploads/medical-reports \
    && chown -R app:app /app/wwwroot/uploads /app/App_Data

USER app
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD sh -c 'wget -qO- "http://127.0.0.1:${PORT:-8080}/api/health" || exit 1'

ENTRYPOINT ["dotnet", "ClinicFlow.Server.dll"]
