FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /source
COPY global.json Directory.Build.props NuGet.config ./
COPY src/NewWorld.Api/NewWorld.Api.csproj src/NewWorld.Api/packages.lock.json src/NewWorld.Api/
RUN dotnet restore src/NewWorld.Api/NewWorld.Api.csproj --locked-mode
COPY src/NewWorld.Api/ src/NewWorld.Api/
RUN dotnet publish src/NewWorld.Api/NewWorld.Api.csproj --no-restore -c Release -o /published -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /var/lib/newworld-demo && chown "$APP_UID" /var/lib/newworld-demo && chmod 700 /var/lib/newworld-demo
WORKDIR /app
COPY --from=build /published/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "NewWorld.Api.dll"]
