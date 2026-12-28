using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // Kullanıcı oluşturma ve giriş işlemlerini yönetir.
    internal static class AuthService
    {
        // Kullanıcı tablosu boşsa ilk kurulum yapılması gerekir.
        public static bool NeedsInitialSetup()
        {
            using SqlConnection connection = Db.Open();

            string query = "SELECT COUNT(*) FROM AppUsers";

            using SqlCommand command = new SqlCommand(query, connection);

            int userCount = Convert.ToInt32(command.ExecuteScalar());

            return userCount == 0;
        }

        // İlk kurulumda Admin hesabını oluşturur.
        public static void CreateInitialAdmin(string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            {
                throw new ArgumentException(
                    "Password must be at least 10 characters long."
                );
            }

            // Paroladan özet ve rastgele salt oluştur.
            var passwordInfo = PasswordHelper.CreatePassword(password);

            using SqlConnection connection = Db.Open();

            // İki kişinin aynı anda ilk kurulumu yapmasını engellemek için
            // kontrol ve ekleme işlemlerini aynı işlem içinde yapıyoruz.
            using SqlTransaction transaction =
                connection.BeginTransaction(IsolationLevel.Serializable);

            string query = @"
                IF EXISTS (SELECT 1 FROM AppUsers WITH (UPDLOCK, HOLDLOCK))
                BEGIN
                    THROW 50001, 'Initial setup has already been completed.', 1;
                END;

                INSERT INTO AppUsers
                (
                    UserName,
                    PasswordHash,
                    PasswordSalt,
                    PasswordIterations,
                    CanRead,
                    CanInsert,
                    CanUpdate,
                    CanDelete
                )
                VALUES
                (
                    N'Admin',
                    @hash,
                    @salt,
                    @iterations,
                    1, 1, 1, 1
                );
            ";

            using SqlCommand command =
                new SqlCommand(query, connection, transaction);

            // Parola bilgilerini sorguya parametre olarak gönder.
            command.Parameters.Add("@hash", SqlDbType.VarBinary, 32).Value =
                passwordInfo.Hash;

            command.Parameters.Add("@salt", SqlDbType.VarBinary, 16).Value =
                passwordInfo.Salt;

            command.Parameters.Add("@iterations", SqlDbType.Int).Value =
                passwordInfo.Iterations;

            command.ExecuteNonQuery();

            // İşlem başarılıysa değişiklikleri kalıcı hâle getir.
            transaction.Commit();
        }

        // Kullanıcı adı ve parolayı kontrol eder.
        public static bool Login(string userName, string password)
        {
            // Önceki bir oturum kalmışsa temizle.
            UserSession.Clear();

            using SqlConnection connection = Db.Open();

            string query = @"
                SELECT
                    UserId,
                    UserName,
                    PasswordHash,
                    PasswordSalt,
                    PasswordIterations,
                    CanRead,
                    CanInsert,
                    CanUpdate,
                    CanDelete
                FROM AppUsers
                WHERE UserName COLLATE Latin1_General_100_BIN2 = @userName
                    AND IsActive = 1;
            ";

            using SqlCommand command = new SqlCommand(query, connection);

            // Kullanıcı adını sorguya parametre olarak ekle.
            command.Parameters.Add("@userName", SqlDbType.NVarChar, 100).Value =
                userName;

            using SqlDataReader reader = command.ExecuteReader();

            // Kullanıcı bulunamazsa giriş başarısızdır.
            if (!reader.Read())
            {
                return false;
            }

            byte[] savedHash = (byte[])reader["PasswordHash"];
            byte[] salt = (byte[])reader["PasswordSalt"];
            int iterations = (int)reader["PasswordIterations"];

            // Girilen parolayı kayıtlı parola özetiyle karşılaştır.
            bool passwordCorrect = PasswordHelper.VerifyPassword(
                password,
                savedHash,
                salt,
                iterations
            );

            if (!passwordCorrect)
            {
                return false;
            }

            // Giriş başarılıysa kullanıcı bilgilerini oturuma aktar.
            UserSession.Start(
                (int)reader["UserId"],
                (string)reader["UserName"],
                (bool)reader["CanRead"],
                (bool)reader["CanInsert"],
                (bool)reader["CanUpdate"],
                (bool)reader["CanDelete"]
            );

            return true;
        }

        // Kullanıcının parolasını yenisiyle değiştirir (Admin dahil).
        public static bool ResetPassword(int userId, string password)
        {
            RequireAdmin();

            if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            {
                throw new ArgumentException(
                    "Password must be at least 10 characters long."
                );
            }

            var passwordInfo = PasswordHelper.CreatePassword(password);

            using SqlConnection connection = Db.Open();

            string query = @"
                UPDATE AppUsers
                SET
                    PasswordHash = @hash,
                    PasswordSalt = @salt,
                    PasswordIterations = @iterations
                WHERE UserId = @userId;
            ";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.Add("@hash", SqlDbType.VarBinary, 32).Value =
                passwordInfo.Hash;
            command.Parameters.Add("@salt", SqlDbType.VarBinary, 16).Value =
                passwordInfo.Salt;
            command.Parameters.Add("@iterations", SqlDbType.Int).Value =
                passwordInfo.Iterations;
            command.Parameters.Add("@userId", SqlDbType.Int).Value = userId;

            return command.ExecuteNonQuery() == 1;
        }

        // Hesabı aktif ya da pasif yapar. Pasif kullanıcı giriş yapamaz.
        // Admin hesabı pasif yapılamaz.
        public static bool SetActive(int userId, bool active)
        {
            RequireAdmin();

            using SqlConnection connection = Db.Open();

            string query = @"
                UPDATE AppUsers
                SET IsActive = @active
                WHERE UserId = @userId
                    AND UserName <> N'Admin';
            ";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.Add("@active", SqlDbType.Bit).Value = active;
            command.Parameters.Add("@userId", SqlDbType.Int).Value = userId;

            return command.ExecuteNonQuery() == 1;
        }

        // Hesabı kalıcı olarak siler. Admin hesabı silinemez.
        public static bool DeleteUser(int userId)
        {
            RequireAdmin();

            using SqlConnection connection = Db.Open();

            string query = @"
                DELETE FROM AppUsers
                WHERE UserId = @userId
                    AND UserName <> N'Admin';
            ";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.Add("@userId", SqlDbType.Int).Value = userId;

            return command.ExecuteNonQuery() == 1;
        }

        // Kullanıcı yönetimi işlemlerini yalnızca Admin yapabilir.
        private static void RequireAdmin()
        {
            if (!UserSession.IsAdmin)
            {
                throw new InvalidOperationException("Only Admin can manage users.");
            }
        }
    }
}