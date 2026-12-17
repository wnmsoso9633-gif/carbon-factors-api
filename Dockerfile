# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY CarbonFactors.sln ./
COPY src/CarbonFactors.Core/CarbonFactors.Core.csproj src/CarbonFactors.Core/
COPY src/CarbonFactors.Api/CarbonFactors.Api.csproj src/CarbonFactors.Api/
COPY tests/CarbonFactors.Tests/CarbonFactors.Tests.csproj tests/CarbonFactors.Tests/
RUN dotnet restore
COPY . .
RUN dotnet test --no-restore -c Release \
 && dotnet publish src/CarbonFactors.Api -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "CarbonFactors.Api.dll"]
