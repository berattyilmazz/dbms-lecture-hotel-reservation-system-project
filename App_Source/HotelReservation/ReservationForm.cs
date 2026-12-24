using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Rezervasyon oluşturma, giriş/çıkış ve ödeme işlemlerinin yapıldığı ekran.
    internal class ReservationForm : DeskForm
    {
        private DeskChoice cmbCustomer;
        private DeskDate dtCheckIn;
        private DeskDate dtCheckOut;
        private DataGridView gridAvailable;
        private DataGridView gridReservations;
        private DataGridView gridPayments;
        private TextBox txtAmount;
        private DeskChoice cmbMethod;

        public ReservationForm()
        {
            Tabs("Reservations","New booking","Payments");
            gridReservations=Table("Reservations",0);
            Buttons(0,ActionButton("Check in",CheckIn_Click,UserSession.CanUpdate,true),
                ActionButton("Check out",CheckOut_Click,UserSession.CanUpdate),
                ActionButton("Cancel booking",Cancel_Click,UserSession.CanUpdate,danger:true),
                ActionButton("Delete",Delete_Click,UserSession.CanDelete,danger:true));
            cmbCustomer=Choice();
            dtCheckIn=new DeskDate { Value=DateTime.Today };
            dtCheckOut=new DeskDate { Value=DateTime.Today.AddDays(1) };
            Group(1,3,180,66,false,Field("Customer",cmbCustomer),Field("Check-in",dtCheckIn),Field("Check-out",dtCheckOut));
            Buttons(1,ActionButton("Find rooms",FindRooms_Click,UserSession.CanRead,true));
            gridAvailable=Table("Available rooms",1,180,"Select your dates and choose Find rooms.");
            dtCheckIn.ValueChanged+=(_,_)=>gridAvailable.DataSource=null;
            dtCheckOut.ValueChanged+=(_,_)=>gridAvailable.DataSource=null;
            Buttons(1,ActionButton("Create reservation",CreateReservation_Click,UserSession.CanInsert,true));
            var guest=Caption("Select a reservation first.");
            Row(guest,36,2);
            gridPayments=Table("Payments",2,165,"No payments to display.");
            txtAmount=Input();
            cmbMethod=Choice();
            cmbMethod.Items.AddRange(new object[] {"Cash","Credit Card","Bank Transfer"});
            cmbMethod.SelectedIndex=0;
            Group(2,2,160,66,false,Field("Amount",txtAmount),Field("Payment method",cmbMethod));
            Buttons(2,ActionButton("Add payment",AddPayment_Click,UserSession.CanInsert,true),
                ActionButton("Complete payment",CompletePayment_Click,UserSession.CanUpdate));
            int? shownId = null;
            gridReservations.CurrentCellChanged+=(_,_)=>{
                int? id = gridReservations.CurrentRow?.DataBoundItem is DataRowView item
                    ? Convert.ToInt32(item["ReservationId"]) : null;
                if (id.HasValue && id == shownId && gridPayments.DataSource != null
                    && ReferenceEquals(gridReservations.DataSource, guest.Tag)) return;
                guest.Tag = gridReservations.DataSource;
                shownId = id;
                Ui.Write(guest,gridReservations.CurrentRow?.DataBoundItem is DataRowView row
                    ? $"#{row["ReservationId"]}   ·   {row["Customer"]}   ·   Room {row["RoomNumber"]}"
                    : "Select a reservation first.");
                txtAmount.Clear();
                gridPayments.DataSource=null;
                LoadPayments();
            };
            Finish("Reservations and payments",1080,680);
            Shown+=(_,_)=>{
                if (!UserSession.CanRead) {HotelNotice.Warning(this, "You do not have permission to view reservations.");return;}
                LoadCustomers();
                LoadReservations();
            };
        }

        private void LoadCustomers()
        {
            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT
                        CustomerId,
                        FirstName + N' ' + LastName AS FullName
                    FROM Customers
                    ORDER BY FirstName, LastName;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable customers = new DataTable();
                customers.Load(reader);

                cmbCustomer.DisplayMember = "FullName";
                cmbCustomer.ValueMember = "CustomerId";
                cmbCustomer.DataSource = customers;
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load customers:\n" + ex.Message);
            }
        }

        // Rezervasyon listesini getirir.
        // Paid sütunu, tamamlanan ödemelerin toplamıdır.
        private void LoadReservations()
        {
            if (!UserSession.CanRead)
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT
                        r.ReservationId,
                        c.FirstName + N' ' + c.LastName AS Customer,
                        ro.RoomNumber,
                        r.CheckInDate,
                        r.CheckOutDate,
                        r.TotalAmount,
                        (SELECT ISNULL(SUM(p.Amount), 0)
                         FROM Payments p
                         WHERE p.ReservationId = r.ReservationId
                           AND p.Status = N'Completed') AS Paid,
                        r.Status
                    FROM Reservations r
                    INNER JOIN Customers c ON c.CustomerId = r.CustomerId
                    INNER JOIN Rooms ro ON ro.RoomId = r.RoomId
                    ORDER BY r.ReservationId DESC;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable reservations = new DataTable();
                reservations.Load(reader);

                int? previous = gridReservations.CurrentRow?.DataBoundItem is DataRowView prior
                    ? Convert.ToInt32(prior["ReservationId"]) : null;
                gridReservations.DataSource = reservations;
                if (previous.HasValue)
                {
                    foreach (DataGridViewRow entry in gridReservations.Rows)
                    {
                        if (entry.DataBoundItem is DataRowView record &&
                            Convert.ToInt32(record["ReservationId"]) == previous.Value)
                        {
                            gridReservations.CurrentCell = entry.Cells[0];
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load reservations:\n" + ex.Message);
            }
        }

        // Seçili rezervasyonun ödemelerini getirir.
        private void LoadPayments()
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                gridPayments.DataSource = null;
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT PaymentId, Amount, PaymentDate, PaymentMethod, Status
                    FROM Payments
                    WHERE ReservationId = @reservationId
                    ORDER BY PaymentId DESC;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue(
                    "@reservationId", Convert.ToInt32(row["ReservationId"])
                );

                using SqlDataReader reader = command.ExecuteReader();

                DataTable payments = new DataTable();
                payments.Load(reader);

                gridPayments.DataSource = payments;
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load payments:\n" + ex.Message);
            }
        }

        // Seçilen tarihlerde müsait odaları stored procedure ile getirir.
        private void FindRooms_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to view rooms.");
                return;
            }

            if (dtCheckOut.Value.Date <= dtCheckIn.Value.Date)
            {
                HotelNotice.Warning(this, "Check-out date must be after check-in date.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                using SqlCommand command =
                    new SqlCommand("sp_GetAvailableRooms", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@CheckInDate", dtCheckIn.Value.Date);
                command.Parameters.AddWithValue("@CheckOutDate", dtCheckOut.Value.Date);

                using SqlDataReader reader = command.ExecuteReader();

                DataTable rooms = new DataTable();
                rooms.Load(reader);

                gridAvailable.DataSource = rooms;
                gridAvailable.Columns["RoomId"].Visible = false;

                if (rooms.Rows.Count == 0)
                {
                    HotelNotice.Info(this, "No rooms are available for these dates.");
                }
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not find rooms:\n" + ex.Message);
            }
        }

        // Seçili müşteri ve oda için rezervasyon oluşturur.
        private void CreateReservation_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                HotelNotice.Warning(this, "You do not have permission to create reservations.");
                return;
            }

            if (cmbCustomer.SelectedValue == null)
            {
                HotelNotice.Warning(this, "Please select a customer.");
                return;
            }

            if (gridAvailable.CurrentRow?.DataBoundItem is not DataRowView room)
            {
                HotelNotice.Warning(this, "Please find and select a room first.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                // Tarih çakışması kontrolü ve ücret hesabı
                // sp_CreateReservation içinde yapılıyor.
                using SqlCommand command =
                    new SqlCommand("sp_CreateReservation", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@CustomerId", cmbCustomer.SelectedValue);
                command.Parameters.AddWithValue("@RoomId", Convert.ToInt32(room["RoomId"]));
                command.Parameters.AddWithValue("@CheckInDate", dtCheckIn.Value.Date);
                command.Parameters.AddWithValue("@CheckOutDate", dtCheckOut.Value.Date);

                command.ExecuteNonQuery();

                HotelNotice.Success(this, "Reservation created.");

                // Oda artık müsait değil, listeyi boşalt.
                gridAvailable.DataSource = null; ShowTab(0);
                LoadReservations();
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                HotelNotice.Error(this, ex.Message);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not create reservation:\n" + ex.Message);
            }
        }

        // Misafir otele giriş yapar: Reserved -> CheckedIn
        private void CheckIn_Click(object? sender, EventArgs e)
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a reservation.");
                return;
            }

            if (Convert.ToString(row["Status"]) != "Reserved")
            {
                HotelNotice.Warning(this, "Only a Reserved reservation can be checked in.");
                return;
            }

            ChangeStatus(Convert.ToInt32(row["ReservationId"]), "CheckedIn");
        }

        // Misafir otelden çıkar: CheckedIn -> Completed
        private void CheckOut_Click(object? sender, EventArgs e)
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a reservation.");
                return;
            }

            if (Convert.ToString(row["Status"]) != "CheckedIn")
            {
                HotelNotice.Warning(this, "Only a CheckedIn reservation can be checked out.");
                return;
            }

            // Ücretin tamamı ödenmeden çıkış yapılamaz.
            decimal total = Convert.ToDecimal(row["TotalAmount"]);
            decimal paid = Convert.ToDecimal(row["Paid"]);

            if (paid < total)
            {
                HotelNotice.Warning(this, "Payment is not complete. Remaining: " + (total - paid));
                return;
            }

            ChangeStatus(Convert.ToInt32(row["ReservationId"]), "Completed");
        }

        // Rezervasyonu iptal eder: Reserved -> Cancelled
        private void Cancel_Click(object? sender, EventArgs e)
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a reservation.");
                return;
            }

            if (Convert.ToString(row["Status"]) != "Reserved")
            {
                HotelNotice.Warning(this, "Only a Reserved reservation can be cancelled.");
                return;
            }

            DialogResult answer = HotelNotice.Confirm(this, "Cancel this reservation?", "Cancel reservation", "Yes, cancel");

            if (answer != DialogResult.Yes)
            {
                return;
            }

            ChangeStatus(Convert.ToInt32(row["ReservationId"]), "Cancelled");
        }

        // Seçili rezervasyonu arşive taşır ve siler.
        private void Delete_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanDelete)
            {
                HotelNotice.Warning(this, "You do not have permission to delete reservations.");
                return;
            }

            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a reservation.");
                return;
            }

            DialogResult answer = HotelNotice.Confirm(this, "Delete reservation " + row["ReservationId"] + "?\n" +
                "It will be archived. Its payments will also be deleted.", "Delete Reservation", "Delete");

            if (answer != DialogResult.Yes)
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                // Arşivleme ve silme sp_DeleteReservation içinde yapılıyor.
                using SqlCommand command =
                    new SqlCommand("sp_DeleteReservation", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue(
                    "@ReservationId", Convert.ToInt32(row["ReservationId"])
                );
                command.Parameters.AddWithValue("@DeletedBy", UserSession.UserName);
                command.ExecuteNonQuery();

                HotelNotice.Success(this, "Reservation deleted and archived.");
                LoadReservations();
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                HotelNotice.Error(this, ex.Message);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not delete reservation:\n" + ex.Message);
            }
        }

        // Rezervasyonun durumunu değiştirir.
        // Odanın durumunu trg_AfterUpdateDelete_Reservation trigger'ı ayarlar.
        private void ChangeStatus(int reservationId, string newStatus)
        {
            if (!UserSession.CanUpdate)
            {
                HotelNotice.Warning(this, "You do not have permission to update reservations.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    UPDATE Reservations
                    SET Status = @status
                    WHERE ReservationId = @reservationId;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue("@status", newStatus);
                command.Parameters.AddWithValue("@reservationId", reservationId);

                command.ExecuteNonQuery();

                LoadReservations();
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update reservation:\n" + ex.Message);
            }
        }

        // Seçili rezervasyona yeni bir ödeme kaydı ekler (Pending).
        private void AddPayment_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                HotelNotice.Warning(this, "You do not have permission to add payments.");
                return;
            }

            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a reservation.");
                return;
            }

            string status = Convert.ToString(row["Status"]) ?? "";

            if (status != "Reserved" && status != "CheckedIn")
            {
                HotelNotice.Warning(this, "This reservation is closed.");
                return;
            }

            if (!decimal.TryParse(txtAmount.Text.Trim(), out decimal amount) || amount <= 0)
            {
                HotelNotice.Warning(this, "Please enter a valid amount.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    INSERT INTO Payments (ReservationId, Amount, PaymentMethod)
                    VALUES (@reservationId, @amount, @method);
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue(
                    "@reservationId", Convert.ToInt32(row["ReservationId"])
                );
                command.Parameters.AddWithValue("@amount", amount);
                command.Parameters.AddWithValue("@method", cmbMethod.Text);

                command.ExecuteNonQuery();

                txtAmount.Clear();
                LoadPayments();
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not add payment:\n" + ex.Message);
            }
        }

        // Seçili ödemeyi Completed yapar.
        // Ücret tamamlandıysa trg_AfterUpdate_Payment trigger'ı
        // rezervasyonu da Completed yapar.
        private void CompletePayment_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanUpdate)
            {
                HotelNotice.Warning(this, "You do not have permission to update payments.");
                return;
            }

            if (gridPayments.CurrentRow?.DataBoundItem is not DataRowView payment)
            {
                HotelNotice.Warning(this, "Please select a payment.");
                return;
            }

            if (Convert.ToString(payment["Status"]) != "Pending")
            {
                HotelNotice.Warning(this, "Only a Pending payment can be completed.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    UPDATE Payments
                    SET Status = N'Completed'
                    WHERE PaymentId = @paymentId;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue(
                    "@paymentId", Convert.ToInt32(payment["PaymentId"])
                );

                command.ExecuteNonQuery();

                // Paid tutarı ve durum değişmiş olabilir.
                LoadReservations();
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not complete payment:\n" + ex.Message);
            }
        }
    }
}






