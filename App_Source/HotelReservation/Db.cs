using System;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // SQL Server bağlantısını açmak için kullanacağımız sınıf.
    internal static class Db
    {
        // Varsayılan bağlantı:
        // localhost = SQL Server bu bilgisayarda çalışıyor.
        // Integrated Security = Windows hesabıyla bağlan.
        private const string DefaultConnectionString =
            "Server=localhost;" +
            "Database=HotelReservationDb;" +
            "Integrated Security=True;" +
            "TrustServerCertificate=True;";

        // İstenirse bağlantı bilgisi ortam değişkeninden alınabilir.
        // Tanımlı değilse yukarıdaki varsayılan bağlantı kullanılır.
        public static string ConnectionString
        {
            get
            {
                string? connectionString =
                    Environment.GetEnvironmentVariable("HOTEL_DB_CONNECTION");

                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    return DefaultConnectionString;
                }

                return connectionString;
            }
        }

        // Veritabanı bağlantısını açar ve kullanıma hazır döndürür.
        public static SqlConnection Open()
        {
            SqlConnection connection = new SqlConnection(ConnectionString);

            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                // Bağlantı açılamazsa ayrılan kaynağı temizle.
                connection.Dispose();
                throw;
            }
        }
    }
}