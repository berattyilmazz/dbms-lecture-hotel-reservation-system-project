using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Admin kullanıcısının hesapları ve yetkileri yönettiği ekran.
    internal class AdminForm : Form
    {
        private TextBox txtUserName;
        private TextBox txtPassword;
        private DataGridView gridUsers;

        private CheckBox chkRead;
        private CheckBox chkInsert;
        private CheckBox chkUpdate;
        private CheckBox chkDelete;

        public AdminForm()
        {
            // Bu ekran yalnızca Admin tarafından açılabilir.
            if (!UserSession.IsAdmin)
            {
                throw new InvalidOperationException(
                    "Only Admin can manage users."
                );
            }

            Text = "User Management";
            Size = new Size(800, 600);
            StartPosition = FormStartPosition.CenterParent;

            // Yeni kullanıcı bilgileri.
            Label lblUserName = new Label();
            lblUserName.Text = "Username:";
            lblUserName.Location = new Point(25, 25);
            lblUserName.AutoSize = true;

            txtUserName = new TextBox();
            txtUserName.Location = new Point(110, 22);
            txtUserName.Width = 180;
            txtUserName.MaxLength = 100;

            Label lblPassword = new Label();
            lblPassword.Text = "Password:";
            lblPassword.Location = new Point(310, 25);
            lblPassword.AutoSize = true;

            txtPassword = new TextBox();
            txtPassword.Location = new Point(390, 22);
            txtPassword.Width = 180;
            txtPassword.MaxLength = 128;
            txtPassword.UseSystemPasswordChar = true;

            Button btnAdd = new Button();
            btnAdd.Text = "Add User";
            btnAdd.Location = new Point(590, 20);
            btnAdd.Width = 130;
            btnAdd.Height = 35;
            btnAdd.Click += AddUser_Click;

            // Seçilen kullanıcının yetkileri.
            chkRead = new CheckBox();
            chkRead.Text = "Read";
            chkRead.Location = new Point(25, 75);

            chkInsert = new CheckBox();
            chkInsert.Text = "Insert";
            chkInsert.Location = new Point(130, 75);

            chkUpdate = new CheckBox();
            chkUpdate.Text = "Update";
            chkUpdate.Location = new Point(235, 75);

            chkDelete = new CheckBox();
            chkDelete.Text = "Delete";
            chkDelete.Location = new Point(340, 75);

            Button btnSave = new Button();
            btnSave.Text = "Save Permissions";
            btnSave.Location = new Point(475, 70);
            btnSave.Width = 150;
            btnSave.Height = 35;
            btnSave.Click += SavePermissions_Click;

            // Kullanıcıların listeleneceği tablo.
            gridUsers = new DataGridView();
            gridUsers.Location = new Point(25, 120);
            gridUsers.Size = new Size(720, 380);
            gridUsers.ReadOnly = true;
            gridUsers.AllowUserToAddRows = false;
            gridUsers.MultiSelect = false;
            gridUsers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridUsers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridUsers.SelectionChanged += UserSelection_Changed;

            Controls.Add(lblUserName);
            Controls.Add(txtUserName);
            Controls.Add(lblPassword);
            Controls.Add(txtPassword);
            Controls.Add(btnAdd);

            Controls.Add(chkRead);
            Controls.Add(chkInsert);
            Controls.Add(chkUpdate);
            Controls.Add(chkDelete);
            Controls.Add(btnSave);
            Controls.Add(gridUsers);

            // Ekran açıldığında kullanıcıları listele.
            Shown += (sender, e) => LoadUsers();
        }

        // Kullanıcı listesini veritabanından getirir.
        private void LoadUsers()
        {
            try
            {
                if (!UserSession.IsAdmin)
                {
                    MessageBox.Show("Only Admin can manage users.");
                    return;
                }

                using SqlConnection connection = Db.Open();

                string query = @"
                    SELECT
                        UserId,
                        UserName,
                        CanRead,
                        CanInsert,
                        CanUpdate,
                        CanDelete
                    FROM AppUsers
                    ORDER BY UserName;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable users = new DataTable();
                users.Load(reader);

                gridUsers.DataSource = users;
                gridUsers.Columns["UserId"].Visible = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load users:\n" + ex.Message);
            }
        }

        // Yeni bir kullanıcı oluşturur.
        private void AddUser_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                MessageBox.Show("Only Admin can manage users.");
                return;
            }

            string userName = txtUserName.Text.Trim();
            string password = txtPassword.Text;

            if (userName == "")
            {
                MessageBox.Show("Please enter a username.");
                return;
            }

            if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            {
                MessageBox.Show(
                    "Password must be at least 10 characters long."
                );
                return;
            }

            try
            {
                // Parolayı düz metin olarak kaydetmek yerine özet oluştur.
                var passwordInfo = PasswordHelper.CreatePassword(password);

                using SqlConnection connection = Db.Open();

                string query = @"
                    INSERT INTO AppUsers
                    (
                        UserName,
                        PasswordHash,
                        PasswordSalt,
                        PasswordIterations
                    )
                    VALUES (@userName, @hash, @salt, @iterations);
                ";

                using SqlCommand command = new SqlCommand(query, connection);

                // Kullanıcı bilgilerini sorguya parametre olarak ekle.
                command.Parameters.Add(
                    "@userName", SqlDbType.NVarChar, 100
                ).Value = userName;

                command.Parameters.Add(
                    "@hash", SqlDbType.VarBinary, 32
                ).Value = passwordInfo.Hash;

                command.Parameters.Add(
                    "@salt", SqlDbType.VarBinary, 16
                ).Value = passwordInfo.Salt;

                command.Parameters.Add(
                    "@iterations", SqlDbType.Int
                ).Value = passwordInfo.Iterations;

                command.ExecuteNonQuery();

                txtUserName.Clear();
                txtPassword.Clear();

                MessageBox.Show(
                    "User created. Select the user to set permissions."
                );

                LoadUsers();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                MessageBox.Show("This username is already in use.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not create user:\n" + ex.Message);
            }
        }

        // Tabloda kullanıcı seçilince mevcut yetkilerini gösterir.
        private void UserSelection_Changed(object? sender, EventArgs e)
        {
            if (gridUsers.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                return;
            }

            chkRead.Checked = Convert.ToBoolean(row["CanRead"]);
            chkInsert.Checked = Convert.ToBoolean(row["CanInsert"]);
            chkUpdate.Checked = Convert.ToBoolean(row["CanUpdate"]);
            chkDelete.Checked = Convert.ToBoolean(row["CanDelete"]);
        }

        // Seçili kullanıcının yetkilerini günceller.
        private void SavePermissions_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                MessageBox.Show("Only Admin can manage users.");
                return;
            }

            if (gridUsers.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                MessageBox.Show("Please select a user.");
                return;
            }

            string userName = Convert.ToString(row["UserName"]) ?? "";

            // Admin hesabının yetkileri bu ekrandan değiştirilemez.
            if (userName.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Admin permissions cannot be changed.");
                return;
            }

            try
            {
                using SqlConnection connection = Db.Open();

                string query = @"
                    UPDATE AppUsers
                    SET
                        CanRead = @read,
                        CanInsert = @insert,
                        CanUpdate = @update,
                        CanDelete = @delete
                    WHERE UserId = @userId
                        AND UserName <> N'Admin';
                ";

                using SqlCommand command = new SqlCommand(query, connection);

                command.Parameters.Add("@read", SqlDbType.Bit).Value =
                    chkRead.Checked;

                command.Parameters.Add("@insert", SqlDbType.Bit).Value =
                    chkInsert.Checked;

                command.Parameters.Add("@update", SqlDbType.Bit).Value =
                    chkUpdate.Checked;

                command.Parameters.Add("@delete", SqlDbType.Bit).Value =
                    chkDelete.Checked;

                command.Parameters.Add("@userId", SqlDbType.Int).Value =
                    Convert.ToInt32(row["UserId"]);

                int updatedRows = command.ExecuteNonQuery();

                if (updatedRows == 0)
                {
                    MessageBox.Show("User could not be updated.");
                    return;
                }

                MessageBox.Show("Permissions updated.");
                LoadUsers();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update permissions:\n" + ex.Message);
            }
        }
    }
}