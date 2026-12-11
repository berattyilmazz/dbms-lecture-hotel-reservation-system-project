using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Veritabanını yedekleme ve geri yükleme ekranı.
    internal class BackupRestoreForm : Form
    {
        private TextBox txtFilePath;

        public BackupRestoreForm()
        {
            // Ekran yalnızca Admin tarafından kullanılabilir.
            if (!UserSession.IsAdmin)
            {
                throw new InvalidOperationException(
                    "Only Admin can manage backups."
                );
            }

            Text = "Backup and Restore";
            Size = new Size(650, 270);
            StartPosition = FormStartPosition.CenterParent;

            Label lblInfo = new Label();
            lblInfo.Text =
                "Enter a file path accessible by the SQL Server computer.";
            lblInfo.Location = new Point(25, 25);
            lblInfo.AutoSize = true;

            Label lblPath = new Label();
            lblPath.Text = "Backup file:";
            lblPath.Location = new Point(25, 70);
            lblPath.AutoSize = true;

            txtFilePath = new TextBox();
            txtFilePath.Location = new Point(110, 67);
            txtFilePath.Width = 370;

            Button btnBrowse = new Button();
            btnBrowse.Text = "Browse";
            btnBrowse.Location = new Point(490, 65);
            btnBrowse.Height = 35;
            btnBrowse.Click += BrowseButton_Click;

            Button btnBackup = new Button();
            btnBackup.Text = "Backup";
            btnBackup.Location = new Point(110, 120);
            btnBackup.Width = 150;
            btnBackup.Height = 35;
            btnBackup.Click += BackupButton_Click;

            Button btnRestore = new Button();
            btnRestore.Text = "Restore";
            btnRestore.Location = new Point(280, 120);
            btnRestore.Width = 150;
            btnRestore.Height = 35;
            btnRestore.Click += RestoreButton_Click;

            Controls.Add(lblInfo);
            Controls.Add(lblPath);
            Controls.Add(txtFilePath);
            Controls.Add(btnBrowse);
            Controls.Add(btnBackup);
            Controls.Add(btnRestore);
        }

        // Bilgisayardan dosya yolu seçilmesini sağlar.
        private void BrowseButton_Click(object? sender, EventArgs e)
        {
            using SaveFileDialog dialog = new SaveFileDialog();

            dialog.Filter = "SQL Server Backup (*.bak)|*.bak";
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
                MessageBox.Show("Only Admin can manage backups.");
                return;
            }

            string filePath = txtFilePath.Text.Trim();

            if (filePath == "")
            {
                MessageBox.Show("Please enter a backup file path.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "An existing backup file at this path will be overwritten. Continue?",
                "Backup",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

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

                MessageBox.Show("Backup completed successfully.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Backup failed:\n" + ex.Message);
            }
        }

        // Geri yükleme butonuna basıldığında çalışır.
        private void RestoreButton_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                MessageBox.Show("Only Admin can manage backups.");
                return;
            }

            string filePath = txtFilePath.Text.Trim();

            if (filePath == "")
            {
                MessageBox.Show("Please enter a backup file path.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "The current database will be overwritten and active " +
                "connections will be closed. Continue?",
                "Restore",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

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
                        MessageBox.Show(
                            "Could not return to MULTI_USER mode:\n" + ex.Message
                        );
                    }

                    SqlConnection.ClearAllPools();
                }

                if (restored)
                {
                    MessageBox.Show(
                        "Restore completed. Please restart the application."
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Restore failed:\n" + ex.Message);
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