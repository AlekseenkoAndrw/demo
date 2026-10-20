FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Erir.Mock.Api/Erir.Mock.Api.csproj Erir.Mock.Api/packages.lock.json ./Erir.Mock.Api/
RUN dotnet restore Erir.Mock.Api/Erir.Mock.Api.csproj --locked-mode
COPY Erir.Mock.Api/ ./Erir.Mock.Api/
RUN dotnet publish Erir.Mock.Api/Erir.Mock.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Erir.Mock.Api.dll"]
