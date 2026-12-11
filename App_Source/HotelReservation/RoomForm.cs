using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Odaların eklendiği, güncellendiği, silindiği ve listelendiği ekran.
    internal class RoomForm : Form
    {
        private TextBox txtRoomNumber;
        private ComboBox cmbRoomType;
        private TextBox txtFloor;
        private TextBox txtPrice;
        private CheckBox chkMaintenance;
        private DataGridView gridRooms;

        public RoomForm()
        {
            Text = "Room Management";
            Size = new Size(800, 600);
            StartPosition = FormStartPosition.CenterParent;

            // Oda bilgileri.
            Label lblRoomNumber = new Label();
            lblRoomNumber.Text = "Room No:";
            lblRoomNumber.Location = new Point(25, 25);
            lblRoomNumber.AutoSize = true;

            txtRoomNumber = new TextBox();
            txtRoomNumber.Location = new Point(110, 22);
            txtRoomNumber.Width = 120;
            txtRoomNumber.MaxLength = 20;

            Label lblRoomType = new Label();
            lblRoomType.Text = "Room Type:";
            lblRoomType.Location = new Point(260, 25);
            lblRoomType.AutoSize = true;

            cmbRoomType = new ComboBox();
            cmbRoomType.Location = new Point(350, 22);
            cmbRoomType.Width = 150;
            cmbRoomType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRoomType.SelectedIndexChanged += RoomType_Changed;

            Label lblFloor = new Label();
            lblFloor.Text = "Floor:";
            lblFloor.Location = new Point(25, 65);
            lblFloor.AutoSize = true;

            txtFloor = new TextBox();
            txtFloor.Location = new Point(110, 62);
            txtFloor.Width = 120;

            Label lblPrice = new Label();
            lblPrice.Text = "Nightly Price:";
            lblPrice.Location = new Point(260, 65);
            lblPrice.AutoSize = true;

            txtPrice = new TextBox();
            txtPrice.Location = new Point(350, 62);
            txtPrice.Width = 150;

            // Oda bakımdaysa rezervasyona kapatılır.
            chkMaintenance = new CheckBox();
            chkMaintenance.Text = "Under maintenance";
            chkMaintenance.Location = new Point(530, 62);
            chkMaintenance.AutoSize = true;

            // Butonlar kullanıcının yetkisine göre açılır.
            Button btnAdd = new Button();
            btnAdd.Text = "Add";
            btnAdd.Location = new Point(25, 105);
            btnAdd.Width = 110;
            btnAdd.Height = 35;
            btnAdd.Enabled = UserSession.CanInsert;
            btnAdd.Click += Add_Click;

            Button btnUpdate = new Button();
            btnUpdate.Text = "Update";
            btnUpdate.Location = new Point(145, 105);
            btnUpdate.Width = 110;
            btnUpdate.Height = 35;
            btnUpdate.Enabled = UserSession.CanUpdate;
            btnUpdate.Click += Update_Click;

            Button btnDelete = new Button();
            btnDelete.Text = "Delete";
            btnDelete.Location = new Point(265, 105);
            btnDelete.Width = 110;
            btnDelete.Height = 35;
            btnDelete.Enabled = UserSession.CanDelete;
            btnDelete.Click += Delete_Click;

            Button btnClear = new Button();
            btnClear.Text = "Clear";
            btnClear.Location = new Point(385, 105);
            btnClear.Width = 110;
            btnClear.Height = 35;
            btnClear.Click += (sender, e) => ClearInputs();

            // Odaların listeleneceği tablo.
            gridRooms = new DataGridView();
            gridRooms.Location = new Point(25, 160);
            gridRooms.Size = new Size(735, 380);
            gridRooms.ReadOnly = true;
            gridRooms.AllowUserToAddRows = false;
            gridRooms.MultiSelect = false;
            gridRooms.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridRooms.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridRooms.SelectionChanged += RoomSelection_Changed;

            Controls.Add(lblRoomNumber);
            Controls.Add(txtRoomNumber);
            Controls.Add(lblRoomType);
            Controls.Add(cmbRoomType);
            Controls.Add(lblFloor);
            Controls.Add(txtFloor);
            Controls.Add(lblPrice);
            Controls.Add(txtPrice);
            Controls.Add(chkMaintenance);
            Controls.Add(btnAdd);
            Controls.Add(btnUpdate);
            Controls.Add(btnDelete);
            Controls.Add(btnClear);
            Controls.Add(gridRooms);

            // Ekran açıldığında oda tiplerini ve odaları getir.
            Shown += (sender, e) =>
            {
                LoadRoomTypes();
                LoadRooms();
            };
        }

        // Oda tiplerini açılır listeye doldurur.
        private void LoadRoomTypes()
        {
            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT RoomTypeId, Name, BasePrice
                    FROM RoomTypes
                    ORDER BY Name;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable types = new DataTable();
                types.Load(reader);

                cmbRoomType.DisplayMember = "Name";
                cmbRoomType.ValueMember = "RoomTypeId";
                cmbRoomType.DataSource = types;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load room types:\n" + ex.Message);
            }
        }

        // Oda listesini veritabanından getirir.
        private void LoadRooms()
        {
            if (!UserSession.CanRead)
            {
                MessageBox.Show("You do not have permission to view rooms.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT
                        r.RoomId,
                        r.RoomTypeId,
                        r.RoomNumber,
                        t.Name AS RoomType,
                        r.FloorNumber,
                        r.NightlyPrice,
                        r.Status
                    FROM Rooms r
                    INNER JOIN RoomTypes t ON t.RoomTypeId = r.RoomTypeId
                    ORDER BY r.RoomNumber;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable rooms = new DataTable();
                rooms.Load(reader);

                gridRooms.DataSource = rooms;
                gridRooms.Columns["RoomId"].Visible = false;
                gridRooms.Columns["RoomTypeId"].Visible = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load rooms:\n" + ex.Message);
            }
        }

        // Oda tipi seçilince fiyat kutusu boşsa tipin fiyatını yazar.
        private void RoomType_Changed(object? sender, EventArgs e)
        {
            if (txtPrice.Text.Trim() != "")
            {
                return;
            }

            if (cmbRoomType.SelectedItem is DataRowView type)
            {
                txtPrice.Text = Convert.ToDecimal(type["BasePrice"]).ToString("0.##");
            }
        }

        // Tabloda oda seçilince bilgilerini kutulara yazar.
        private void RoomSelection_Changed(object? sender, EventArgs e)
        {
            if (gridRooms.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                return;
            }

            txtRoomNumber.Text = Convert.ToString(row["RoomNumber"]);
            txtFloor.Text = Convert.ToString(row["FloorNumber"]);
            txtPrice.Text = Convert.ToDecimal(row["NightlyPrice"]).ToString("0.##");
            cmbRoomType.SelectedValue = Convert.ToInt32(row["RoomTypeId"]);
            chkMaintenance.Checked =
                Convert.ToString(row["Status"]) == "Maintenance";
        }

        // Kutulardaki bilgileri kontrol eder.
        // Hata varsa mesaj gösterir ve false döndürür.
        private bool ReadInputs(out string roomNumber, out object floor, out decimal price)
        {
            roomNumber = txtRoomNumber.Text.Trim();
            floor = DBNull.Value;
            price = 0;

            if (roomNumber == "")
            {
                MessageBox.Show("Please enter a room number.");
                return false;
            }

            if (cmbRoomType.SelectedValue == null)
            {
                MessageBox.Show("Please select a room type.");
                return false;
            }

            // Kat bilgisi boş bırakılabilir.
            if (txtFloor.Text.Trim() != "")
            {
                if (!int.TryParse(txtFloor.Text.Trim(), out int floorNumber))
                {
                    MessageBox.Show("Floor must be a number.");
                    return false;
                }

                floor = floorNumber;
            }

            if (!decimal.TryParse(txtPrice.Text.Trim(), out price) || price < 0)
            {
                MessageBox.Show("Please enter a valid price.");
                return false;
            }

            return true;
        }

        // Yeni oda ekler.
        private void Add_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                MessageBox.Show("You do not have permission to add rooms.");
                return;
            }

            if (!ReadInputs(out string roomNumber, out object floor, out decimal price))
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    INSERT INTO Rooms
                        (RoomTypeId, RoomNumber, FloorNumber, NightlyPrice, Status)
                    VALUES
                        (@typeId, @roomNumber, @floor, @price, @status);
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue("@typeId", cmbRoomType.SelectedValue);
                command.Parameters.AddWithValue("@roomNumber", roomNumber);
                command.Parameters.AddWithValue("@floor", floor);
                command.Parameters.AddWithValue("@price", price);
                command.Parameters.AddWithValue(
                    "@status", chkMaintenance.Checked ? "Maintenance" : "Available"
                );

                command.ExecuteNonQuery();

                MessageBox.Show("Room added.");
                ClearInputs();
                LoadRooms();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                MessageBox.Show("This room number is already in use.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add room:\n" + ex.Message);
            }
        }

        // Seçili odanın bilgilerini günceller.
        private void Update_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanUpdate)
            {
                MessageBox.Show("You do not have permission to update rooms.");
                return;
            }

            if (gridRooms.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a room.");
                return;
            }

            if (!ReadInputs(out string roomNumber, out object floor, out decimal price))
            {
                return;
            }

            // Reserved ve Occupied durumlarını trigger'lar ayarlıyor.
            // Buradan sadece Available / Maintenance arasında geçiş yapılır.
            string status = Convert.ToString(row["Status"]) ?? "Available";
            bool inUse = status == "Reserved" || status == "Occupied";

            if (inUse && chkMaintenance.Checked)
            {
                MessageBox.Show(
                    "This room is reserved or occupied. " +
                    "It cannot be set to maintenance now."
                );
                return;
            }

            if (!inUse)
            {
                status = chkMaintenance.Checked ? "Maintenance" : "Available";
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    UPDATE Rooms
                    SET
                        RoomTypeId = @typeId,
                        RoomNumber = @roomNumber,
                        FloorNumber = @floor,
                        NightlyPrice = @price,
                        Status = @status
                    WHERE RoomId = @roomId;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue("@typeId", cmbRoomType.SelectedValue);
                command.Parameters.AddWithValue("@roomNumber", roomNumber);
                command.Parameters.AddWithValue("@floor", floor);
                command.Parameters.AddWithValue("@price", price);
                command.Parameters.AddWithValue("@status", status);
                command.Parameters.AddWithValue("@roomId", Convert.ToInt32(row["RoomId"]));

                command.ExecuteNonQuery();

                MessageBox.Show("Room updated.");
                LoadRooms();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                MessageBox.Show("This room number is already in use.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update room:\n" + ex.Message);
            }
        }

        // Seçili odayı siler.
        private void Delete_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanDelete)
            {
                MessageBox.Show("You do not have permission to delete rooms.");
                return;
            }

            if (gridRooms.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a room.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Delete room " + row["RoomNumber"] + "?",
                "Delete Room",
                MessageBoxButtons.YesNo
            );

            if (answer != DialogResult.Yes)
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                // Odanın rezervasyonu varsa trg_InsteadOfDelete_Room
                // trigger'ı silmeyi engeller ve hata mesajı döndürür.
                string query = "DELETE FROM Rooms WHERE RoomId = @roomId;";

                using SqlCommand command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue("@roomId", Convert.ToInt32(row["RoomId"]));

                command.ExecuteNonQuery();

                MessageBox.Show("Room deleted.");
                ClearInputs();
                LoadRooms();
            }
            catch (SqlException ex)
            {
                // Trigger'dan gelen mesajı kullanıcıya göster.
                MessageBox.Show(ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete room:\n" + ex.Message);
            }
        }

        // Giriş kutularını temizler.
        private void ClearInputs()
        {
            txtRoomNumber.Clear();
            txtFloor.Clear();
            txtPrice.Clear();
            chkMaintenance.Checked = false;
        }
    }
}
