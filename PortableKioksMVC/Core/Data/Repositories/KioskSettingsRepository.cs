#nullable disable // Legacy domain models and repository null contracts.
using System;
using System.Data;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;

namespace PortableKiosk.Core.Data.Repositories
{
    public class KioskSettingsRepository(DatabaseConnection database)
    {
        public KioskSettings Get()
        {
            const string sql = "dbo.KioskSettings_Get";
            using (SqlConnection connection = database.GetConnection())
            using (SqlCommand command = new SqlCommand(sql, connection) { CommandType = CommandType.StoredProcedure })
            {
                connection.Open();
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException("Kiosk settings are missing. Run database migration 005.");
                    }
                    return new KioskSettings
                    {
                        IsAvailable = reader.GetBoolean(0),
                        PendingPaymentExpiryMinutes = reader.GetInt32(1)
                    };
                }
            }
        }

        public void Save(KioskSettings settings)
        {
            const string sql = "dbo.KioskSettings_Save";
            using (SqlConnection connection = database.GetConnection())
            using (SqlCommand command = new SqlCommand(sql, connection) { CommandType = CommandType.StoredProcedure })
            {
                command.Parameters.Add("@IsAvailable", SqlDbType.Bit).Value = settings.IsAvailable;
                command.Parameters.Add("@ExpiryMinutes", SqlDbType.Int).Value =
                    settings.PendingPaymentExpiryMinutes;
                connection.Open();
                if (command.ExecuteNonQuery() != 1)
                {
                    throw new InvalidOperationException("Kiosk settings could not be saved.");
                }
            }
        }
    }
}
