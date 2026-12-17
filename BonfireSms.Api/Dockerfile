FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY BonfireSms.Core/BonfireSms.Core.csproj BonfireSms.Core/
COPY BonfireSms.Api/BonfireSms.Api.csproj BonfireSms.Api/
RUN dotnet restore BonfireSms.Api/BonfireSms.Api.csproj

COPY BonfireSms.Core/ BonfireSms.Core/
COPY BonfireSms.Api/ BonfireSms.Api/
RUN dotnet publish BonfireSms.Api/BonfireSms.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BonfireSms.Api.dll"]
