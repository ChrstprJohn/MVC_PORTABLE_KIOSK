# Portable Kiosk MVC

An ASP.NET Core MVC (.NET 10) self-service food ordering kiosk system featuring a customer ordering kiosk, public order status board, Point of Sale (POS) register, Kitchen Display System (KDS), and Admin management portal, backed by SQL Server stored procedures.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server (LocalDB, SQL Server Express, Developer Edition, or Docker SQL Server)
- `sqlcmd` (for running the database setup script)

## Database Setup

The application uses the `portable_kiosk_mvc_db` database. The provided setup script creates the schema, installs all stored procedures, and seeds the product catalog.

From the repository root, run:

```powershell
.\PortableKioksMVC\Database\Setup-Database.ps1 -Server '(localdb)\MSSQLLocalDB'
```

If using SQL Server authentication instead of LocalDB, pass `-SqlLogin <login>` (and set `$env:SQLCMDPASSWORD` in your PowerShell session). Add `-TrustServerCertificate` if connecting to a local SQL Server instance with a self-signed certificate.

### Configure the Connection String

By default, `PortableKioksMVC/appsettings.json` connects to `(localdb)\MSSQLLocalDB`. To use a different SQL Server instance, set the connection string via .NET User Secrets or an environment variable:

```powershell
dotnet user-secrets --project .\PortableKioksMVC set "ConnectionStrings:PortableKioskMvc" "Server=127.0.0.1,1433;Database=portable_kiosk_mvc_db;User Id=sa;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
```

*(Alternatively, set the `ConnectionStrings__PortableKioskMvc` environment variable.)*

### Create the First Administrator Account

No default staff accounts are seeded. After setting up the database and connection string, run the following once to create an Admin account:

```powershell
$env:BootstrapAdmin__FirstName = Read-Host 'First name'
$env:BootstrapAdmin__LastName = Read-Host 'Last name'
$env:BootstrapAdmin__Email = Read-Host 'Email address'
$env:BootstrapAdmin__Password = Read-Host 'Password' -MaskInput
try {
    dotnet run --project .\PortableKioksMVC --launch-profile http -- --create-admin
} finally {
    Remove-Item Env:BootstrapAdmin__Password
}
```

## How to Start the App

From the repository root:

```powershell
dotnet restore .\PortableKioksMVC
dotnet run --project .\PortableKioksMVC
```

Or specify a custom URL directly:

```powershell
dotnet run --project .\PortableKioksMVC --no-launch-profile --urls http://127.0.0.1:53219
```

Press `Ctrl+C` to stop the server.

## Key Routes & Workspaces

- **`/`** — Customer self-service ordering kiosk
- **`/Status`** — Public live order status board
- **`/Account/Login`** — Staff login and workspace picker:
  - **POS Register** — Process cash/cashless orders and print receipts
  - **Kitchen Display** — Track and update active order preparation status
  - **Admin Portal** — Manage products, categories, catalog configuration, orders, sales analytics, staff accounts, and the kiosk website QR code

## Project Structure

- `PortableKioksMVC/Controllers/` — MVC controllers for Kiosk, Status, POS, Kitchen, Account, and Admin
- `PortableKioksMVC/Core/` — Domain models, business services, and SQL Server repositories
- `PortableKioksMVC/Database/` — SQL schema, stored procedures, catalog seed, and `Setup-Database.ps1`
- `PortableKioksMVC/Models/` — View models and admin models
- `PortableKioksMVC/Services/` — Order history, receipt formatting, and product image storage services
- `PortableKioksMVC/Views/` — Razor views for all customer and staff workspaces
- `PortableKioksMVC/wwwroot/` — Static assets, stylesheets, images, and client-side scripts
- `tests/` — Verification and integration test scripts
