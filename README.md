# MealLens
Snap a meal or nutrition label, adjust the portion and log it, then track weekly trends,
key nutrients and supplements. Angular 19, ASP.NET Core 9, SQLite, .NET MAUI (iOS).

## Run (three terminals, from this folder)
1. `cd MealLens.Api && dotnet run` (API, port 5080)
2. `cd web && npm install && npm start` (web, http://localhost:4300)
3. `cd MealLens.Mobile && dotnet build -t:Run -f net9.0-ios` (iOS simulator)

The mobile app is a native MAUI shell around the web UI, so keep 1 and 2 running.
Demo data is returned until you set an AI key and a vision-capable model:

    cd MealLens.Api
    dotnet user-secrets init
    dotnet user-secrets set OpenAI:Key sk-...
    dotnet user-secrets set OpenAI:Model <model name>

## Not built yet
Accounts, barcode scanning, native mobile screens, tests, CI, deployment.
