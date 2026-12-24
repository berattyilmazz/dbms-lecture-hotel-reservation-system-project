using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Admin kullanıcısının hesapları ve yetkileri yönettiği ekran.
    internal class AdminForm : DeskForm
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
            if (!UserSession.IsAdmin) throw new InvalidOperationException("Only Admin can manage users.");
            txtUserName=Input(100);
            txtPassword=Input(128);
            txtPassword.UseSystemPasswordChar=true;
            txtPassword.PlaceholderText="At least 10 characters";
            Group(-1,3,185,66,false,Field("New username",txtUserName),Field("Password",txtPassword),
                AlignedButton(ActionButton("Add user",AddUser_Click,primary:true)));
            gridUsers=Table("User accounts");
            chkRead=Check("Read");
            chkInsert=Check("Insert");
            chkUpdate=Check("Update");
            chkDelete=Check("Delete");
            gridUsers.CurrentCellChanged+=UserSelection_Changed;
            Row(Caption("Permissions for the selected account",13,true),32);
            Group(-1,4,100,28,false,chkRead,chkInsert,chkUpdate,chkDelete);
            Actions(ActionButton("Save permissions",SavePermissions_Click,primary:true));
            Finish("User management",960,650);
            Shown+=(_,_)=>LoadUsers();
        }

        private void LoadUsers()
        {
            try
            {
                if (!UserSession.IsAdmin)
                {
                    HotelNotice.Warning(this, "Only Admin can manage users.");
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
                HotelNotice.Error(this, "Could not load users:\n" + ex.Message);
            }
        }

        // Yeni bir kullanıcı oluşturur.
        private void AddUser_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                HotelNotice.Warning(this, "Only Admin can manage users.");
                return;
            }

            string userName = txtUserName.Text.Trim();
            string password = txtPassword.Text;

            if (userName == "")
            {
                HotelNotice.Warning(this, "Please enter a username.");
                return;
            }

            if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            {
                HotelNotice.Warning(this, "Password must be at least 10 characters long.");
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

                HotelNotice.Warning(this, "User created. Select the user to set permissions.");

                LoadUsers();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                HotelNotice.Warning(this, "This username is already in use.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not create user:\n" + ex.Message);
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
                HotelNotice.Warning(this, "Only Admin can manage users.");
                return;
            }

            if (gridUsers.CurrentRow?.DataBoundItem is not DataRowView row)
            {
                HotelNotice.Warning(this, "Please select a user.");
                return;
            }

            string userName = Convert.ToString(row["UserName"]) ?? "";

            // Admin hesabının yetkileri bu ekrandan değiştirilemez.
            if (userName.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            {
                HotelNotice.Warning(this, "Admin permissions cannot be changed.");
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
                    HotelNotice.Error(this, "User could not be updated.");
                    return;
                }

                HotelNotice.Warning(this, "Permissions updated.");
                LoadUsers();
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update permissions:\n" + ex.Message);
            }
        }
    }
}


