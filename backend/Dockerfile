FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/VoltechStore.Api/*.csproj src/VoltechStore.Api/
COPY src/VoltechStore.Application/*.csproj src/VoltechStore.Application/
COPY src/VoltechStore.Domain/*.csproj src/VoltechStore.Domain/
COPY src/VoltechStore.Infrastructure/*.csproj src/VoltechStore.Infrastructure/
RUN dotnet restore src/VoltechStore.Api/VoltechStore.Api.csproj
COPY src/ src/
RUN dotnet publish src/VoltechStore.Api/VoltechStore.Api.csproj -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "VoltechStore.Api.dll"]
