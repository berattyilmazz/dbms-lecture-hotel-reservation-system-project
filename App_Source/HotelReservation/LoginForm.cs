using System;
using System.Drawing;
using System.Windows.Forms;

namespace HotelReservation;

internal class LoginForm : HotelWindow
{
    private readonly TextBox txtUserName = new();
    private readonly TextBox txtPassword = new();

    private readonly RoundedButton reveal = new();

    private readonly Panel viewport = new();

    private readonly TableLayoutPanel content = new();

    public LoginForm()
    {
        SuspendLayout();

        // Pencere ayarları
        Text = "Hotel Reservation System";

        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;

        StartPosition = FormStartPosition.CenterScreen;

        FormBorderStyle = FormBorderStyle.Sizable;

        ClientSize = new Size(540, 540);
        MinimumSize = new Size(320, 320);

        Font = new Font("Segoe UI", 10f);

        BackColor = HotelTheme.Sand;
        ForeColor = HotelTheme.Ink;

        // Ana kapsayıcı
        viewport.Dock = DockStyle.Fill;
        viewport.AutoScroll = true;

        Controls.Add(viewport);
        AddTitleBar();

        content.ColumnCount = 1;

        content.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100)
        );

        content.Margin = Padding.Empty;

        viewport.Controls.Add(content);

        // Uygulama adı
        AddRow(new Label
        {
            Text = "HOTEL RESERVATION",

            Font = new Font(
                "Segoe UI",
                9f,
                FontStyle.Bold
            ),

            ForeColor = HotelTheme.Khaki,
            AutoSize = true
        });

        // Giriş başlığı
        AddRow(new Label
        {
            Text = "Sign in",

            Font = new Font(
                "Georgia",
                26f
            ),

            ForeColor = HotelTheme.Khaki,
            AutoSize = true

        }, 6);

        // Ayırıcı çizgi
        AddRow(new Panel
        {
            Height = 1,
            BackColor = Color.FromArgb(202, 189, 171)

        }, 14);

        // Kullanıcı adı ve parola ayarları
        txtUserName.MaxLength = 100;

        txtPassword.MaxLength = 128;
        txtPassword.UseSystemPasswordChar = true;

        // Kullanıcı adı etiketi
        AddRow(new Label
        {
            Text = "&Username",
            AutoSize = true

        }, 22);

        // Kullanıcı adı giriş kutusu
        AddRow(
            CreateField(txtUserName, false),
            6
        );

        // Parola etiketi
        AddRow(new Label
        {
            Text = "&Password",
            AutoSize = true

        }, 16);

        // Parola giriş kutusu
        AddRow(
            CreateField(txtPassword, true),
            6
        );

        // Giriş butonu
        var login = new RoundedButton
        {
            Text = "Sign in",

            Height = 46,

            Font = new Font(
                "Segoe UI",
                11f,
                FontStyle.Bold
            )
        };

        HotelTheme.StyleButton(login);

        login.Click += LoginButton_Click;

        AddRow(login, 24);

        AcceptButton = login;

        // İlk Admin hesabını oluşturma butonu
        var setup = new RoundedButton
        {
            Text = "Initial Admin Setup",
            Height = 42
        };

        HotelTheme.StyleButton(setup, false);

        setup.Click += SetupButton_Click;

        AddRow(setup, 10);

        // Pencere boyutu değiştiğinde
        viewport.ClientSizeChanged += (_, _) =>
            ArrangeLogin();

        // Ekran ölçeklendirmesi değiştiğinde
        DpiChanged += (_, _) =>
            BeginInvoke(new Action(ArrangeLogin));

        // İlk açılış
        Shown += (_, _) =>
        {
            ArrangeLogin();

            txtUserName.Focus();
        };

        ResumeLayout(true);

        ArrangeLogin();
    }

    // Kontrolleri düzenli satırlar halinde ekler
    private void AddRow(
        Control control,
        int gap = 0)
    {
        int row = content.RowCount++;

        content.RowStyles.Add(
            new RowStyle(SizeType.AutoSize)
        );

        control.TabIndex = row;

        control.Dock = DockStyle.Top;

        control.Margin = new Padding(
            0,
            gap,
            0,
            0
        );

        content.Controls.Add(
            control,
            0,
            row
        );
    }

    // Pencere boyutuna göre giriş panelini düzenler
    private void ArrangeLogin()
    {
        int gap = LogicalToDeviceUnits(20);

        int limit = LogicalToDeviceUnits(380);

        // İçeriğin ihtiyaç duyduğu yüksekliği hesapla
        int height = content.GetPreferredSize(
            new Size(limit, 0)
        ).Height;

        // Yükseklik yetersizse kaydırmayı etkinleştir
        viewport.AutoScrollMinSize = new Size(
            0,
            height + 2 * gap
        );

        // İçerik genişliğini pencereye göre ayarla
        int width = Math.Clamp(
            viewport.ClientSize.Width - 2 * gap,
            1,
            limit
        );

        // Yatay ortalama
        int x = Math.Max(
            gap,
            (viewport.ClientSize.Width - width) / 2
        );

        // Dikey ortalama
        int y = Math.Max(
            gap,
            (viewport.ClientSize.Height - height) / 2
        );

        // Kaydırma konumunu koru
        Point scroll = viewport.AutoScrollPosition;

        content.SetBounds(
            x + scroll.X,
            y + scroll.Y,
            width,
            height
        );

        viewport.PerformLayout();
    }

    // Ortak giriş kutusu tasarımı
    private Control CreateField(
        TextBox input,
        bool password)
    {
        var line = Color.FromArgb(
            175,
            162,
            143
        );

        // Dış çerçeve
        var border = new RoundedPanel(0)
        {
            Height = 44,

            Padding = new Padding(18, 3, 14, 3),

            ForeColor = line
        };

        // Giriş kutusunun iç yerleşimi
        var field = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,

            BackColor = Color.Transparent,

            Padding = Padding.Empty,

            ColumnCount = password ? 2 : 1,

            RowCount = 1
        };

        field.ColumnStyles.Add(
            new ColumnStyle(
                SizeType.Percent,
                100
            )
        );

        field.RowStyles.Add(
            new RowStyle(
                SizeType.Percent,
                100
            )
        );

        border.Controls.Add(field);
        border.Click += (_, _) => input.Focus();

        // Metin kutusu ayarları
        input.AccessibleName =
            password ? "Password" : "Username";

        input.BorderStyle = BorderStyle.None;

        input.Font = new Font(
            "Segoe UI",
            11f
        );

        input.BackColor = HotelTheme.Paper;

        input.ForeColor = HotelTheme.Ink;

        input.Anchor =
            AnchorStyles.Left |
            AnchorStyles.Right;

        input.Margin = Padding.Empty;

        input.TabIndex = 0;

        field.Controls.Add(
            input,
            0,
            0
        );

        // Kutunun boş alanına tıklanınca odaklan
        field.Click += (_, _) =>
            input.Focus();

        // Odaklanma efekti
        field.Enter += (_, _) =>
            border.ForeColor = HotelTheme.Khaki;

        field.Leave += (_, _) =>
            border.ForeColor = line;

        // Parola gösterme ve gizleme
        if (password)
        {
            field.ColumnStyles.Add(
                new ColumnStyle(SizeType.AutoSize)
            );

            Ui.Write(reveal,"Show");

            reveal.BackColor = HotelTheme.Paper;
            reveal.AutoSize = true;

            reveal.AutoSizeMode =
                AutoSizeMode.GrowAndShrink;

            reveal.MinimumSize = new Size(70, 0);

            reveal.TabIndex = 1;

            reveal.Anchor = AnchorStyles.None;

            reveal.FlatStyle = FlatStyle.Flat;

            reveal.FlatAppearance.BorderSize = 0;

            reveal.FlatAppearance.MouseOverBackColor =
                HotelTheme.Sand;

            reveal.FlatAppearance.MouseDownBackColor =
                Color.FromArgb(229, 216, 201);

            reveal.ForeColor = HotelTheme.Khaki;

            reveal.Cursor = Cursors.Hand;

            reveal.Click += (_, _) =>
            {
                input.UseSystemPasswordChar =
                    !input.UseSystemPasswordChar;

                Ui.Write(reveal, input.UseSystemPasswordChar ? "Show" : "Hide");

                input.Focus();

                input.SelectionStart =
                    input.TextLength;
            };

            field.Controls.Add(
                reveal,
                1,
                0
            );
        }

        return border;
    }

    // Parolayı yeniden gizler
    private void MaskPassword()
    {
        txtPassword.UseSystemPasswordChar = true;

        Ui.Write(reveal,"Show");
    }

    // Kullanıcı giriş işlemleri
    private void LoginButton_Click(
        object? sender,
        EventArgs e)
    {
        MaskPassword();

        string user = txtUserName.Text.Trim();

        if (user.Length == 0 ||
            txtPassword.TextLength == 0)
        {
            HotelNotice.Warning(this, "Please enter your username and password.");

            if (user.Length == 0)
            {
                txtUserName.Focus();
            }
            else
            {
                txtPassword.Focus();
            }

            return;
        }

        try
        {
            // Kullanıcı bilgilerini doğrula
            bool success = AuthService.Login(
                user,
                txtPassword.Text
            );

            txtPassword.Clear();

            if (!success)
            {
                HotelNotice.Warning(this, "Incorrect username or password.");

                txtPassword.Focus();

                return;
            }

            // Giriş başarılı
            Hide();

            try
            {
                using var main = new MainForm();

                main.ShowDialog();
            }
            finally
            {
                // Oturumu temizle
                UserSession.Clear();

                Show();

                txtPassword.Focus();
            }
        }
        catch (Exception ex)
        {
            txtPassword.Clear();

            HotelNotice.Error(this, "An error occurred during login:\n"
                + ex.Message);
        }
    }

    // İlk Admin hesabını oluşturur
    private void SetupButton_Click(
        object? sender,
        EventArgs e)
    {
        MaskPassword();

        try
        {
            // Daha önce kurulum yapılmış mı?
            if (!AuthService.NeedsInitialSetup())
            {
                HotelNotice.Info(this, "Initial setup has already been completed.");

                return;
            }

            string password = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(password)
                || password.Length < 10)
            {
                HotelNotice.Warning(this, "Enter an Admin password of at least 10 characters.");

                txtPassword.Focus();

                return;
            }

            // Admin hesabını oluştur
            AuthService.CreateInitialAdmin(password);

            txtUserName.Text = "Admin";

            txtPassword.Clear();

            HotelNotice.Success(this, "Admin account created. Enter your password to sign in.");

            txtPassword.Focus();
        }
        catch (Exception ex)
        {
            HotelNotice.Error(this, "An error occurred during Admin setup:\n"
                + ex.Message);
        }
    }
}



