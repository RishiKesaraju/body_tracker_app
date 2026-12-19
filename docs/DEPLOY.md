# Deploying MealLens

Web app on Vercel, API on Azure App Service, database on Azure SQL. Do the steps in order.

## 1. GitHub
Create a private repo and push this folder. Never commit API keys. `.env` and `appsettings.Production.json` are ignored.

## 2. Database (Azure SQL)
1. Azure portal > Create a resource > SQL Database. Click "Apply offer" for the free offer. Create a new server with SQL authentication and remember the admin login and password.
2. Name the database `MealLens`. Under Networking, allow Azure services and add your current IP.
3. Connect to the `MealLens` database (VS Code SQL extension works) and run `db/schema.azure.sql`.
   Azure SQL can't switch databases with USE, so this is the same script without the CREATE DATABASE lines.
4. Disconnect your tools when done. Open connections keep the free database awake and use up its free seconds.

## 3. API (Azure App Service)
1. Create a Web App: Publish "Code", Runtime stack ".NET 9", Linux.
2. Settings > Environment variables, add:
   - `SqlServer` = `Server=tcp:YOUR-SERVER.database.windows.net,1433;Database=MealLens;User ID=ADMIN;Password=PASSWORD;Encrypt=True;`
   - `OpenAI__Key` = your AI key
   - `OpenAI__Model` = your model name (and `OpenAI__Url` if you use a provider other than Gemini or OpenAI)
3. Overview > Get publish profile. In GitHub: Settings > Secrets > Actions, add `AZURE_WEBAPP_PUBLISH_PROFILE` (paste the file) and, under Variables, `AZURE_WEBAPP_NAME`.
4. Push to `main` (or run the "Deploy API" workflow). If it says authentication failed, enable "SCM basic authentication" under Configuration > General settings.
5. Check `https://YOUR-API.azurewebsites.net/api/gymdays`. A 401 response means the API is alive.

## 4. Web app (Vercel)
1. In `web/vercel.json` replace `YOUR-API` with your App Service name and commit.
2. Vercel > Add New Project > import the repo, set Root Directory to `web`, deploy.
3. Open the site and create an account.

## 5. iPhone app
1. In `MealLens.Mobile/Api.cs`, replace `YOUR-API` in the release branch.
2. Join the Apple Developer Program, create an app ID and provisioning profile, then build a signed Release `.ipa` and upload it for TestFlight.
3. Test with TestFlight before submitting to App Review.

## Before real users
- Change every dev password (`MealLens_Dev#2026`) and keep it out of the repo.
- Write a privacy policy and host it at a public URL (App Store requires it).
- Set Azure budget alerts and AI provider spending limits.
- Add password reset and email verification.
