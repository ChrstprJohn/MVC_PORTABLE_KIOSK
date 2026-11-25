using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;

namespace PortableKiosk.Web;

public static class AdminBootstrap
{
    public static int Run(StaffAccountService staffAccounts, IConfiguration configuration)
    {
        var firstName = configuration["BootstrapAdmin:FirstName"];
        var lastName = configuration["BootstrapAdmin:LastName"];
        var email = configuration["BootstrapAdmin:Email"];
        var password = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("Set BootstrapAdmin__FirstName, BootstrapAdmin__LastName, BootstrapAdmin__Email and BootstrapAdmin__Password.");
            return 1;
        }

        try
        {
            if (staffAccounts.GetAll().Any(account => account.StaffRole == "ADMIN"))
            {
                Console.Error.WriteLine("An administrator already exists. Use the staff workspace to manage additional accounts.");
                return 1;
            }
            staffAccounts.AddAdmin(new StaffAccount
            {
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                IsActive = true
            }, password);
            Console.WriteLine("Created the initial MVC kiosk administrator.");
            return 0;
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        catch (SqlException)
        {
            Console.Error.WriteLine("Could not create the administrator. Verify the MVC database and connection settings.");
            return 1;
        }
    }
}
