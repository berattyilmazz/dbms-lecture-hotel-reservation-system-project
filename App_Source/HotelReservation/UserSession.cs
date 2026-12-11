namespace HotelReservation
{
    // Giriş yapan kullanıcının bilgilerini geçici olarak tutar.
    internal static class UserSession
    {
        public static int UserId { get; private set; }
        public static string UserName { get; private set; } = "";

        // Kullanıcının dört temel yetkisi.
        public static bool CanRead { get; private set; }
        public static bool CanInsert { get; private set; }
        public static bool CanUpdate { get; private set; }
        public static bool CanDelete { get; private set; }

        // Kullanıcı adı tam olarak Admin ise yönetici kabul edilir.
        public static bool IsAdmin => UserName == "Admin";

        // Kullanıcı başarılı giriş yaptığında bilgileri kaydeder.
        public static void Start(
            int userId,
            string userName,
            bool canRead,
            bool canInsert,
            bool canUpdate,
            bool canDelete)
        {
            UserId = userId;
            UserName = userName;
            CanRead = canRead;
            CanInsert = canInsert;
            CanUpdate = canUpdate;
            CanDelete = canDelete;
        }

        // Kullanıcı çıkış yaptığında oturum bilgilerini temizler.
        public static void Clear()
        {
            UserId = 0;
            UserName = "";
            CanRead = false;
            CanInsert = false;
            CanUpdate = false;
            CanDelete = false;
        }
    }
}