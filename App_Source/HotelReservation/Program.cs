using System;
using System.Windows.Forms;

namespace HotelReservation
{
    // Uygulama ilk açıldığında çalışan sınıf.
    internal static class Program
    {
        // Windows Forms uygulamaları için kullanılır.
        [STAThread]
        private static void Main()
        {
            // Uygulamanın temel Windows Forms ayarlarını hazırlar.
            ApplicationConfiguration.Initialize();

            // İlk olarak giriş ekranını açar.
            Application.Run(new LoginForm());
        }
    }
}