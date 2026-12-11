using System;
using System.Drawing;
using System.Windows.Forms;

namespace HotelReservation
{
    // Kullanıcının giriş yapacağı ekran.
    internal class LoginForm : Form
    {
        private TextBox txtUserName;
        private TextBox txtPassword;

        public LoginForm()
        {
            // Pencerenin temel özellikleri.
            Text = "Hotel Reservation System - Login";
            Size = new Size(400, 260);
            StartPosition = FormStartPosition.CenterScreen;

            // Kullanıcı adı alanı.
            Label lblUserName = new Label();
            lblUserName.Text = "Username:";
            lblUserName.Location = new Point(30, 35);
            lblUserName.AutoSize = true;

            txtUserName = new TextBox();
            txtUserName.Location = new Point(145, 32);
            txtUserName.Width = 190;
            txtUserName.MaxLength = 100;

            // Parola alanı.
            Label lblPassword = new Label();
            lblPassword.Text = "Password:";
            lblPassword.Location = new Point(30, 75);
            lblPassword.AutoSize = true;

            txtPassword = new TextBox();
            txtPassword.Location = new Point(145, 72);
            txtPassword.Width = 190;
            txtPassword.MaxLength = 128;
            txtPassword.UseSystemPasswordChar = true;

            // Giriş butonu.
            Button btnLogin = new Button();
            btnLogin.Text = "Log In";
            btnLogin.Location = new Point(145, 115);
            btnLogin.Width = 190;
            btnLogin.Height = 35;
            btnLogin.Click += LoginButton_Click;

            // İlk Admin hesabını oluşturma butonu.
            Button btnSetup = new Button();
            btnSetup.Text = "Initial Admin Setup";
            btnSetup.Location = new Point(145, 155);
            btnSetup.Width = 190;
            btnSetup.Height = 35;
            btnSetup.Click += SetupButton_Click;

            // Hazırlanan nesneleri pencereye ekle.
            Controls.Add(lblUserName);
            Controls.Add(txtUserName);
            Controls.Add(lblPassword);
            Controls.Add(txtPassword);
            Controls.Add(btnLogin);
            Controls.Add(btnSetup);

            // Enter tuşuna basıldığında giriş butonu çalışır.
            AcceptButton = btnLogin;
        }

        // Giriş butonuna basıldığında çalışır.
        private void LoginButton_Click(object? sender, EventArgs e)
        {
            string userName = txtUserName.Text.Trim();
            string password = txtPassword.Text;

            if (userName == "" || password == "")
            {
                MessageBox.Show("Please enter your username and password.");
                return;
            }

            try
            {
                // Bilgileri veritabanıyla karşılaştır.
                bool success = AuthService.Login(userName, password);

                // Kontrolden sonra parola alanını temizle.
                txtPassword.Clear();

                if (success)
                {
                    // Giriş ekranını geçici olarak gizle.
                    Hide();

                    try
                    {
                        // Ana menüyü aç.
                        using MainForm mainForm = new MainForm();
                        mainForm.ShowDialog();
                    }
                    finally
                    {
                        // Ana menü kapandığında oturumu temizle
                        // ve giriş ekranını tekrar göster.
                        UserSession.Clear();
                        Show();
                    }
                }
                else
                {
                    MessageBox.Show("Incorrect username or password.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "An error occurred during login:\n" + ex.Message
                );
            }
        }

        // İlk Admin hesabını oluşturur.
        private void SetupButton_Click(object? sender, EventArgs e)
        {
            try
            {
                // Tabloda kullanıcı varsa ilk kurulum tekrar yapılamaz.
                if (!AuthService.NeedsInitialSetup())
                {
                    MessageBox.Show("Initial setup has already been completed.");
                    return;
                }

                // İlk kurulum için parolayı giriş alanından alıyoruz.
                string password = txtPassword.Text;

                if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
                {
                    MessageBox.Show(
                        "Enter the Admin password in the password field. " +
                        "The password must be at least 10 characters long."
                    );
                    return;
                }

                AuthService.CreateInitialAdmin(password);

                txtUserName.Text = "Admin";
                txtPassword.Clear();

                MessageBox.Show(
                    "The Admin account has been created. " +
                    "Enter your password to log in."
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "An error occurred during Admin setup:\n" + ex.Message
                );
            }
        }
    }
}