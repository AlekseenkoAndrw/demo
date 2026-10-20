FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY OrdDemo.Api/OrdDemo.Api.csproj OrdDemo.Api/packages.lock.json ./OrdDemo.Api/

RUN dotnet restore OrdDemo.Api/OrdDemo.Api.csproj --locked-mode

COPY OrdDemo.Api/ ./OrdDemo.Api/

RUN dotnet publish OrdDemo.Api/OrdDemo.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "OrdDemo.Api.dll"]
