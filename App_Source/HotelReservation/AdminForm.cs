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
        private readonly TextBox search = Input(100);
        private readonly RoundedButton save, toggleActive, deleteUser, resetPassword;
        private readonly TextBox txtNewPassword = Input(128);
        private DataTable? accounts;
        private bool binding;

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
            search.PlaceholderText = search.AccessibleName = "Search by username";
            gridUsers = Table("User accounts", empty: "No matching users.", search: search);
            gridUsers.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn column in gridUsers.Columns)
                {
                    if (column is not DataGridViewCheckBoxColumn) continue;
                    column.SortMode = DataGridViewColumnSortMode.NotSortable;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
            };
            search.TextChanged += (_, _) =>
            {
                if (!binding) ShowAccounts(SelectedId, preserveEdits: true);
            };
            search.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Escape) return;
                search.Clear();
                e.SuppressKeyPress = true;
            };
            chkRead=Check("Read");
            chkInsert=Check("Insert");
            chkUpdate=Check("Update");
            chkDelete=Check("Delete");
            gridUsers.CurrentCellChanged+=UserSelection_Changed;
            Row(Caption("Permissions for the selected account",13,true),32);
            Group(-1,4,100,28,false,chkRead,chkInsert,chkUpdate,chkDelete);
            save = ActionButton("Save permissions", SavePermissions_Click, primary:true);
            toggleActive = ActionButton("Deactivate", ToggleActive_Click);
            deleteUser = ActionButton("Delete user", DeleteUser_Click, danger:true);
            Actions(save, toggleActive, deleteUser);
            txtNewPassword.UseSystemPasswordChar = true;
            txtNewPassword.PlaceholderText = "At least 10 characters";
            resetPassword = ActionButton("Reset password", ResetPassword_Click);
            Group(-1,2,185,66,false,Field("New password for the selected account",txtNewPassword),
                AlignedButton(resetPassword));
            Finish("User management",960,650);
            Shown+=(_,_)=>LoadUsers();
        }

        private int? SelectedId => gridUsers.CurrentRow?.DataBoundItem is DataRowView row
            ? Convert.ToInt32(row["UserId"]) : null;

        private void ShowAccounts(int? target, bool preserveEdits = false)
        {
            if (accounts == null) return;
            string term = search.Text.Trim();
            var view = accounts.DefaultView;
            if (term.Length > 0)
            {
                var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
                view = accounts.AsEnumerable().Where(row =>
                {
                    var name = (string)row["UserName"];
                    return name.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || tr.IndexOf(name, term, System.Globalization.CompareOptions.IgnoreCase) >= 0;
                }).AsDataView();
            }

            binding = true;
            try
            {
                gridUsers.DataSource = view;
                gridUsers.Columns["UserId"].Visible = false;
                gridUsers.ClearSelection();
                gridUsers.CurrentCell = null;
                if (gridUsers.Rows.Count > 0)
                {
                    var match = gridUsers.Rows.Cast<DataGridViewRow>().FirstOrDefault(r =>
                        Convert.ToInt32(r.Cells["UserId"].Value) == target);
                    if (match != null || preserveEdits || target == null)
                    {
                        var selected = match ?? gridUsers.Rows[0];
                        gridUsers.CurrentCell = selected.Cells["UserName"];
                        selected.Selected = true;
                        if (!selected.Displayed) gridUsers.FirstDisplayedScrollingRowIndex = selected.Index;
                    }
                }
            }
            finally { binding = false; }
            if (!preserveEdits || target == null || SelectedId != target)
                UserSelection_Changed(null, EventArgs.Empty);
        }

        private void LoadUsers(int? target = null, bool clearSearch = false)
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
                        CanDelete,
                        IsActive
                    FROM AppUsers
                    ORDER BY UserName;
                ";

                using SqlCommand command = new SqlCommand(query, connection);
                using SqlDataReader reader = command.ExecuteReader();

                DataTable users = new DataTable();
                users.Load(reader);

                accounts = users;
                if (clearSearch)
                {
                    binding = true;
                    try { search.Clear(); }
                    finally { binding = false; }
                }
                ShowAccounts(target ?? SelectedId);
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
                    OUTPUT INSERTED.UserId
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

                int createdId = Convert.ToInt32(command.ExecuteScalar());

                txtUserName.Clear();
                txtPassword.Clear();

                LoadUsers(createdId, clearSearch: true);
                HotelNotice.Success(this, "User created.");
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
            if (binding) return;
            var row = gridUsers.CurrentRow?.DataBoundItem as DataRowView;
            bool editable = row != null && !string.Equals(row["UserName"] as string, "Admin", StringComparison.OrdinalIgnoreCase);
            save.Enabled = chkRead.Enabled = chkInsert.Enabled = chkUpdate.Enabled = chkDelete.Enabled = editable;
            toggleActive.Enabled = deleteUser.Enabled = editable;
            resetPassword.Enabled = txtNewPassword.Enabled = row != null;
            txtNewPassword.Clear();
            Ui.Write(toggleActive, row == null || Convert.ToBoolean(row["IsActive"]) ? "Deactivate" : "Activate");
            if (row == null)
            {
                chkRead.Checked = chkInsert.Checked = chkUpdate.Checked = chkDelete.Checked = false;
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

                LoadUsers(Convert.ToInt32(row["UserId"]));
                HotelNotice.Success(this, "Permissions updated.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update permissions:\n" + ex.Message);
            }
        }

        // Tabloda seçili kullanıcıyı döndürür, seçim yoksa uyarı verir.
        private DataRowView? SelectedUser()
        {
            if (gridUsers.CurrentRow?.DataBoundItem is DataRowView row) return row;
            HotelNotice.Warning(this, "Please select a user.");
            return null;
        }

        // Seçili hesabı pasif yapar ya da tekrar aktif eder.
        private void ToggleActive_Click(object? sender, EventArgs e)
        {
            if (SelectedUser() is not DataRowView row) return;
            int userId = Convert.ToInt32(row["UserId"]);
            bool activate = !Convert.ToBoolean(row["IsActive"]);

            try
            {
                if (!AuthService.SetActive(userId, activate))
                {
                    HotelNotice.Error(this, "User could not be updated.");
                    return;
                }

                LoadUsers(userId);
                HotelNotice.Success(this, activate ? "User activated." : "User deactivated.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update user:\n" + ex.Message);
            }
        }

        // Seçili hesabın parolasını değiştirir.
        private void ResetPassword_Click(object? sender, EventArgs e)
        {
            if (SelectedUser() is not DataRowView row) return;
            string password = txtNewPassword.Text;

            if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            {
                HotelNotice.Warning(this, "Password must be at least 10 characters long.");
                return;
            }

            try
            {
                if (!AuthService.ResetPassword(Convert.ToInt32(row["UserId"]), password))
                {
                    HotelNotice.Error(this, "User could not be updated.");
                    return;
                }

                txtNewPassword.Clear();
                HotelNotice.Success(this, "Password updated.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not update user:\n" + ex.Message);
            }
        }

        // Onay alındıktan sonra seçili hesabı siler.
        private void DeleteUser_Click(object? sender, EventArgs e)
        {
            if (SelectedUser() is not DataRowView row) return;

            DialogResult answer = HotelNotice.Confirm(this,
                "Permanently delete this user?\n" + row["UserName"], "Delete user", "Delete");
            if (answer != DialogResult.Yes) return;

            try
            {
                if (!AuthService.DeleteUser(Convert.ToInt32(row["UserId"])))
                {
                    HotelNotice.Error(this, "User could not be updated.");
                    return;
                }

                LoadUsers();
                HotelNotice.Success(this, "User deleted.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not delete user:\n" + ex.Message);
            }
        }
    }
}



