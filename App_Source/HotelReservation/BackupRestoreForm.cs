using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Veritabanını yedekleme ve geri yükleme ekranı.
    internal class BackupRestoreForm : DeskForm
    {
        private TextBox txtFilePath;

        public BackupRestoreForm()
        {
            if (!UserSession.IsAdmin) throw new InvalidOperationException("Only Admin can manage backups.");
            txtFilePath=Input();
            txtFilePath.PlaceholderText="Path to a .bak file";
            Row(Caption("Choose a file path that SQL Server can access."),42);
            Fields(1,Field("Backup file",txtFilePath));
            Actions(ActionButton("Browse",BrowseButton_Click),ActionButton("Back up",BackupButton_Click,primary:true));
            Row(Caption("Restore database",15,true),38);
            var warning=Caption("Restoring replaces the current database and disconnects active users. Check the selected backup before continuing.");
            warning.ForeColor=Color.FromArgb(128,55,46);
            warning.AutoEllipsis=false;
            Row(warning,84);
            Actions(ActionButton("Restore backup",RestoreButton_Click,danger:true));
            Finish("Backup and restore",740,545,820);
        }

        private void BrowseButton_Click(object? sender, EventArgs e)
        {
            using SaveFileDialog dialog = new SaveFileDialog();

            dialog.Filter = Ui.Turkish ? "SQL Server yedeği (*.bak)|*.bak" : "SQL Server Backup (*.bak)|*.bak";
            dialog.DefaultExt = "bak";
            dialog.AddExtension = true;
            dialog.OverwritePrompt = false;

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                txtFilePath.Text = dialog.FileName;
            }
        }

        // Bağlantıdaki veritabanı adını güvenli biçimde hazırlar.
        private string GetDatabaseName()
        {
            SqlConnectionStringBuilder builder =
                new SqlConnectionStringBuilder(Db.ConnectionString);

            string databaseName = builder.InitialCatalog;

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException(
                    "A database name is required in the connection string."
                );
            }

            // Sistem veritabanlarında işlem yapılmasını engelle.
            if (databaseName.Equals("master", StringComparison.OrdinalIgnoreCase) ||
                databaseName.Equals("model", StringComparison.OrdinalIgnoreCase) ||
                databaseName.Equals("msdb", StringComparison.OrdinalIgnoreCase) ||
                databaseName.Equals("tempdb", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "A system database cannot be selected."
                );
            }

            return databaseName;
        }

        // Yönetim komutları için master veritabanı bağlantısı.
        private SqlConnection OpenMasterConnection()
        {
            SqlConnectionStringBuilder builder =
                new SqlConnectionStringBuilder(Db.ConnectionString);

            builder.InitialCatalog = "master";
            builder.Pooling = false;

            SqlConnection connection = new SqlConnection(builder.ConnectionString);
            connection.Open();

            return connection;
        }

        // Veritabanı adındaki köşeli parantezleri güvenli hâle getirir.
        private string QuoteDatabaseName(string databaseName)
        {
            return "[" + databaseName.Replace("]", "]]") + "]";
        }

        // Yedekleme butonuna basıldığında çalışır.
        private void BackupButton_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                HotelNotice.Warning(this, "Only Admin can manage backups.");
                return;
            }

            string filePath = txtFilePath.Text.Trim();

            if (filePath == "")
            {
                HotelNotice.Warning(this, "Please enter a backup file path.");
                return;
            }

            DialogResult answer = HotelNotice.Confirm(this, "An existing backup file at this path will be overwritten. Continue?", "Backup", "Back up");

            if (answer != DialogResult.Yes)
            {
                return;
            }

            try
            {
                string database = QuoteDatabaseName(GetDatabaseName());

                using SqlConnection connection = OpenMasterConnection();

                string query =
                    "BACKUP DATABASE " + database +
                    " TO DISK = @filePath WITH INIT, CHECKSUM";

                using SqlCommand command = new SqlCommand(query, connection);
                command.CommandTimeout = 0;

                // Dosya yolu sorguya parametre olarak gönderilir.
                command.Parameters.Add("@filePath", SqlDbType.NVarChar, 4000)
                    .Value = filePath;

                command.ExecuteNonQuery();

                HotelNotice.Success(this, "Backup completed successfully.");
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Backup failed:\n" + ex.Message);
            }
        }

        // Geri yükleme butonuna basıldığında çalışır.
        private void RestoreButton_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                HotelNotice.Warning(this, "Only Admin can manage backups.");
                return;
            }

            string filePath = txtFilePath.Text.Trim();

            if (filePath == "")
            {
                HotelNotice.Warning(this, "Please enter a backup file path.");
                return;
            }

            DialogResult answer = HotelNotice.Confirm(this, "The current database will be overwritten and active " +
                "connections will be closed. Continue?", "Restore", "Restore");

            if (answer != DialogResult.Yes)
            {
                return;
            }

            bool restored = false;

            try
            {
                string database = QuoteDatabaseName(GetDatabaseName());

                // Uygulamanın açık bağlantı havuzlarını temizle.
                SqlConnection.ClearAllPools();

                using SqlConnection connection = OpenMasterConnection();

                try
                {
                    // Açık bağlantıları kapatıp tek kullanıcı moduna geç.
                    using SqlCommand singleUser = new SqlCommand(
                        "ALTER DATABASE " + database +
                        " SET SINGLE_USER WITH ROLLBACK IMMEDIATE",
                        connection
                    );

                    singleUser.CommandTimeout = 0;
                    singleUser.ExecuteNonQuery();

                    // Yedek dosyasını geri yükle.
                    string query =
                        "RESTORE DATABASE " + database +
                        " FROM DISK = @filePath WITH REPLACE, RECOVERY, CHECKSUM";

                    using SqlCommand restore = new SqlCommand(query, connection);
                    restore.CommandTimeout = 0;

                    restore.Parameters.Add("@filePath", SqlDbType.NVarChar, 4000)
                        .Value = filePath;

                    restore.ExecuteNonQuery();
                    restored = true;
                }
                finally
                {
                    // Başarılı olsa da hata oluşsa da normal moda dönmeyi dene.
                    try
                    {
                        using SqlCommand multiUser = new SqlCommand(
                            "ALTER DATABASE " + database + " SET MULTI_USER",
                            connection
                        );

                        multiUser.CommandTimeout = 0;
                        multiUser.ExecuteNonQuery();
                    }
                    catch (Exception ex)
                    {
                        HotelNotice.Error(this, "Could not return to MULTI_USER mode:\n" + ex.Message);
                    }

                    SqlConnection.ClearAllPools();
                }

                if (restored)
                {
                    HotelNotice.Success(this, "Restore completed. Please restart the application.");
                }
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Restore failed:\n" + ex.Message);
            }
            finally
            {
                // Geri yüklenen kullanıcı bilgileri değişmiş olabileceği için
                // başarılı geri yüklemeden sonra uygulamayı kapat.
                if (restored)
                {
                    UserSession.Clear();
                    Application.Exit();
                }
            }
        }
    }
}



