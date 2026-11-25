# Portable Kiosk MVC

ASP.NET Core MVC port of the Portable Kiosk. The web app is in `PortableKioksMVC`. It uses the original kiosk images, icons, Tailwind stylesheet, page-specific CSS, and browser interactions. Controllers handle requests and form submissions, Razor views render the screens, domain services handle order and sale rules, and SQL Server repositories call stored procedures.

## Run locally

From this folder, with the .NET 10 SDK installed:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project .\PortableKioksMVC --no-launch-profile --urls http://127.0.0.1:53219
```

Open `http://127.0.0.1:53219/` for the kiosk or `http://127.0.0.1:53219/Account/Login` for the staff workspace picker. The public order board is at `/Status`. Existing bookmarks that use the Web Forms URLs redirect to the equivalent MVC screens.

## Database

The app uses `portable_kiosk_mvc_db`. The install script provisions the schema, installs the stored procedures, and adds the 35-product catalog with 105 variants. To provision on another SQL Server, use PowerShell and `sqlcmd`:

```powershell
.\PortableKioksMVC\Database\Setup-Database.ps1 -Server '(localdb)\MSSQLLocalDB'
```

For a SQL login, add `-SqlLogin <login>` and supply `SQLCMDPASSWORD` in the setup shell. Use `-TrustServerCertificate` only with a trusted local development instance and a self-signed certificate. The setup login needs database creation and schema permissions. The web app login needs execute permission on the stored procedures in the MVC database.

Set `ConnectionStrings__PortableKioskMvc` in the app's environment or `ConnectionStrings:PortableKioskMvc` in .NET user secrets for local development. The fallback in `appsettings.json` uses integrated authentication and LocalDB. The provisioned Docker instance on this computer is `portable-kiosk-mvc-sql` at `127.0.0.1,1449`, with the development connection configured in user secrets. If it is stopped, start it with `docker start portable-kiosk-mvc-sql`.

### Create the first administrator

The catalog seed contains no staff accounts. After configuring the database connection, run this once with your own details:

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

Sign in to the Admin workspace to manage staff and settings. Cashless payments retain the previous kiosk's simulated flow. For a customer-facing QR sign, save the reachable kiosk URL in **Website QR code**.

## Verification

The tests create orders, change settings, and add staff on a disposable database. Provision it with `Setup-Database.ps1 -TestDatabase`, configure `ConnectionStrings__PortableKioskMvc` for `portable_kiosk_mvc_test_db`, and start the app in Development. Bootstrap a test administrator using the same command, then set `KIOSK_TEST_EMAIL` and `KIOSK_TEST_PASSWORD` for the staff tests. Set `KIOSK_TEST_URL` to the running loopback URL. The browser scripts require Playwright and Chromium.

```powershell
dotnet build .\PortableKioksMVC
$env:KIOSK_TEST_URL = 'http://127.0.0.1:53219'
.\tests\Verify-Kiosk.ps1 -BaseUrl $env:KIOSK_TEST_URL
node .\tests\KioskInteractions.cjs
node .\tests\StaffOperations.cjs
node .\tests\AdminCatalog.cjs
node .\tests\AdminReporting.cjs
```
