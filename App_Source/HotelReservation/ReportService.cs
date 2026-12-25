using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // 06_reports.sql içindeki rapor stored procedure'lerini ve view'larını çağırır.
    //
    // Kullanıcının girdiği değerler sorgu metnine asla eklenmez,
    // her zaman SQL parametresi olarak gönderilir. Böylece SQL Injection
    // engellenmiş olur. View sorgularında kullanıcı girdisi yoktur.
    internal static class ReportService
    {
        // Rapor 1: Müşteri adına / soyadına göre rezervasyon geçmişi.
        // Boş bırakılan alan NULL gönderilir; ikisi de boşsa tüm geçmiş gelir.
        public static DataTable SearchReservationsByCustomer(string? firstName, string? lastName)
        {
            using SqlConnection connection = Db.Open();

            using SqlCommand command =
                new SqlCommand("dbo.sp_SearchReservationsByCustomer", connection);
            command.CommandType = CommandType.StoredProcedure;

            // Parametre tipleri ve uzunlukları procedure ile aynı.
            command.Parameters.Add("@FirstName", SqlDbType.NVarChar, 100).Value =
                ToLikeValue(firstName);
            command.Parameters.Add("@LastName", SqlDbType.NVarChar, 100).Value =
                ToLikeValue(lastName);

            return ReadTables(command)[0];
        }

        // Rapor 2: Tarih aralığında doluluk oranı ve ciro.
        // Procedure iki sonuç döndürür: genel özet ve oda tiplerine göre kırılım.
        public static (DataTable Summary, DataTable ByRoomType) GetOccupancyAndRevenue(
            DateTime startDate,
            DateTime endDate)
        {
            using SqlConnection connection = Db.Open();

            using SqlCommand command =
                new SqlCommand("dbo.sp_GetOccupancyAndRevenueReport", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@StartDate", SqlDbType.Date).Value = startDate.Date;
            command.Parameters.Add("@EndDate", SqlDbType.Date).Value = endDate.Date;

            List<DataTable> tables = ReadTables(command);

            DataTable summary = tables.Count > 0 ? tables[0] : new DataTable();
            DataTable byRoomType = tables.Count > 1 ? tables[1] : new DataTable();
            return (summary, byRoomType);
        }

        // Rapor 3: En çok tercih edilen oda tipleri.
        public static DataTable GetMostPreferredRoomTypes()
        {
            return GetView(@"
                SELECT *
                FROM dbo.vw_MostPreferredRoomTypes
                ORDER BY PreferenceRank, RoomType;
            ");
        }

        // Rapor 4: Ödemesi bekleyen ve tamamlanan rezervasyonlar.
        // Ödemesi bekleyenler (Pending) listenin başında gelir.
        public static DataTable GetPaymentStatusReservations()
        {
            return GetView(@"
                SELECT *
                FROM dbo.vw_PaymentStatusReservations
                ORDER BY
                    CASE PaymentStatus WHEN N'Pending' THEN 0 ELSE 1 END,
                    CheckInDate,
                    ReservationId;
            ");
        }

        // Rapor 5: Bugün giriş ve çıkış yapacak müşteriler.
        public static DataTable GetDailyCheckInOutList()
        {
            return GetView(@"
                SELECT *
                FROM dbo.vw_DailyCheckInOutList
                ORDER BY MovementType, MovementStatus DESC, RoomNumber;
            ");
        }

        // Sabit bir view sorgusunu çalıştırır.
        private static DataTable GetView(string query)
        {
            using SqlConnection connection = Db.Open();
            using SqlCommand command = new SqlCommand(query, connection);
            return ReadTables(command)[0];
        }

        // Komutun döndürdüğü bütün sonuç kümelerini okur.
        // DataTable.Load bir sonuç kümesini okuyunca okuyucuyu bir sonrakine
        // geçirir, son kümeden sonra da okuyucuyu kapatır.
        private static List<DataTable> ReadTables(SqlCommand command)
        {
            List<DataTable> tables = new List<DataTable>();

            using SqlDataReader reader = command.ExecuteReader();

            while (!reader.IsClosed)
            {
                DataTable table = new DataTable();
                table.Load(reader);
                tables.Add(table);
            }

            if (tables.Count == 0)
            {
                tables.Add(new DataTable());
            }

            return tables;
        }

        // Arama metnini procedure'e gönderilecek hale getirir.
        // Boş metin NULL olur (o alana göre filtre yapılmaz).
        // Procedure LIKE kullandığı için %, _ ve [ karakterleri
        // joker karakter olarak değil, normal harf olarak aranır.
        private static object ToLikeValue(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return DBNull.Value;
            }

            return text.Trim()
                .Replace("[", "[[]")
                .Replace("%", "[%]")
                .Replace("_", "[_]");
        }
    }
}

