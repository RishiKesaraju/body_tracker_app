FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY MealLens.Api/MealLens.Api.csproj MealLens.Api/
RUN dotnet restore MealLens.Api/MealLens.Api.csproj
COPY MealLens.Api MealLens.Api
RUN dotnet publish MealLens.Api -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "MealLens.Api.dll"]
