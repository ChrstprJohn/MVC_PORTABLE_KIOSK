using Microsoft.Data.SqlClient;

namespace PortableKiosk.Core.Data;

public sealed class DatabaseConnection(IConfiguration configuration, IWebHostEnvironment environment)
{
    public const string DatabaseName = "portable_kiosk_mvc_db";
    private const string TestDatabaseName = "portable_kiosk_mvc_test_db";

    public SqlConnection GetConnection()
    {
        var configured = configuration.GetConnectionString("PortableKioskMvc")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:PortableKioskMvc.");
        var connectionString = new SqlConnectionStringBuilder(configured);
        bool isDevelopmentTest = environment.IsDevelopment() &&
            TestDatabaseName.Equals(connectionString.InitialCatalog, StringComparison.OrdinalIgnoreCase);
        if (!DatabaseName.Equals(connectionString.InitialCatalog, StringComparison.OrdinalIgnoreCase) && !isDevelopmentTest)
            throw new InvalidOperationException($"The MVC kiosk requires the {DatabaseName} database.");

        return new SqlConnection(connectionString.ConnectionString);
    }
}
