# Steg 1: bygg med hela SDK:n (stor, har kompilatorn)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Först bara projektfilen: restore cachas tills beroendena ändras
COPY Starter.Api/Starter.Api.csproj Starter.Api/
RUN dotnet restore Starter.Api/Starter.Api.csproj

# Sen resten av koden
COPY Starter.Api/ Starter.Api/
RUN dotnet publish Starter.Api/Starter.Api.csproj -c Release -o /app --no-restore

# Steg 2: kör med en liten runtime-image (ingen SDK, inget skal, ingen pakethanterare).
# "-extra" innehåller tidszoner (tzdata) och ICU. Utan dem kraschar appen på Europe/Stockholm.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Starter.Api.dll"]
