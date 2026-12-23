# Talabat local development

This application uses three web servers and a PostgreSQL database. Keep one terminal open for each web server and start each one only once.

| What | Address |
|---|---|
| React website | http://localhost:5173 |
| ASP.NET API | http://localhost:5151 |
| AI chat service | http://localhost:3002 |
| PostgreSQL (local setup) | localhost:3001 |

The website is opened at **http://localhost:5173**. The API and AI chat service provide data and login/chat features; they are not browser portals.

## Requirements

- .NET 10 SDK
- Node.js 20 or newer
- PostgreSQL
- A Gemini API key to use the AI Assistant

## First-time setup

### 1. Start PostgreSQL

Start your PostgreSQL service and make sure it accepts local connections. This setup uses port `3001`; if your PostgreSQL uses a different port, use that same port in both the API connection string and `DATABASE_URL` below.

### 2. Configure the ASP.NET API

Run these commands from the backend repository root:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=3001;Database=talabat;Username=postgres;Password=YOUR_POSTGRES_PASSWORD" --project .\Talabat.API\Talabat.API.csproj
dotnet user-secrets set "Jwt:Key" "REPLACE_WITH_A_RANDOM_SECRET_AT_LEAST_32_CHARACTERS_LONG" --project .\Talabat.API\Talabat.API.csproj
```

Replace the placeholders with your local PostgreSQL password and a private random JWT key. These values are stored outside the repository; do not put real passwords or keys in source files.

For a **new, empty database only**, apply the ASP.NET database migrations:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef database update --project .\Talabat.API\Talabat.API.csproj
```

Skip the tool-install command if `dotnet ef` is already installed. Do not run `database update` against an existing database until its `__EFMigrationsHistory` has been checked; migration IDs may differ from earlier project versions.

### 3. Configure the AI chat service

From the backend repository root, create `.env` only if you do not already have one:

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
```

Open `.env` and set:

- `DATABASE_URL` to the same local `talabat` database and PostgreSQL port.
- `GEMINI_API_KEY` to your Gemini API key.
- `API_BASE_URL` to `http://localhost:5151` (the default).
- `PORT` to `3002` (the default).

Keep `.env` private and never commit it. The example database URL uses port `3001`; URL-encode special characters in the database password.

Install the chat-service packages once:

```powershell
npm install
```

Apply the AI chat tables once (or after adding chat-service migrations):

```powershell
npm run migrate
```

## Start the project

Start each server in its own terminal. Leave the terminals open while using the app.

### Terminal 1: ASP.NET API

From the backend repository root:

```powershell
dotnet run --project .\Talabat.API\Talabat.API.csproj --launch-profile http
```

The API listens on `http://localhost:5151`.

### Terminal 2: AI chat service

From the backend repository root:

```powershell
npm start
```

The chat service listens on `http://localhost:3002`.

### Terminal 3: React website

Change to the frontend repository directory, then run:

```powershell
npm install
npm run dev -- --host 127.0.0.1 --port 5173 --strictPort
```

Open **http://localhost:5173** in your browser. If a Vite server is already running on that port, use it instead of starting another one.

## Quick checks

- API documentation: http://localhost:5151/openapi/v1.json
- AI chat health: http://localhost:3002/health
- Website: http://localhost:5173

The chat-service tests can be run from the backend repository root with:

```powershell
npm test
```
