# Build context: the repository root (docker compose: context ., dockerfile src/Punchcard.Api/Dockerfile).
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json nuget.config Directory.Packages.props ./
COPY src/Punchcard.Api/Punchcard.Api.csproj src/Punchcard.Api/
COPY src/Punchcard.ServiceDefaults/Punchcard.ServiceDefaults.csproj src/Punchcard.ServiceDefaults/
RUN dotnet restore src/Punchcard.Api/Punchcard.Api.csproj
COPY src/Punchcard.ServiceDefaults/ src/Punchcard.ServiceDefaults/
COPY src/Punchcard.Api/ src/Punchcard.Api/
RUN dotnet publish src/Punchcard.Api/Punchcard.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Punchcard.Api.dll"]
