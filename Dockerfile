# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first to improve Docker layer caching
COPY backend/src/SonicMemoryMaps.Domain/SonicMemoryMaps.Domain.csproj backend/src/SonicMemoryMaps.Domain/
COPY backend/src/SonicMemoryMaps.Application/SonicMemoryMaps.Application.csproj backend/src/SonicMemoryMaps.Application/
COPY backend/src/SonicMemoryMaps.Infrastructure/SonicMemoryMaps.Infrastructure.csproj backend/src/SonicMemoryMaps.Infrastructure/
COPY backend/src/SonicMemoryMaps.API/SonicMemoryMaps.API.csproj backend/src/SonicMemoryMaps.API/

# Restore API and its project dependencies
RUN dotnet restore backend/src/SonicMemoryMaps.API/SonicMemoryMaps.API.csproj

# Copy source and publish
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/SonicMemoryMaps.API/SonicMemoryMaps.API.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

USER $APP_UID

EXPOSE 10000

# Render provides PORT; use 10000 as the local/default fallback.
ENTRYPOINT ["sh", "-c", "exec dotnet SonicMemoryMaps.API.dll --urls http://0.0.0.0:${PORT:-10000}"]
