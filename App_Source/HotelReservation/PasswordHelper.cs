using System.Security.Cryptography;

namespace HotelReservation
{
    // Parolalardan özet oluşturmak ve parolaları kontrol etmek için kullanılır.
    internal static class PasswordHelper
    {
        // Özet oluşturulurken uygulanacak tekrar sayısı.
        private const int Iterations = 210000;

        public static (byte[] Hash, byte[] Salt, int Iterations)
            CreatePassword(string password)
        {
            // Her parola için rastgele 16 baytlık bir salt üretilir.
            byte[] salt = RandomNumberGenerator.GetBytes(16);

            // Parola ve salt kullanılarak 32 baytlık bir özet oluşturulur.
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                32
            );

            // Özet, salt ve tekrar sayısı veritabanına kaydedilir.
            return (hash, salt, Iterations);
        }

        public static bool VerifyPassword(
            string password,
            byte[] savedHash,
            byte[] salt,
            int iterations)
        {
            // Veritabanından gelen değerlerin uzunluğunu kontrol et.
            if (savedHash.Length != 32 || salt.Length != 16)
            {
                return false;
            }

            // Geçersiz veya aşırı büyük tekrar sayılarını kabul etme.
            if (iterations < 100000 || iterations > 2000000)
            {
                return false;
            }

            // Girilen paroladan aynı salt ile tekrar özet oluştur.
            byte[] enteredHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                32
            );

            // Yeni özet ile veritabanındaki özeti karşılaştır.
            return CryptographicOperations.FixedTimeEquals(
                enteredHash,
                savedHash
            );
        }
    }
}