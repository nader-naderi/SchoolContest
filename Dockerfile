FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY School.csproj packages.lock.json ./
RUN dotnet restore School.csproj --locked-mode
COPY . .
RUN dotnet publish School.csproj -c Release --no-restore -o /out /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080 ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet","School.dll"]
