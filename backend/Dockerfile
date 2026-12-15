# Build dari folder backend/:  docker build -t wedding-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY WeddingApi/WeddingApi.csproj WeddingApi/
RUN dotnet restore WeddingApi/WeddingApi.csproj
COPY WeddingApi/ WeddingApi/
RUN dotnet publish WeddingApi/WeddingApi.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "WeddingApi.dll"]
