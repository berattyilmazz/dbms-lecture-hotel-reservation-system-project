using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Rezervasyon oluşturma, giriş/çıkış ve ödeme işlemlerinin yapıldığı ekran.
    internal class ReservationForm : Form
    {
        private ComboBox cmbCustomer;
        private DateTimePicker dtCheckIn;
        private DateTimePicker dtCheckOut;
        private DataGridView gridAvailable;
        private DataGridView gridReservations;
        private DataGridView gridPayments;
        private TextBox txtAmount;
        private ComboBox cmbMethod;

        public ReservationForm()
        {
            Text = "Reservations and Payments";
            Size = new Size(1000, 720);
            StartPosition = FormStartPosition.CenterParent;

            // ---------- Yeni rezervasyon bölümü ----------
            Label lblCustomer = new Label();
            lblCustomer.Text = "Customer:";
            lblCustomer.Location = new Point(25, 25);
            lblCustomer.AutoSize = true;

            cmbCustomer = new ComboBox();
            cmbCustomer.Location = new Point(100, 22);
            cmbCustomer.Width = 220;
            cmbCustomer.DropDownStyle = ComboBoxStyle.DropDownList;

            Label lblCheckIn = new Label();
            lblCheckIn.Text = "Check-in:";
            lblCheckIn.Location = new Point(340, 25);
            lblCheckIn.AutoSize = true;

            dtCheckIn = new DateTimePicker();
            dtCheckIn.Location = new Point(410, 22);
            dtCheckIn.Width = 120;
            dtCheckIn.Format = DateTimePickerFormat.Short;
            dtCheckIn.Value = DateTime.Today;

            Label lblCheckOut = new Label();
            lblCheckOut.Text = "Check-out:";
            lblCheckOut.Location = new Point(550, 25);
            lblCheckOut.AutoSize = true;

            dtCheckOut = new DateTimePicker();
            dtCheckOut.Location = new Point(630, 22);
            dtCheckOut.Width = 120;
            dtCheckOut.Format = DateTimePickerFormat.Short;
            dtCheckOut.Value = DateTime.Today.AddDays(1);

            Button btnFind = new Button();
            btnFind.Text = "Find Rooms";
            btnFind.Location = new Point(770, 18);
            btnFind.Width = 180;
            btnFind.Height = 30;
            btnFind.Click += FindRooms_Click;

            // Seçilen tarihlerde müsait olan odalar.
            gridAvailable = CreateGrid();
            gridAvailable.Location = new Point(25, 60);
            gridAvailable.Size = new Size(735, 130);

            Button btnCreate = new Button();
            btnCreate.Text = "Create Reservation";
            btnCreate.Location = new Point(770, 60);
            btnCreate.Width = 180;
            btnCreate.Height = 35;
            btnCreate.Enabled = UserSession.CanInsert;
            btnCreate.Click += CreateReservation_Click;

            // ---------- Rezervasyon listesi ----------
            Label lblReservations = new Label();
            lblReservations.Text = "Reservations:";
            lblReservations.Location = new Point(25, 205);
            lblReservations.AutoSize = true;

            gridReservations = CreateGrid();
            gridReservations.Location = new Point(25, 230);
            gridReservations.Size = new Size(735, 220);
            gridReservations.SelectionChanged += (sender, e) => LoadPayments();

            Button btnCheckIn = new Button();
            btnCheckIn.Text = "Check In";
            btnCheckIn.Location = new Point(770, 230);
            btnCheckIn.Width = 180;
            btnCheckIn.Height = 35;
            btnCheckIn.Enabled = UserSession.CanUpdate;
            btnCheckIn.Click += CheckIn_Click;

            Button btnCheckOut = new Button();
            btnCheckOut.Text = "Check Out";
            btnCheckOut.Location = new Point(770, 275);
            btnCheckOut.Width = 180;
            btnCheckOut.Height = 35;
            btnCheckOut.Enabled = UserSession.CanUpdate;
            btnCheckOut.Click += CheckOut_Click;

            Button btnCancel = new Button();
            btnCancel.Text = "Cancel Reservation";
            btnCancel.Location = new Point(770, 320);
            btnCancel.Width = 180;
            btnCancel.Height = 35;
            btnCancel.Enabled = UserSession.CanUpdate;
            btnCancel.Click += Cancel_Click;

            // Rezervasyonu arşive taşır ve siler.
            Button btnDelete = new Button();
            btnDelete.Text = "Delete Reservation";
            btnDelete.Location = new Point(770, 365);
            btnDelete.Width = 180;
            btnDelete.Height = 35;
            btnDelete.Enabled = UserSession.CanDelete;
            btnDelete.Click += Delete_Click;

            // ---------- Ödeme bölümü ----------
            Label lblPayments = new Label();
            lblPayments.Text = "Payments of selected reservation:";
            lblPayments.Location = new Point(25, 465);
            lblPayments.AutoSize = true;

            gridPayments = CreateGrid();
            gridPayments.Location = new Point(25, 490);
            gridPayments.Size = new Size(735, 170);

            Label lblAmount = new Label();
            lblAmount.Text = "Amount:";
            lblAmount.Location = new Point(770, 493);
            lblAmount.AutoSize = true;

            txtAmount = new TextBox();
            txtAmount.Location = new Point(840, 490);
            txtAmount.Width = 110;

            Label lblMethod = new Label();
            lblMethod.Text = "Method:";
            lblMethod.Location = new Point(770, 528);
            lblMethod.AutoSize = true;

            cmbMethod = new ComboBox();
            cmbMethod.Location = new Point(840, 525);
            cmbMethod.Width = 110;
            cmbMethod.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMethod.Items.Add("Cash");
            cmbMethod.Items.Add("Credit Card");
            cmbMethod.Items.Add("Bank Transfer");
            cmbMethod.SelectedIndex = 0;

            // Ödeme önce Pending olarak eklenir.
            Button btnAddPayment = new Button();
            btnAddPayment.Text = "Add Payment";
            btnAddPayment.Location = new Point(770, 565);
            btnAddPayment.Width = 180;
            btnAddPayment.Height = 35;
            btnAddPayment.Enabled = UserSession.CanInsert;
            btnAddPayment.Click += AddPayment_Click;

            // Para alınınca ödeme Completed yapılır.
            Button btnCompletePayment = new Button();
            btnCompletePayment.Text = "Complete Payment";
            btnCompletePayment.Location = new Point(770, 610);
            btnCompletePayment.Width = 180;
            btnCompletePayment.Height = 35;
            btnCompletePayment.Enabled = UserSession.CanUpdate;
            btnCompletePayment.Click += CompletePayment_Click;

            Controls.Add(lblCustomer);
            Controls.Add(cmbCustomer);
            Controls.Add(lblCheckIn);
            Controls.Add(dtCheckIn);
            Controls.Add(lblCheckOut);
            Controls.Add(dtCheckOut);
            Controls.Add(btnFind);
            Controls.Add(gridAvailable);
            Controls.Add(btnCreate);

            Controls.Add(lblReservations);
            Controls.Add(gridReservations);
            Controls.Add(btnCheckIn);
            Controls.Add(btnCheckOut);
            Controls.Add(btnCancel);
            Controls.Add(btnDelete);

            Controls.Add(lblPayments);
            Controls.Add(gridPayments);
            Controls.Add(lblAmount);
            Controls.Add(txtAmount);
            Controls.Add(lblMethod);
            Controls.Add(cmbMethod);
            Controls.Add(btnAddPayment);
            Controls.Add(btnCompletePayment);

            // Ekran açıldığında müşterileri ve rezervasyonları getir.
            Shown += (sender, e) =>
            {
                if (!UserSession.CanRead)
                {
                    MessageBox.Show(
                        "You do not have permission to view reservations."
                    );
                    return;
                }

                LoadCustomers();
                LoadReservations();
            };
        }

        // Üç tablo da aynı ayarları kullandığı için tek yerden oluşturuyoruz.
        private DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView();
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            return grid;
        }

        // Müşterileri açılır listeye doldurur.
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
                MessageBox.Show("Could not load customers:\n" + ex.Message);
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

                gridReservations.DataSource = reservations;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load reservations:\n" + ex.Message);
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
                MessageBox.Show("Could not load payments:\n" + ex.Message);
            }
        }

        // Seçilen tarihlerde müsait odaları stored procedure ile getirir.
        private void FindRooms_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanRead)
            {
                MessageBox.Show("You do not have permission to view rooms.");
                return;
            }

            if (dtCheckOut.Value.Date <= dtCheckIn.Value.Date)
            {
                MessageBox.Show("Check-out date must be after check-in date.");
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
                    MessageBox.Show("No rooms are available for these dates.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not find rooms:\n" + ex.Message);
            }
        }

        // Seçili müşteri ve oda için rezervasyon oluşturur.
        private void CreateReservation_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                MessageBox.Show(
                    "You do not have permission to create reservations."
                );
                return;
            }

            if (cmbCustomer.SelectedValue == null)
            {
                MessageBox.Show("Please select a customer.");
                return;
            }

            if (gridAvailable.CurrentRow?.DataBoundItem is not DataRowView room)
            {
                MessageBox.Show("Please find and select a room first.");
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

                MessageBox.Show("Reservation created.");

                // Oda artık müsait değil, listeyi boşalt.
                gridAvailable.DataSource = null;
                LoadReservations();
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                MessageBox.Show(ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not create reservation:\n" + ex.Message);
            }
        }

        // Misafir otele giriş yapar: Reserved -> CheckedIn
        private void CheckIn_Click(object? sender, EventArgs e)
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a reservation.");
                return;
            }

            if (Convert.ToString(row["Status"]) != "Reserved")
            {
                MessageBox.Show("Only a Reserved reservation can be checked in.");
                return;
            }

            ChangeStatus(Convert.ToInt32(row["ReservationId"]), "CheckedIn");
        }

        // Misafir otelden çıkar: CheckedIn -> Completed
        private void CheckOut_Click(object? sender, EventArgs e)
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a reservation.");
                return;
            }

            if (Convert.ToString(row["Status"]) != "CheckedIn")
            {
                MessageBox.Show("Only a CheckedIn reservation can be checked out.");
                return;
            }

            // Ücretin tamamı ödenmeden çıkış yapılamaz.
            decimal total = Convert.ToDecimal(row["TotalAmount"]);
            decimal paid = Convert.ToDecimal(row["Paid"]);

            if (paid < total)
            {
                MessageBox.Show(
                    "Payment is not complete. Remaining: " + (total - paid)
                );
                return;
            }

            ChangeStatus(Convert.ToInt32(row["ReservationId"]), "Completed");
        }

        // Rezervasyonu iptal eder: Reserved -> Cancelled
        private void Cancel_Click(object? sender, EventArgs e)
        {
            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a reservation.");
                return;
            }

            if (Convert.ToString(row["Status"]) != "Reserved")
            {
                MessageBox.Show("Only a Reserved reservation can be cancelled.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Cancel this reservation?",
                "Cancel Reservation",
                MessageBoxButtons.YesNo
            );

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
                MessageBox.Show(
                    "You do not have permission to delete reservations."
                );
                return;
            }

            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a reservation.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Delete reservation " + row["ReservationId"] + "?\n" +
                "It will be archived. Its payments will also be deleted.",
                "Delete Reservation",
                MessageBoxButtons.YesNo
            );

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

                MessageBox.Show("Reservation deleted and archived.");
                LoadReservations();
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                MessageBox.Show(ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete reservation:\n" + ex.Message);
            }
        }

        // Rezervasyonun durumunu değiştirir.
        // Odanın durumunu trg_AfterUpdateDelete_Reservation trigger'ı ayarlar.
        private void ChangeStatus(int reservationId, string newStatus)
        {
            if (!UserSession.CanUpdate)
            {
                MessageBox.Show(
                    "You do not have permission to update reservations."
                );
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
                MessageBox.Show("Could not update reservation:\n" + ex.Message);
            }
        }

        // Seçili rezervasyona yeni bir ödeme kaydı ekler (Pending).
        private void AddPayment_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                MessageBox.Show("You do not have permission to add payments.");
                return;
            }

            if (gridReservations.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a reservation.");
                return;
            }

            string status = Convert.ToString(row["Status"]) ?? "";

            if (status != "Reserved" && status != "CheckedIn")
            {
                MessageBox.Show("This reservation is closed.");
                return;
            }

            if (!decimal.TryParse(txtAmount.Text.Trim(), out decimal amount) || amount <= 0)
            {
                MessageBox.Show("Please enter a valid amount.");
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
                MessageBox.Show("Could not add payment:\n" + ex.Message);
            }
        }

        // Seçili ödemeyi Completed yapar.
        // Ücret tamamlandıysa trg_AfterUpdate_Payment trigger'ı
        // rezervasyonu da Completed yapar.
        private void CompletePayment_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanUpdate)
            {
                MessageBox.Show("You do not have permission to update payments.");
                return;
            }

            if (gridPayments.CurrentRow?.DataBoundItem is not DataRowView payment)
            {
                MessageBox.Show("Please select a payment.");
                return;
            }

            if (Convert.ToString(payment["Status"]) != "Pending")
            {
                MessageBox.Show("Only a Pending payment can be completed.");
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
                MessageBox.Show("Could not complete payment:\n" + ex.Message);
            }
        }
    }
}
