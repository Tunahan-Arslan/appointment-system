# appointment-system

Appointment booking system for service businesses (beauty salons, clinics, ...), built with
ASP.NET Core (.NET 10), Entity Framework Core, SQL Server and React.

> Work in progress. See [docs/progress.md](docs/progress.md) for the current stage and
> [docs/architecture.md](docs/architecture.md) for the design.

## Prerequisites

| Tool | Version |
|---|---|
| .NET SDK | 10.0 |
| SQL Server | 2022 (Developer / Express), or any reachable instance |
| Node.js | see [.nvmrc](.nvmrc) (frontend, later stage) |

## Local setup

Run all commands from the repository root.

### 1. Restore tools

```powershell
dotnet tool restore
```

Installs the pinned `dotnet-ef` version from [dotnet-tools.json](dotnet-tools.json).

### 2. Configure secrets

Settings that differ per machine or are secret are **not** in the repository. In development they are
stored with [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), in your user
profile (`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`), outside the repository.

| Key | Required | Example / rule |
|---|---|---|
| `ConnectionStrings:AppointmentSystem` | yes | see below |
| `Jwt:SigningKey` | yes | random, at least 32 characters |
| `SeedAdmin:Email` | no | first admin account, created at startup if no admin exists |
| `SeedAdmin:Password` | no | at least 8 characters |

```powershell
dotnet user-secrets set "ConnectionStrings:AppointmentSystem" "Server=.;Database=AppointmentSystem;Trusted_Connection=True;TrustServerCertificate=True" --project src/AppointmentSystem.Api
```

`Server=.` is the local default SQL Server instance with Windows authentication. Use `Server=.\SQLEXPRESS`
for SQL Server Express.

Generate and store a random signing key without printing it:

```powershell
$bytes = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project src/AppointmentSystem.Api
```

```powershell
dotnet user-secrets set "SeedAdmin:Email" "<admin-email>" --project src/AppointmentSystem.Api
```

```powershell
dotnet user-secrets set "SeedAdmin:Password" "<admin-password>" --project src/AppointmentSystem.Api
```

Check which keys are set (this also prints the values, so do not share the output):

```powershell
dotnet user-secrets list --project src/AppointmentSystem.Api
```

### 3. Create the database

```powershell
dotnet tool run dotnet-ef database update --project src/AppointmentSystem.Api
```

### 4. Run the API

```powershell
dotnet run --project src/AppointmentSystem.Api --launch-profile http
```

Open <http://localhost:5236/swagger>. The admin account is created on the first start after
`SeedAdmin:*` is set.

### 5. Run the web app

Requires Node.js (version in `.nvmrc`; with nvm: `nvm use`). Keep the API from step 4 running, then in a
second terminal:

```powershell
cd web
npm install
npm run dev
```

Open <http://localhost:5173>. The Vite dev server forwards every `/api/...` request to the API at
`http://localhost:5236`, so the browser sees a single origin and no CORS setup is needed. If the API runs
on another address, start Vite with `$env:API_URL = "http://localhost:<port>"; npm run dev`.

To try the customer flow you need at least one service and one staff member with working hours; create
them in Swagger as admin (see [docs/progress.md](docs/progress.md), stage 4).

Other commands in `web/`: `npm run build` (type check + production build), `npm run lint`.

### 6. Run the tests

```powershell
dotnet test
```

Integration tests create a temporary database `AppointmentSystem_Tests_<guid>` on the local default
instance (`.`) with Windows authentication and drop it afterwards. To use another server, set the
`TEST_SQLSERVER` environment variable to a connection string without a database name.

## Troubleshooting

**`Connection string 'AppointmentSystem' is missing` or `Jwt:SigningKey is missing`**

- User-secrets are only loaded when the environment is `Development`. The `http`/`https` launch profiles
  and Visual Studio set it; a plain `dotnet bin/.../AppointmentSystem.Api.dll` does not.
- Secrets belong to your Windows user and to the project's `UserSecretsId` (in
  `src/AppointmentSystem.Api/AppointmentSystem.Api.csproj`). A different Windows account, another machine,
  or a tool running in an isolated environment does not see them. Set them again in your own shell.
- Run `dotnet user-secrets list --project src/AppointmentSystem.Api` to check what is stored.

**The web app shows "Sunucuya ulaşılamadı"**: the API is not running or not on port 5236 (the Vite
proxy then answers 502). Start the API (step 4) or set `API_URL`.

**Cannot connect to SQL Server**: check that the SQL Server service is running and that the
server name in the connection string matches your instance (`.` or `.\SQLEXPRESS`).

## Documentation

- [Architecture](docs/architecture.md)
- [Database](docs/database.md)
- [API endpoints](docs/api.md)
- [Decision log](docs/decisions.md)
- [Progress](docs/progress.md)
