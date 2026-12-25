using Microsoft.Data.SqlClient;
using System.Text.RegularExpressions;

namespace HotelReservation;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length == 0 || args[0] != "--preview")
        {
            Application.Run(new LoginForm());
            return;
        }

        try
        {
            if (args.Length != 2 || !Regex.IsMatch(args[1], @"\AHotelDemo_[A-F0-9]{12}\z"))
                throw new InvalidOperationException("Invalid presentation database.");

            // Never use the normal server or the caller's connection string in guest mode.
            var local = new SqlConnectionStringBuilder
            {
                DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = args[1],
                IntegratedSecurity = true, TrustServerCertificate = true
            };
            using var c = new SqlConnection(local.ConnectionString);
            c.Open();
            using var check = new SqlCommand(
                "SELECT CAST(value AS nvarchar(128)) FROM sys.extended_properties " +
                "WHERE class=0 AND name=N'HotelDemoSource'", c);
            if (check.ExecuteScalar() as string != args[1])
                throw new InvalidOperationException("This database is not a presentation copy.");
            Environment.SetEnvironmentVariable("HOTEL_DB_CONNECTION", local.ConnectionString);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Demo", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        UserSession.Start(0, "Demo", true, false, false, false);
        try { Application.Run(new MainForm()); }
        finally { UserSession.Clear(); }
    }
}
