FROM mcr.microsoft.com/dotnet/sdk:10.0.400 AS build
WORKDIR /source

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/Consolidation.Application/Consolidation.Application.csproj src/Consolidation.Application/
COPY src/Consolidation.Infrastructure/Consolidation.Infrastructure.csproj src/Consolidation.Infrastructure/
COPY src/Consolidation.Api/Consolidation.Api.csproj src/Consolidation.Api/
RUN dotnet restore src/Consolidation.Api/Consolidation.Api.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Consolidation.Application/ src/Consolidation.Application/
COPY src/Consolidation.Infrastructure/ src/Consolidation.Infrastructure/
COPY src/Consolidation.Api/ src/Consolidation.Api/
RUN dotnet publish src/Consolidation.Api/Consolidation.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.11 AS runtime
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app .

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "Consolidation.Api.dll"]
