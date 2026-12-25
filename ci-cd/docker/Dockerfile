FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/SmartPocket.Web/SmartPocket.Web.csproj src/SmartPocket.Web/
RUN dotnet restore src/SmartPocket.Web/SmartPocket.Web.csproj
COPY src/SmartPocket.Web/ src/SmartPocket.Web/
RUN dotnet publish src/SmartPocket.Web/SmartPocket.Web.csproj -c Release -o /out --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out/ .
RUN mkdir -p /data && chown app:app /data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "SmartPocket.Web.dll"]
