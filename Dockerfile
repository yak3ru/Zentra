FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Zentra.Web/Zentra.Web.csproj Zentra.Web/
RUN dotnet restore Zentra.Web/Zentra.Web.csproj

COPY . .

RUN dotnet publish Zentra.Web/Zentra.Web.csproj \
    -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://0.0.0.0:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "Zentra.Web.dll"]