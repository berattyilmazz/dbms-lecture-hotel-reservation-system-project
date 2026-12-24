using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Odaların eklendiği, güncellendiği, silindiği ve listelendiği ekran.
    internal class RoomForm : DeskForm
    {
        private TextBox txtRoomNumber;
        private DeskChoice cmbRoomType;
        private TextBox txtFloor;
        private TextBox txtPrice;
        private CheckBox chkMaintenance;
        private DataGridView gridRooms;

        public RoomForm()
        {
            txtRoomNumber = Input(20);
            cmbRoomType = Choice();
            txtFloor = Input();
            txtPrice = Input();
            chkMaintenance = Check("Under maintenance");
            cmbRoomType.SelectedIndexChanged += RoomType_Changed;
            Fields(4, Field("Room number", txtRoomNumber), Field("Room type", cmbRoomType),
                Field("Floor", txtFloor), Field("Nightly rate", txtPrice));
            Row(chkMaintenance, 26);
            Actions(ActionButton("Add room", Add_Click, UserSession.CanInsert, true),
                ActionButton("Update", Update_Click, UserSession.CanUpdate),
                ActionButton("Delete", Delete_Click, UserSession.CanDelete, danger:true),
                ActionButton("Clear", (_,_) => ClearInputs()));
            gridRooms = Table("Room directory", empty:"No rooms to display.");
            gridRooms.CurrentCellChanged += RoomSelection_Changed;
            Finish("Rooms", 960, 630);
            Shown += (_,_) => { if (UserSession.CanRead) { LoadRoomTypes(); LoadRooms(); } };
        }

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
                HotelNotice.Error(this, "Could not load room types:\n" + ex.Message);
            }
        }

        // Oda listesini veritabanından getirir.
        private void LoadRooms()
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to view rooms.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT
                        r.RoomNumber,
                        t.Name AS RoomType,
                        r.FloorNumber,
                        r.NightlyPrice,
                        r.Status,
                        r.RoomId,
                        r.RoomTypeId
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
                HotelNotice.Error(this, "Could not load rooms:\n" + ex.Message);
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
                HotelNotice.Warning(this, "Please enter a room number.");
                return false;
            }

            if (cmbRoomType.SelectedValue == null)
            {
                HotelNotice.Warning(this, "Please select a room type.");
                return false;
            }

            // Kat bilgisi boş bırakılabilir.
            if (txtFloor.Text.Trim() != "")
            {
                if (!int.TryParse(txtFloor.Text.Trim(), out int floorNumber))
                {
                    HotelNotice.Warning(this, "Floor must be a number.");
                    return false;
                }

                floor = floorNumber;
            }

            if (!decimal.TryParse(txtPrice.Text.Trim(), out price) || price < 0)
            {
                HotelNotice.Warning(this, "Please enter a valid price.");
                return false;
            }

            return true;
        }

        // Yeni oda ekler.
        private void Add_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                HotelNotice.Warning(this, "You do not have permission to add rooms.");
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

                HotelNotice.Success(this, "Room added.");
                ClearInputs();
                LoadRooms();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                HotelNotice.Warning(this, "This room number is already in use.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not add room:\n" + ex.Message);
            }
        }

        // Seçili odanın bilgilerini günceller.
        private void Update_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanUpdate)
            {
                HotelNotice.Warning(this, "You do not have permission to update rooms.");
                return;
            }

            if (gridRooms.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a room.");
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
                HotelNotice.Warning(this, "This room is reserved or occupied. " +
                    "It cannot be set to maintenance now.");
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

                HotelNotice.Success(this, "Room updated.");
                LoadRooms();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                HotelNotice.Warning(this, "This room number is already in use.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update room:\n" + ex.Message);
            }
        }

        // Seçili odayı siler.
        private void Delete_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanDelete)
            {
                HotelNotice.Warning(this, "You do not have permission to delete rooms.");
                return;
            }

            if (gridRooms.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a room.");
                return;
            }

            DialogResult answer = HotelNotice.Confirm(this, "Delete room " + row["RoomNumber"] + "?", "Delete Room", "Delete");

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

                HotelNotice.Success(this, "Room deleted.");
                ClearInputs();
                LoadRooms();
            }
            catch (SqlException ex)
            {
                // Trigger'dan gelen mesajı kullanıcıya göster.
                HotelNotice.Error(this, ex.Message);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not delete room:\n" + ex.Message);
            }
        }

        // Giriş kutularını temizler.
        private void ClearInputs()
        {
            gridRooms.CurrentCell=null; gridRooms.ClearSelection(); txtRoomNumber.Clear();
            txtFloor.Clear();
            txtPrice.Clear();
            chkMaintenance.Checked = false;
        }
    }
}




