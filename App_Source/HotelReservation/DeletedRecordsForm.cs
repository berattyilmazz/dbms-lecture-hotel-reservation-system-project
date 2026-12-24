using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Silinen rezervasyon ve müşteri kayıtlarını listeleyen ekran.
    // Arşiv sadece okunur, buradan değişiklik yapılamaz.
    internal class DeletedRecordsForm : DeskForm
    {
        private DataGridView gridReservations;
        private DataGridView gridCustomers;

        public DeletedRecordsForm()
        {
            Tabs("Reservations","Customers");
            gridReservations=Table("Deleted reservations",0);
            gridCustomers=Table("Deleted customers",1);
            Actions(ActionButton("Refresh",(_,_)=>LoadRecords(),UserSession.CanRead,true));
            Finish("Deleted records",1160,640);
            Shown+=(_,_)=>LoadRecords();
        }

        private void LoadRecords()
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to view deleted records.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                gridReservations.DataSource = GetTable(connection, @"
                    SELECT
                        OriginalReservationId AS ReservationId,
                        CustomerName,
                        RoomNumber,
                        CheckInDate,
                        CheckOutDate,
                        TotalAmount,
                        PaidAmount,
                        ReservationStatus AS Status,
                        DeletedAt,
                        DeletedBy
                    FROM DeletedReservationRecords
                    ORDER BY DeletedRecordId DESC;
                ");

                gridCustomers.DataSource = GetTable(connection, @"
                    SELECT
                        OriginalCustomerId AS CustomerId,
                        FirstName,
                        LastName,
                        NationalId,
                        PassportNo,
                        Phone,
                        Email,
                        DeletedAt,
                        DeletedBy
                    FROM DeletedCustomerRecords
                    ORDER BY DeletedRecordId DESC;
                ");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load deleted records:\n" + ex.Message);
            }
        }

        // Sorguyu çalıştırır ve sonucu tablo olarak döndürür.
        private static DataTable GetTable(SqlConnection connection, string query)
        {
            using SqlCommand command = new SqlCommand(query, connection);
            using SqlDataReader reader = command.ExecuteReader();

            DataTable table = new DataTable();
            table.Load(reader);
            return table;
        }
    }
}



