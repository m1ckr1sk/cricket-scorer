FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./
COPY api/WebApi.csproj api/
RUN dotnet restore api/WebApi.csproj

COPY api/ api/
RUN dotnet publish api/WebApi.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

ENV ASPNETCORE_URLS=http://0.0.0.0:4000
EXPOSE 4000

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "WebApi.dll"]
