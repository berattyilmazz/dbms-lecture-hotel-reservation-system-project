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
    internal class CustomerForm : Form
    {
        private TextBox txtFirstName;
        private TextBox txtLastName;
        private TextBox txtNationalId;
        private TextBox txtPassportNo;
        private TextBox txtPhone;
        private TextBox txtEmail;
        private TextBox txtSearch;
        private DataGridView gridCustomers;

        // Tabloda seçili müşterinin numarası. 0 = seçili müşteri yok.
        private int selectedCustomerId = 0;

        public CustomerForm()
        {
            Text = "Customer Management";
            Size = new Size(900, 640);
            StartPosition = FormStartPosition.CenterParent;

            // Müşteri bilgileri.
            txtFirstName = AddInput("First Name:", 25, 25, 100);
            txtLastName = AddInput("Last Name:", 310, 25, 100);
            txtPhone = AddInput("Phone:", 595, 25, 30);
            txtNationalId = AddInput("National ID:", 25, 65, 11);
            txtPassportNo = AddInput("Passport No:", 310, 65, 30);
            txtEmail = AddInput("Email:", 595, 65, 254);

            // Butonlar kullanıcının yetkisine göre açılır.
            Button btnAdd = AddButton("Add", 25, 105, UserSession.CanInsert);
            btnAdd.Click += Add_Click;

            Button btnUpdate = AddButton("Update", 145, 105, UserSession.CanUpdate);
            btnUpdate.Click += Update_Click;

            Button btnDelete = AddButton("Delete", 265, 105, UserSession.CanDelete);
            btnDelete.Click += Delete_Click;

            Button btnClear = AddButton("Clear", 385, 105, true);
            btnClear.Click += (sender, e) => ClearInputs();

            // Arama.
            txtSearch = AddInput("Search:", 25, 160, 100);

            Button btnSearch = AddButton("Search", 310, 153, UserSession.CanRead);
            btnSearch.Click += (sender, e) => LoadCustomers();

            // Arama kutusunda Enter'a basınca da ara.
            txtSearch.KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    LoadCustomers();
                }
            };

            // Müşterilerin listeleneceği tablo.
            gridCustomers = new DataGridView();
            gridCustomers.Location = new Point(25, 200);
            gridCustomers.Size = new Size(835, 335);
            gridCustomers.ReadOnly = true;
            gridCustomers.AllowUserToAddRows = false;
            gridCustomers.MultiSelect = false;
            gridCustomers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridCustomers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridCustomers.SelectionChanged += CustomerSelection_Changed;
            Controls.Add(gridCustomers);

            // Dosya işlemleri.
            Button btnImport =
                AddButton("Import Customers", 25, 550, UserSession.CanInsert);
            btnImport.Width = 170;
            btnImport.Click += Import_Click;

            Button btnExportCustomers =
                AddButton("Export Customers", 205, 550, UserSession.CanRead);
            btnExportCustomers.Width = 170;
            btnExportCustomers.Click += ExportCustomers_Click;

            Button btnExportReservations =
                AddButton("Export Reservations", 385, 550, UserSession.CanRead);
            btnExportReservations.Width = 170;
            btnExportReservations.Click += ExportReservations_Click;

            // Ekran açıldığında müşterileri getir.
            Shown += (sender, e) => LoadCustomers();
        }

        // Bir etiket ve yanına bir giriş kutusu ekler.
        private TextBox AddInput(string labelText, int x, int y, int maxLength)
        {
            Label label = new Label();
            label.Text = labelText;
            label.Location = new Point(x, y);
            label.AutoSize = true;

            TextBox textBox = new TextBox();
            textBox.Location = new Point(x + 90, y - 3);
            textBox.Width = 175;
            textBox.MaxLength = maxLength;

            Controls.Add(label);
            Controls.Add(textBox);
            return textBox;
        }

        // Ekrana bir buton ekler.
        private Button AddButton(string text, int x, int y, bool enabled)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(x, y);
            button.Width = 110;
            button.Height = 35;
            button.Enabled = enabled;

            Controls.Add(button);
            return button;
        }

        // Müşteri listesini getirir. Arama kutusu doluysa filtreler.
        private void LoadCustomers()
        {
            if (!UserSession.CanRead)
            {
                MessageBox.Show("You do not have permission to view customers.");
                return;
            }

            try
            {
                gridCustomers.DataSource = GetCustomers(txtSearch.Text.Trim());
                gridCustomers.Columns["CustomerId"].Visible = false;

                // İlk satır otomatik seçilmesin, kutular boş başlasın.
                ClearInputs();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load customers:\n" + ex.Message);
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

        // Tabloda müşteri seçilince bilgilerini kutulara yazar.
        private void CustomerSelection_Changed(object? sender, EventArgs e)
        {
            if (gridCustomers.SelectedRows.Count == 0 ||
                gridCustomers.SelectedRows[0].DataBoundItem is not DataRowView row)
            {
                selectedCustomerId = 0;
                return;
            }

            selectedCustomerId = Convert.ToInt32(row["CustomerId"]);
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
                MessageBox.Show("Please enter the first name and last name.");
                return false;
            }

            string nationalId = txtNationalId.Text.Trim();

            if (nationalId == "" && txtPassportNo.Text.Trim() == "")
            {
                MessageBox.Show("Please enter a national ID or a passport number.");
                return false;
            }

            if (nationalId != "" &&
                (nationalId.Length != 11 || !nationalId.All(char.IsAsciiDigit)))
            {
                MessageBox.Show("National ID must be 11 digits.");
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
                MessageBox.Show("You do not have permission to add customers.");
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

                MessageBox.Show("Customer added.");
                RefreshAfterChange();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                MessageBox.Show(
                    "This national ID or passport number is already registered."
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add customer:\n" + ex.Message);
            }
        }

        // Seçili müşterinin bilgilerini günceller.
        private void Update_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanUpdate)
            {
                MessageBox.Show("You do not have permission to update customers.");
                return;
            }

            if (selectedCustomerId == 0)
            {
                MessageBox.Show("Please select a customer.");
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
                command.Parameters.AddWithValue("@customerId", selectedCustomerId);

                // 0 satır değiştiyse müşteri bu arada silinmiş demektir.
                int changedRows = command.ExecuteNonQuery();

                MessageBox.Show(
                    changedRows == 0 ? "Customer not found." : "Customer updated."
                );
                RefreshAfterChange();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                MessageBox.Show(
                    "This national ID or passport number is already registered."
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update customer:\n" + ex.Message);
            }
        }

        // Seçili müşteriyi arşive taşır ve siler.
        private void Delete_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanDelete)
            {
                MessageBox.Show("You do not have permission to delete customers.");
                return;
            }

            if (selectedCustomerId == 0 ||
                gridCustomers.SelectedRows[0].DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a customer.");
                return;
            }

            // Kutular değiştirilmiş olabilir, adı tablodan alıyoruz.
            DialogResult answer = MessageBox.Show(
                "Delete " + row["FirstName"] + " " + row["LastName"] + "?\n" +
                "Past reservations of this customer will also be archived and deleted.",
                "Delete Customer",
                MessageBoxButtons.YesNo
            );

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
                command.Parameters.AddWithValue("@CustomerId", selectedCustomerId);
                command.Parameters.AddWithValue("@DeletedBy", UserSession.UserName);
                command.ExecuteNonQuery();

                MessageBox.Show("Customer deleted and archived.");
                RefreshAfterChange();
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                MessageBox.Show(ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete customer:\n" + ex.Message);
            }
        }

        // Dosyadaki müşterileri doğrudan Customers tablosuna kaydeder.
        private void Import_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanInsert)
            {
                MessageBox.Show("You do not have permission to import customers.");
                return;
            }

            using OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "Import Customers";
            dialog.Filter =
                "Customer files (*.xlsx;*.csv;*.txt)|*.xlsx;*.csv;*.txt";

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

                MessageBox.Show(message, "Import Customers");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not import customers:\n" + ex.Message);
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
                MessageBox.Show("You do not have permission to export data.");
                return;
            }

            using SaveFileDialog dialog = new SaveFileDialog();
            dialog.Title = "Export " + name;
            dialog.Filter =
                "Excel file (*.xlsx)|*.xlsx|" +
                "CSV file (*.csv)|*.csv|" +
                "Text file (*.txt)|*.txt";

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
                MessageBox.Show(table.Rows.Count + " rows exported.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not export data:\n" + ex.Message);
            }
        }

        // Ekleme, güncelleme ve silmeden sonra ekranı yeniler.
        // Okuma yetkisi olmayan kullanıcıda liste yüklenmez.
        private void RefreshAfterChange()
        {
            ClearInputs();

            if (UserSession.CanRead)
            {
                LoadCustomers();
            }
        }

        // Giriş kutularını ve tablodaki seçimi temizler.
        private void ClearInputs()
        {
            gridCustomers.ClearSelection();
            selectedCustomerId = 0;

            txtFirstName.Clear();
            txtLastName.Clear();
            txtNationalId.Clear();
            txtPassportNo.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
        }
    }
}
