using System;
using System.Drawing;
using System.Windows.Forms;

namespace HotelReservation
{
    // Girişten sonra açılacak ana menü.
    internal class MainForm : Form
    {
        public MainForm()
        {
            Text = "Hotel Reservation System - Main Menu";
            Size = new Size(500, 300);
            StartPosition = FormStartPosition.CenterScreen;

            // Giriş yapan kullanıcının adını gösterir.
            Label lblWelcome = new Label();
            lblWelcome.Text = "Welcome, " + UserSession.UserName;
            lblWelcome.Location = new Point(30, 30);
            lblWelcome.AutoSize = true;

            // Kullanıcının yetkilerini ekranda gösterir.
            Label lblPermissions = new Label();
            lblPermissions.Text =
                "Read: " + UserSession.CanRead +
                "   Insert: " + UserSession.CanInsert +
                "   Update: " + UserSession.CanUpdate +
                "   Delete: " + UserSession.CanDelete;
            lblPermissions.Location = new Point(30, 70);
            lblPermissions.AutoSize = true;

            // Kullanıcı yönetimi yalnızca Admin için açılır.
            Button btnUsers = new Button();
            btnUsers.Text = "User Management";
            btnUsers.Location = new Point(30, 120);
            btnUsers.Width = 180;
            btnUsers.Height = 35;
            btnUsers.Enabled = UserSession.IsAdmin;
            btnUsers.Click += UsersButton_Click;

            // Ana menüyü kapatır.
            Button btnLogout = new Button();
            btnLogout.Text = "Log Out";
            btnLogout.Location = new Point(30, 160);
            btnLogout.Width = 180;
            btnLogout.Height = 35;
            btnLogout.Click += LogoutButton_Click;

            // Yedekleme ekranı yalnızca Admin için açılır.
            Button btnBackup = new Button();
            btnBackup.Text = "Backup and Restore";
            btnBackup.Location = new Point(230, 120);
            btnBackup.Width = 180;
            btnBackup.Height = 35; btnBackup.Enabled = UserSession.IsAdmin;
            btnBackup.Click += BackupButton_Click;

            // Oda yönetimi ekranı, okuma yetkisi olanlara açılır.
            Button btnRooms = new Button();
            btnRooms.Text = "Room Management";
            btnRooms.Location = new Point(30, 200);
            btnRooms.Width = 180;
            btnRooms.Height = 35;
            btnRooms.Enabled = UserSession.CanRead;
            btnRooms.Click += RoomsButton_Click;

            // Rezervasyon ve ödeme ekranı.
            Button btnReservations = new Button();
            btnReservations.Text = "Reservations";
            btnReservations.Location = new Point(230, 200);
            btnReservations.Width = 180;
            btnReservations.Height = 35;
            btnReservations.Enabled = UserSession.CanRead;
            btnReservations.Click += ReservationsButton_Click;

            Controls.Add(lblWelcome);
            Controls.Add(lblPermissions);
            Controls.Add(btnUsers);
            Controls.Add(btnBackup);
            Controls.Add(btnLogout);
            Controls.Add(btnRooms);
            Controls.Add(btnReservations);
        }

        // Oda yönetimi ekranını açar.
        private void RoomsButton_Click(object? sender, EventArgs e)
        {
            using RoomForm roomForm = new RoomForm();
            roomForm.ShowDialog(this);
        }

        // Rezervasyon ve ödeme ekranını açar.
        private void ReservationsButton_Click(object? sender, EventArgs e)
        {
            using ReservationForm reservationForm = new ReservationForm();
            reservationForm.ShowDialog(this);
        }

        // Kullanıcı yönetimi ekranını açar.
        private void UsersButton_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                MessageBox.Show("Only Admin can manage users.");
                return;
            }

            using AdminForm adminForm = new AdminForm();
            adminForm.ShowDialog(this);
        }


        // Yedekleme ve geri yükleme ekranını açar.
        private void BackupButton_Click(object? sender, EventArgs e)
        {
            if (!UserSession.IsAdmin)
            {
                MessageBox.Show("Only Admin can manage backups.");
                return;
            }

            using BackupRestoreForm backupForm = new BackupRestoreForm();
            backupForm.ShowDialog(this);
        }

        // Oturum bilgilerini temizler ve menüyü kapatır.
        private void LogoutButton_Click(object? sender, EventArgs e)
        {
            UserSession.Clear();
            Close();
        }
    }
}