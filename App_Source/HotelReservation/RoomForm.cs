using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Odaların eklendiği, güncellendiği, silindiği ve listelendiği ekran.
    internal class RoomForm : DirectoryPage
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
            DirectoryTabs("Search rooms","Add room");
            queryBox.PlaceholderText="101 or suite available";
            typeFilter.Items.Add("All types");
            statusFilter.Items.AddRange(new object[]{"All statuses","Available","Occupied","Reserved","Maintenance"});
            floorFilter.Items.Add("All floors");
            typeFilter.SelectedIndex=statusFilter.SelectedIndex=floorFilter.SelectedIndex=0;
            Group(0,4,156,66,false,Field("Search",queryBox),Field("Room type",typeFilter),
                Field("Status",statusFilter),Field("Floor",floorFilter));
            gridRooms = Table("Room directory",0,180,"No matching rooms.");
            Buttons(0,EditButton(),ActionButton("Delete",Delete_Click,UserSession.CanDelete,danger:true),
                ActionButton("Reset filters",(_,_)=>ResetFilters()),ActionButton("Refresh",(_,_)=>LoadRooms()));
            queryBox.TextChanged+=(_,_)=>FilterRooms();
            SearchKeys(queryBox,ResetFilters);
            foreach(var filter in new[]{typeFilter,statusFilter,floorFilter})
                filter.SelectedIndexChanged+=(_,_)=>FilterRooms();

            Group(1,2,180,66,false, Field("Room number", txtRoomNumber), Field("Room type", cmbRoomType),
                Field("Floor", txtFloor), Field("Nightly rate", txtPrice));
            Row(chkMaintenance,26,1);
            EditorActions(gridRooms,Add_Click,Update_Click);

            Finish("Rooms", 960, 630);
            Shown += (_,_) => { if (UserSession.CanRead) { LoadRoomTypes(); LoadRooms(); } };
        }

        // Keep these defaults in sync with Database_Scripts/04_rooms_reservations.sql.
        private const string EnsureRoomTypesSql = """
            INSERT INTO dbo.RoomTypes (Name, Description, Capacity, BasePrice)
            SELECT s.Name, s.Description, s.Capacity, s.BasePrice
            FROM (VALUES
                (N'Single', N'Tek kişilik oda', 1, 1500),
                (N'Double', N'Çift kişilik oda', 2, 2500),
                (N'Suite',  N'Suit oda',         4, 5000)
            ) AS s(Name, Description, Capacity, BasePrice)
            WHERE NOT EXISTS (
                SELECT 1 FROM dbo.RoomTypes AS t WITH (UPDLOCK, HOLDLOCK)
                WHERE t.Name = s.Name
            );
            """;

        private void LoadRoomTypes()
        {
            try
            {
                using SqlConnection connection = Db.Open();

                // A read-only account must never initialize the catalogue.
                if (UserSession.IsAdmin || UserSession.CanInsert)
                {
                    using var ensure = new SqlCommand(EnsureRoomTypesSql, connection);
                    ensure.ExecuteNonQuery();
                }

                string query = @"
                    SELECT RoomTypeId, Name, BasePrice
                    FROM dbo.RoomTypes
                    ORDER BY CASE Name WHEN N'Single' THEN 1 WHEN N'Double' THEN 2
                                       WHEN N'Suite' THEN 3 ELSE 4 END, Name;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable types = new DataTable();
                types.Load(reader);

                cmbRoomType.DisplayMember = "Name";
                cmbRoomType.ValueMember = "RoomTypeId";
                cmbRoomType.DataSource = types;
                typeFilter.Items.RemoveRange(1,typeFilter.Items.Count-1);
                foreach(DataRow type in types.Rows) typeFilter.Items.Add((string)type["Name"]);
                if (types.Rows.Count == 0)
                {
                    HotelNotice.Warning(this, Ui.Turkish
                        ? "Oda tipi bulunamadı. Admin hesabıyla Odalar ekranını açın."
                        : "No room types found. Open Rooms as Admin to initialize them.");
                }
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

                BindRooms(rooms);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load rooms:\n" + ex.Message);
            }
        }

        // Oda tipi seçilince fiyat kutusu boşsa tipin fiyatını yazar.
        private string? suggestedPrice;

        private void RoomType_Changed(object? sender, EventArgs e)
        {
            if (txtPrice.Text.Trim() != "" && txtPrice.Text != suggestedPrice)
            {
                return;
            }

            if (cmbRoomType.SelectedItem is DataRowView type)
            {
                suggestedPrice = Convert.ToDecimal(type["BasePrice"]).ToString("0.##");
                txtPrice.Text = suggestedPrice;
            }
        }

        private readonly TextBox queryBox = Input(128);
        private readonly DeskChoice typeFilter = Choice(), statusFilter = Choice(), floorFilter = Choice();
        private DataTable? directory;
        private bool filtering;

        private void ResetFilters()
        {
            filtering=true;
            queryBox.Clear();
            typeFilter.SelectedIndex=statusFilter.SelectedIndex=floorFilter.SelectedIndex=0;
            filtering=false;
            FilterRooms();
        }

        private void BindRooms(DataTable rooms)
        {
            directory=rooms;
            filtering=true;
            string old=floorFilter.Text;
            floorFilter.SelectedIndex=-1;
            floorFilter.Items.Clear();
            floorFilter.Items.Add("All floors");
            foreach(int floor in rooms.AsEnumerable().Where(r=>!r.IsNull("FloorNumber"))
                .Select(r=>Convert.ToInt32(r["FloorNumber"])).Distinct().OrderBy(x=>x))
                floorFilter.Items.Add(floor.ToString());
            floorFilter.SelectedIndex=Math.Max(0,floorFilter.Items.IndexOf(old));
            filtering=false;
            FilterRooms();
        }

        private void FilterRooms()
        {
            if(filtering || directory==null) return;
            var words=Terms(queryBox);
            var filtered=directory.Clone();
            foreach(DataRow row in directory.Rows)
            {
                var kind=(string)row["RoomType"];
                var state=(string)row["Status"];
                if(typeFilter.SelectedIndex>0 && typeFilter.Text!=kind ||
                   statusFilter.SelectedIndex>0 && statusFilter.Text!=state ||
                   floorFilter.SelectedIndex>0 && floorFilter.Text!=row["FloorNumber"].ToString()) continue;
                var text=Fold($"{row["RoomNumber"]} {kind} {Ui.TurkishText(kind)} {state} {Ui.TurkishText(state)}");
                if(words.All(w=>text.Contains(w,StringComparison.Ordinal))) filtered.ImportRow(row);
            }
            gridRooms.DataSource=filtered;
            gridRooms.Columns["RoomId"].Visible=gridRooms.Columns["RoomTypeId"].Visible=false;
            gridRooms.CurrentCell=null;
            gridRooms.ClearSelection();
        }

        protected override Action CaptureDraft()
        {
            var draft=(txtRoomNumber.Text,txtFloor.Text,txtPrice.Text,cmbRoomType.SelectedIndex,chkMaintenance.Checked,suggestedPrice);
            return ()=>{
                cmbRoomType.SelectedIndex=draft.Item4;
                txtRoomNumber.Text=draft.Item1;
                txtFloor.Text=draft.Item2;
                txtPrice.Text=draft.Item3;
                chkMaintenance.Checked=draft.Item5;
                suggestedPrice=draft.Item6;
            };
        }

        protected override void FillEditor(DataRowView row)
        {

            txtRoomNumber.Text = Convert.ToString(row["RoomNumber"]);
            txtFloor.Text = Convert.ToString(row["FloorNumber"]);
            suggestedPrice = null;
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
                ResetFilters();
                ToList();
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

            if (EditingRow is not DataRowView row)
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
                ToList();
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

            if (gridRooms.SelectedRows.Count == 0 || gridRooms.SelectedRows[0].DataBoundItem is not DataRowView row)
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
        protected override void ClearInputs()
        {
            txtRoomNumber.Clear();
            txtFloor.Clear();
            suggestedPrice = null;
            cmbRoomType.SelectedIndex = -1;
            txtPrice.Clear();
            chkMaintenance.Checked = false;
        }
    }
}
