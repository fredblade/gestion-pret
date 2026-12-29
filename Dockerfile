# API image
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/GestionPret.Domain/*.csproj src/GestionPret.Domain/
COPY src/GestionPret.Infrastructure/*.csproj src/GestionPret.Infrastructure/
COPY src/GestionPret.Api/*.csproj src/GestionPret.Api/
RUN dotnet restore src/GestionPret.Api
COPY src/ src/
RUN dotnet publish src/GestionPret.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "GestionPret.Api.dll"]
