-- MealLens schema for SQL Server 2022. Safe to run more than once.
-- The API also creates these tables itself on first start, so this script is optional.
IF DB_ID(N'MealLens') IS NULL CREATE DATABASE MealLens;
GO
USE MealLens;
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Email        nvarchar(320) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    PasswordHash nvarchar(100) NOT NULL,
    Salt         nvarchar(50)  NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Sessions', N'U') IS NULL
CREATE TABLE dbo.Sessions (
    Id        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Sessions PRIMARY KEY,
    UserId    int NOT NULL CONSTRAINT FK_Sessions_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    TokenHash nvarchar(64) NOT NULL,
    Expires   datetime2 NOT NULL,
    INDEX IX_Sessions_TokenHash (TokenHash)
);
GO

IF OBJECT_ID(N'dbo.Meals', N'U') IS NULL
CREATE TABLE dbo.Meals (
    Id        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Meals PRIMARY KEY,
    UserId    int NOT NULL CONSTRAINT FK_Meals_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    [Date]    date NOT NULL,
    Name      nvarchar(200) NOT NULL,
    Calories  float NOT NULL DEFAULT 0, Protein float NOT NULL DEFAULT 0, Carbs float NOT NULL DEFAULT 0, Fat float NOT NULL DEFAULT 0,
    Fiber     float NOT NULL DEFAULT 0, Sodium  float NOT NULL DEFAULT 0, Iron  float NOT NULL DEFAULT 0, Calcium float NOT NULL DEFAULT 0,
    VitaminC  float NOT NULL DEFAULT 0, Potassium float NOT NULL DEFAULT 0,
    INDEX IX_Meals_User_Date (UserId, [Date])
);
GO

IF OBJECT_ID(N'dbo.Logs', N'U') IS NULL
CREATE TABLE dbo.Logs (          -- one value per day per kind: water (oz), weight (kg), rest (0/1)
    Id     int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Logs PRIMARY KEY,
    UserId int NOT NULL CONSTRAINT FK_Logs_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    [Date] date NOT NULL,
    Kind   nvarchar(50) NOT NULL,
    Value  float NOT NULL,
    CONSTRAINT UQ_Logs_User_Date_Kind UNIQUE (UserId, [Date], Kind)
);
GO

IF OBJECT_ID(N'dbo.Lifts', N'U') IS NULL
CREATE TABLE dbo.Lifts (         -- Weight is stored in pounds
    Id       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Lifts PRIMARY KEY,
    UserId   int NOT NULL CONSTRAINT FK_Lifts_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    [Date]   date NOT NULL,
    Split    nvarchar(20)  NOT NULL,
    Exercise nvarchar(200) NOT NULL,
    Weight   float NOT NULL,
    Sets     int NOT NULL,
    Reps     int NOT NULL,
    INDEX IX_Lifts_User_Date (UserId, [Date])
);
GO

IF OBJECT_ID(N'dbo.Supplements', N'U') IS NULL
CREATE TABLE dbo.Supplements (
    Id     int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Supplements PRIMARY KEY,
    UserId int NOT NULL CONSTRAINT FK_Supplements_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    [Date] date NOT NULL,
    Name   nvarchar(200) NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Routines', N'U') IS NULL
CREATE TABLE dbo.Routines (      -- saved exercises per split; Weight is in pounds
    Id       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Routines PRIMARY KEY,
    UserId   int NOT NULL CONSTRAINT FK_Routines_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    Split    nvarchar(50)  NOT NULL,
    Exercise nvarchar(200) NOT NULL,
    Weight   float NOT NULL,
    Sets     int NOT NULL,
    Reps     int NOT NULL,
    INDEX IX_Routines_User_Split (UserId, Split)
);
GO

IF OBJECT_ID(N'dbo.SavedFoods', N'U') IS NULL
CREATE TABLE dbo.SavedFoods (    -- "My foods": saved foods and drinks you can add with one tap
    Id     int IDENTITY(1,1) NOT NULL CONSTRAINT PK_SavedFoods PRIMARY KEY,
    UserId int NOT NULL CONSTRAINT FK_SavedFoods_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    Name   nvarchar(200) NOT NULL,
    Calories float NOT NULL DEFAULT 0, Protein float NOT NULL DEFAULT 0, Carbs float NOT NULL DEFAULT 0, Fat float NOT NULL DEFAULT 0,
    Fiber float NOT NULL DEFAULT 0, Sodium float NOT NULL DEFAULT 0, Iron float NOT NULL DEFAULT 0, Calcium float NOT NULL DEFAULT 0,
    VitaminC float NOT NULL DEFAULT 0, Potassium float NOT NULL DEFAULT 0,
    INDEX IX_SavedFoods_User (UserId)
);
GO

IF COL_LENGTH('dbo.Users', 'FirstName') IS NULL ALTER TABLE dbo.Users ADD FirstName nvarchar(60) NOT NULL CONSTRAINT DF_Users_FirstName DEFAULT '';
GO
IF COL_LENGTH('dbo.Users', 'LastName') IS NULL ALTER TABLE dbo.Users ADD LastName nvarchar(60) NOT NULL CONSTRAINT DF_Users_LastName DEFAULT '';
GO
IF OBJECT_ID(N'dbo.PasswordResets', N'U') IS NULL
CREATE TABLE dbo.PasswordResets (
    Id        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PasswordResets PRIMARY KEY,
    UserId    int NOT NULL CONSTRAINT FK_PasswordResets_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    TokenHash nvarchar(64) NOT NULL,
    Expires   datetime2 NOT NULL,
    Used      bit NOT NULL DEFAULT 0,
    INDEX IX_PasswordResets_Token (TokenHash)
);
GO
IF OBJECT_ID(N'dbo.Profiles', N'U') IS NULL
CREATE TABLE dbo.Profiles (      -- synced body metrics (JSON)
    Id     int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Profiles PRIMARY KEY,
    UserId int NOT NULL CONSTRAINT FK_Profiles_Users REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    Data   nvarchar(max) NOT NULL
);
GO

-- Handy checks (run after you have used the app):
-- SELECT u.Email, COUNT(m.Id) AS Meals FROM dbo.Users u LEFT JOIN dbo.Meals m ON m.UserId = u.Id GROUP BY u.Email;
-- SELECT TOP 20 * FROM dbo.Lifts ORDER BY [Date] DESC;
-- SELECT [Date], COUNT(*) AS Sets FROM dbo.Lifts GROUP BY [Date] ORDER BY [Date] DESC;
