using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Silinen rezervasyon ve müşteri kayıtlarını listeleyen ekran.
    // Arşiv sadece okunur, buradan değişiklik yapılamaz.
    internal class DeletedRecordsForm : Form
    {
        private DataGridView gridReservations;
        private DataGridView gridCustomers;

        public DeletedRecordsForm()
        {
            Text = "Deleted Records";
            Size = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterParent;

            Label lblReservations = new Label();
            lblReservations.Text = "Deleted reservations:";
            lblReservations.Location = new Point(25, 20);
            lblReservations.AutoSize = true;

            gridReservations = CreateGrid();
            gridReservations.Location = new Point(25, 45);
            gridReservations.Size = new Size(935, 210);

            Label lblCustomers = new Label();
            lblCustomers.Text = "Deleted customers:";
            lblCustomers.Location = new Point(25, 270);
            lblCustomers.AutoSize = true;

            gridCustomers = CreateGrid();
            gridCustomers.Location = new Point(25, 295);
            gridCustomers.Size = new Size(935, 210);

            Button btnRefresh = new Button();
            btnRefresh.Text = "Refresh";
            btnRefresh.Location = new Point(25, 515);
            btnRefresh.Width = 110;
            btnRefresh.Height = 35;
            btnRefresh.Enabled = UserSession.CanRead;
            btnRefresh.Click += (sender, e) => LoadRecords();

            Controls.Add(lblReservations);
            Controls.Add(gridReservations);
            Controls.Add(lblCustomers);
            Controls.Add(gridCustomers);
            Controls.Add(btnRefresh);

            // Ekran açıldığında arşivi getir.
            Shown += (sender, e) => LoadRecords();
        }

        // İki tablo da aynı ayarları kullanıyor.
        private static DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView();
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            return grid;
        }

        // Arşivdeki kayıtları, son silinen en üstte olacak şekilde getirir.
        private void LoadRecords()
        {
            if (!UserSession.CanRead)
            {
                MessageBox.Show("You do not have permission to view deleted records.");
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
                MessageBox.Show("Could not load deleted records:\n" + ex.Message);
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
