using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Müşterilerin eklendiği, güncellendiği, silindiği ve listelendiği ekran.
    // Dosyadan içe aktarma ve dosyaya dışa aktarma da buradan yapılır.
    internal class CustomerForm : DirectoryPage
    {
        private TextBox txtFirstName;
        private TextBox txtLastName;
        private TextBox txtNationalId;
        private TextBox txtPassportNo;
        private TextBox txtPhone;
        private TextBox txtEmail;
        private TextBox txtSearch;
        private DataGridView gridCustomers;


        public CustomerForm()
        {
            txtFirstName = Input(100);
            txtLastName = Input(100);
            txtPhone = Input(30);
            txtNationalId = Input(11);
            txtPassportNo = Input(30);
            txtEmail = Input(254);
            txtSearch = Input(100);
            DirectoryTabs("Search customers","Add customer");
            txtSearch.PlaceholderText="Name, ID, passport, phone or email";
            Group(0,1,152,66,false,Field("Search customers",txtSearch));
            gridCustomers=Table("Customer directory",0,180,"No matching customers.");
            txtSearch.TextChanged+=(_,_)=>FilterCustomers();
            SearchKeys(txtSearch,txtSearch.Clear);
            Buttons(0,EditButton(),ActionButton("Delete",Delete_Click,UserSession.CanDelete,danger:true),
                ActionButton("Clear",(_,_)=>txtSearch.Clear()), ActionButton("Refresh",(_,_)=>LoadCustomers()));
            Buttons(0,ActionButton("Import customers",Import_Click,UserSession.CanInsert),
                ActionButton("Export customers",ExportCustomers_Click,UserSession.CanRead),
                ActionButton("Export reservations",ExportReservations_Click,UserSession.CanRead));
            Group(1,3,166,66,false, Field("First name",txtFirstName), Field("Last name",txtLastName), Field("Phone",txtPhone),
                Field("National ID",txtNationalId), Field("Passport number",txtPassportNo), Field("Email",txtEmail));
            EditorActions(gridCustomers,Add_Click,Update_Click);

            Finish("Customers",1080,740);
            Shown+=(_,_)=>LoadCustomers();
        }

        private void LoadCustomers()
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to view customers.");
                return;
            }

            try
            {
                directory=GetCustomers("");
                FilterCustomers();
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load customers:\n" + ex.Message);
            }
        }

        // Müşterileri veritabanından okur. Arama metni boşsa hepsi gelir.
        private static DataTable GetCustomers(string search)
        {
            using SqlConnection connection = Db.Open();

            // CHARINDEX, aranan metin bulunamazsa 0 döndürür.
            string query = @"
                SELECT
                    CustomerId,
                    FirstName,
                    LastName,
                    NationalId,
                    PassportNo,
                    Phone,
                    Email,
                    CreatedAt
                FROM Customers
                WHERE @search = N''
                   OR CHARINDEX(@search, FirstName + N' ' + LastName) > 0
                   OR CHARINDEX(@search, NationalId) > 0
                   OR CHARINDEX(@search, PassportNo) > 0
                ORDER BY LastName, FirstName;
            ";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@search", search);

            using SqlDataReader reader = command.ExecuteReader();

            DataTable customers = new DataTable();
            customers.Load(reader);
            return customers;
        }

        private DataTable? directory;

        private void FilterCustomers()
        {
            if(directory==null) return;
            var words=Terms(txtSearch);
            var filtered=directory.Clone();
            foreach(DataRow row in directory.Rows)
            {
                string text=Fold($"{row["FirstName"]} {row["LastName"]} {row["NationalId"]} {row["PassportNo"]} {row["Phone"]} {row["Email"]}");
                string phone=new string(row["Phone"].ToString()!.Where(char.IsDigit).ToArray());
                if(words.All(w=>text.Contains(w,StringComparison.Ordinal)||phone.Contains(w,StringComparison.Ordinal)))
                    filtered.ImportRow(row);
            }
            gridCustomers.DataSource=filtered;
            gridCustomers.Columns["CustomerId"].Visible=false;
            gridCustomers.CurrentCell=null;
            gridCustomers.ClearSelection();
        }

        protected override Action CaptureDraft()
        {
            var fields=new[]{txtFirstName,txtLastName,txtPhone,txtNationalId,txtPassportNo,txtEmail};
            var values=fields.Select(f=>f.Text).ToArray();
            return ()=>{for(int i=0;i<fields.Length;i++)fields[i].Text=values[i];};
        }

        protected override void FillEditor(DataRowView row)
        {

            txtFirstName.Text = Convert.ToString(row["FirstName"]);
            txtLastName.Text = Convert.ToString(row["LastName"]);
            txtNationalId.Text = Convert.ToString(row["NationalId"]);
            txtPassportNo.Text = Convert.ToString(row["PassportNo"]);
            txtPhone.Text = Convert.ToString(row["Phone"]);
            txtEmail.Text = Convert.ToString(row["Email"]);
        }

        // Kutulardaki bilgileri kontrol eder.
        // Hata varsa mesaj gösterir ve false döndürür.
        private bool CheckInputs()
        {
            if (txtFirstName.Text.Trim() == "" || txtLastName.Text.Trim() == "")
            {
                HotelNotice.Warning(this, "Please enter the first name and last name.");
                return false;
            }

            string nationalId = txtNationalId.Text.Trim();

            if (nationalId == "" && txtPassportNo.Text.Trim() == "")
            {
                HotelNotice.Warning(this, "Please enter a national ID or a passport number.");
                return false;
            }

            if (nationalId != "" &&
                (nationalId.Length != 11 || !nationalId.All(char.IsAsciiDigit)))
            {
                HotelNotice.Warning(this, "National ID must be 11 digits.");
                return false;
            }

            return true;
        }

        // Kutulardaki bilgileri sorguya parametre olarak ekler.
        private void AddCustomerParameters(SqlCommand command)
        {
            command.Parameters.AddWithValue("@firstName", txtFirstName.Text.Trim());
            command.Parameters.AddWithValue("@lastName", txtLastName.Text.Trim());
            command.Parameters.AddWithValue("@nationalId", ValueOrNull(txtNationalId));
            command.Parameters.AddWithValue("@passportNo", ValueOrNull(txtPassportNo));
            command.Parameters.AddWithValue("@phone", ValueOrNull(txtPhone));
            command.Parameters.AddWithValue("@email", ValueOrNull(txtEmail));
        }

        // Boş kutular veritabanına NULL olarak yazılır.
        private static object ValueOrNull(TextBox textBox)
        {
            string value = textBox.Text.Trim();
            return value == "" ? DBNull.Value : value;
        }

        // Yeni müşteri ekler.
        private void Add_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                HotelNotice.Warning(this, "You do not have permission to add customers.");
                return;
            }

            if (!CheckInputs())
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    INSERT INTO Customers
                        (FirstName, LastName, NationalId, PassportNo, Phone, Email)
                    VALUES
                        (@firstName, @lastName, @nationalId, @passportNo, @phone, @email);
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                AddCustomerParameters(command);
                command.ExecuteNonQuery();

                HotelNotice.Success(this, "Customer added.");
                ClearInputs();
                txtSearch.Clear();
                RefreshAfterChange();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                HotelNotice.Warning(this, "This national ID or passport number is already registered.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not add customer:\n" + ex.Message);
            }
        }

        // Seçili müşterinin bilgilerini günceller.
        private void Update_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanUpdate)
            {
                HotelNotice.Warning(this, "You do not have permission to update customers.");
                return;
            }

            if (EditingRow is not DataRowView selected)
            {
                HotelNotice.Warning(this, "Please select a customer.");
                return;
            }

            if (!CheckInputs())
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    UPDATE Customers
                    SET
                        FirstName = @firstName,
                        LastName = @lastName,
                        NationalId = @nationalId,
                        PassportNo = @passportNo,
                        Phone = @phone,
                        Email = @email
                    WHERE CustomerId = @customerId;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                AddCustomerParameters(command);
                command.Parameters.AddWithValue("@customerId", selected["CustomerId"]);

                // 0 satır değiştiyse müşteri bu arada silinmiş demektir.
                int changedRows = command.ExecuteNonQuery();

                if (changedRows == 0) HotelNotice.Warning(this, "Customer not found."); else HotelNotice.Success(this, "Customer updated.");
                RefreshAfterChange();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                HotelNotice.Warning(this, "This national ID or passport number is already registered.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update customer:\n" + ex.Message);
            }
        }

        // Seçili müşteriyi arşive taşır ve siler.
        private void Delete_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanDelete)
            {
                HotelNotice.Warning(this, "You do not have permission to delete customers.");
                return;
            }

            if (gridCustomers.SelectedRows.Count == 0 ||
                gridCustomers.SelectedRows[0].DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a customer.");
                return;
            }

            // Kutular değiştirilmiş olabilir, adı tablodan alıyoruz.
            DialogResult answer = HotelNotice.Confirm(this, "Delete " + row["FirstName"] + " " + row["LastName"] + "?\n" +
                "Past reservations of this customer will also be archived and deleted.", "Delete Customer", "Delete");

            if (answer != DialogResult.Yes)
            {
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                // Arşivleme ve silme sp_DeleteCustomer içinde yapılıyor.
                using SqlCommand command =
                    new SqlCommand("sp_DeleteCustomer", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@CustomerId", row["CustomerId"]);
                command.Parameters.AddWithValue("@DeletedBy", UserSession.UserName);
                command.ExecuteNonQuery();

                HotelNotice.Success(this, "Customer deleted and archived.");
                RefreshAfterChange();
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                HotelNotice.Error(this, ex.Message);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not delete customer:\n" + ex.Message);
            }
        }

        // Dosyadaki müşterileri doğrudan Customers tablosuna kaydeder.
        private void Import_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                HotelNotice.Warning(this, "You do not have permission to import customers.");
                return;
            }

            using OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = Ui.T("Import customers");
            dialog.Filter =
                Ui.Turkish ? "Müşteri dosyaları (*.xlsx;*.csv;*.txt)|*.xlsx;*.csv;*.txt" : "Customer files (*.xlsx;*.csv;*.txt)|*.xlsx;*.csv;*.txt";

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                ImportResult result = CustomerFileService.Import(dialog.FileName);

                string message =
                    "Added: " + result.AddedCount +
                    "\nSkipped: " + result.SkippedLines.Count;

                // Çok fazla satır atlandıysa sadece ilk 15 tanesini göster.
                if (result.SkippedLines.Count > 0)
                {
                    message += "\n\n" +
                        string.Join("\n", result.SkippedLines.Take(15));
                }

                if (result.SkippedLines.Count > 15)
                {
                    message += "\n...";
                }

                if (result.SkippedLines.Count > 0) HotelNotice.Warning(this, message); else HotelNotice.Success(this, message);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not import customers:\n" + ex.Message);
            }

            // Hata olsa bile o ana kadar eklenen satırlar görünsün.
            RefreshAfterChange();
        }

        // Bütün müşterileri dosyaya kaydeder.
        private void ExportCustomers_Click(object? sender, EventArgs e)
        {
            ExportToFile("Customers", () => GetCustomers(""));
        }

        // Bütün rezervasyonları dosyaya kaydeder.
        private void ExportReservations_Click(object? sender, EventArgs e)
        {
            ExportToFile("Reservations", GetReservations);
        }

        // Rezervasyonları müşteri ve oda bilgisiyle birlikte okur.
        private static DataTable GetReservations()
        {
            using SqlConnection connection = Db.Open();

            string query = @"
                SELECT
                    r.ReservationId,
                    c.FirstName,
                    c.LastName,
                    ro.RoomNumber,
                    r.CheckInDate,
                    r.CheckOutDate,
                    r.TotalAmount,
                    r.Status
                FROM Reservations r
                INNER JOIN Customers c ON c.CustomerId = r.CustomerId
                INNER JOIN Rooms ro ON ro.RoomId = r.RoomId
                ORDER BY r.ReservationId;
            ";

            using SqlCommand command = new SqlCommand(query, connection);
            using SqlDataReader reader = command.ExecuteReader();

            DataTable reservations = new DataTable();
            reservations.Load(reader);
            return reservations;
        }

        // Dosya yolunu sorar ve verilen tabloyu dosyaya yazar.
        private void ExportToFile(string name, Func<DataTable> getTable)
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to export data.");
                return;
            }

            using SaveFileDialog dialog = new SaveFileDialog();
            dialog.Title = Ui.T("Export " + name.ToLowerInvariant());
            dialog.Filter =
                (Ui.Turkish ? "Excel dosyası (*.xlsx)|*.xlsx|" : "Excel file (*.xlsx)|*.xlsx|") +
                (Ui.Turkish ? "CSV dosyası (*.csv)|*.csv|" : "CSV file (*.csv)|*.csv|") +
                (Ui.Turkish ? "Metin dosyası (*.txt)|*.txt" : "Text file (*.txt)|*.txt");

            // Uzantıyı, seçilen dosya türüne göre pencere kendisi ekler.
            dialog.FileName = name;

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                DataTable table = getTable();
                CustomerFileService.Export(table, dialog.FileName);
                HotelNotice.Success(this, table.Rows.Count + " rows exported.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not export data:\n" + ex.Message);
            }
        }

        // Ekleme, güncelleme ve silmeden sonra ekranı yeniler.
        // Okuma yetkisi olmayan kullanıcıda liste yüklenmez.
        private void RefreshAfterChange()
        {
            ToList();

            if (UserSession.CanRead)
            {
                LoadCustomers();
            }
        }

        // Giriş kutularını ve tablodaki seçimi temizler.
        protected override void ClearInputs()
        {


            txtFirstName.Clear();
            txtLastName.Clear();
            txtNationalId.Clear();
            txtPassportNo.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
        }
    }
}
