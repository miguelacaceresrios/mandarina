FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Mandarina.Core/Mandarina.Core.csproj src/Mandarina.Core/
COPY src/Mandarina.Web/Mandarina.Web.csproj src/Mandarina.Web/
RUN dotnet restore src/Mandarina.Web
COPY src src
RUN dotnet publish src/Mandarina.Web -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN mkdir /keys && chown $APP_UID /keys
COPY --from=build /app .
ENV DataProtection__KeysPath=/keys
VOLUME /keys
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Mandarina.Web.dll"]
