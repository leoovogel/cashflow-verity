FROM mcr.microsoft.com/dotnet/sdk:10.0.400 AS build
WORKDIR /source

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/Transactions.Domain/Transactions.Domain.csproj src/Transactions.Domain/
COPY src/Transactions.Application/Transactions.Application.csproj src/Transactions.Application/
COPY src/Transactions.Infrastructure/Transactions.Infrastructure.csproj src/Transactions.Infrastructure/
COPY src/Transactions.Api/Transactions.Api.csproj src/Transactions.Api/
RUN dotnet restore src/Transactions.Api/Transactions.Api.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Transactions.Domain/ src/Transactions.Domain/
COPY src/Transactions.Application/ src/Transactions.Application/
COPY src/Transactions.Infrastructure/ src/Transactions.Infrastructure/
COPY src/Transactions.Api/ src/Transactions.Api/
RUN dotnet publish src/Transactions.Api/Transactions.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.11 AS runtime
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app .

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "Transactions.Api.dll"]
