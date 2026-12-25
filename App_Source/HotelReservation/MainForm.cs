using System.Globalization;

namespace HotelReservation;

internal sealed class MainForm : HotelWindow
{
    private static CultureInfo English => Ui.Culture;
    private DateTime? dayShown;
    internal override void TranslateWindow()
    {
        base.TranslateWindow();
        if (dayShown.HasValue) date.Text=dayShown.Value.ToString("dddd, d MMMM yyyy", Ui.Culture);
        foreach(var item in links) tips.SetToolTip(item,item.Text);
        tips.SetToolTip(brand,Ui.T("Front desk"));
        activePage?.RefreshLayout();
        Arrange();
    }
    private readonly Panel body = new() { Dock = DockStyle.Fill };
    private readonly Panel sidebar = new() { BackColor = HotelTheme.Khaki, AutoScroll = true };
    private readonly Label brand = LabelFor("Front desk", 18, true);
    private readonly Label date = LabelFor("", 10);
    private readonly Label title = LabelFor("Overview", 24, true);
    private readonly Label user = LabelFor(UserSession.UserName, 10);
    private readonly Label section = LabelFor("Today's arrivals and departures", 15, true);
    private readonly Label status = LabelFor("", 9);
    private readonly Label message = LabelFor("Loading today's schedule…", 11);
    private readonly RoundedPanel schedule = new();
    private readonly RoundedButton refresh = new() { Text = "Refresh" };
    private readonly DataGridView grid = new HotelGrid();
    private readonly List<Nav> links = new();
    private readonly List<RoundedPanel> cards = new();
    private readonly List<Label> numbers = new();
    private readonly ToolTip tips = new();
    private readonly CancellationTokenSource lifetime = new();
    private bool loading, again;
    private DeskForm? activePage;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 60000 };

    public MainForm()
    {
        SuspendLayout();
        Text = "Hotel Reservation System";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        BackColor = HotelTheme.Sand;
        ForeColor = HotelTheme.Ink;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 690);
        MinimumSize = new Size(500, 540);
        Controls.Add(body);
        AddTitleBar();
        body.Controls.AddRange(new Control[] { sidebar, title, date, refresh, status, schedule });
        sidebar.Controls.AddRange(new Control[] { brand, user });
        brand.ForeColor = user.ForeColor = HotelTheme.Sand;
        user.Name="AccountName";
        tips.SetToolTip(user, UserSession.UserName);
        tips.SetToolTip(brand, "Front desk");
        date.ForeColor = status.ForeColor = Color.FromArgb(100, 84, 68);
        HotelTheme.StyleButton(refresh);
        refresh.Click += (_, _) => Reload();
        refresh.Visible = UserSession.CanRead;
        if (UserSession.CanRead)
        {
            Link("Overview", '\uE80F', ShowOverview, true);
            Link("Reservations", '\uE787', () => OpenPage("Reservations", () => new ReservationForm()));
            Link("Rooms", '\uE8D7', () => OpenPage("Rooms", () => new RoomForm()));
            Link("Customers", '\uE716', () => OpenPage("Customers", () => new CustomerForm()));
            Link("Reports", '\uE9D9', () => OpenPage("Reports", () => new ReportsForm()));
            Link("Deleted records", '\uE74D', () => OpenPage("Deleted records", () => new DeletedRecordsForm()));
        }
        if (UserSession.IsAdmin)
        {
            Link("User management", '\uE8D4', () => OpenPage("User management", () => new AdminForm(), true));
            Link("Backup and restore", '\uE896', () => OpenPage("Backup and restore", () => new BackupRestoreForm(), true));
        }
        Link("Log out", '\uE8AC', Close);

        foreach (string name in new[] { "Available tonight", "Occupied now", "Arrivals today", "Departures today" })
        {
            var card = new RoundedPanel();
            var label = LabelFor(name, 10);
            var number = LabelFor("—", 23, true);
            card.Controls.AddRange(new Control[] { label, number });
            body.Controls.Add(card);
            cards.Add(card);
            numbers.Add(number);
        }
        InitGrid();
        schedule.Controls.AddRange(new Control[] { section, grid, message });
        message.TextAlign = ContentAlignment.MiddleCenter;
        message.BackColor = section.BackColor = HotelTheme.Paper;
        message.BringToFront();
        if (!UserSession.CanRead)
        {
            foreach (var card in cards) card.Hide();
            section.Text = "Access";
            Ui.Write(message,"Your account does not have permission to view hotel records.");
            message.AutoEllipsis = false;
            grid.Hide();
        }
        body.SizeChanged += (_, _) => Arrange();
        DpiChanged += (_, _) => BeginInvoke(new Action(Arrange));
        timer.Tick += (_, _) => { if (Enabled && WindowState != FormWindowState.Minimized) Reload(); };
        Shown += (_, _) =>
        {
            Arrange();
            if (UserSession.CanRead) { Reload(); timer.Start(); }
        };
        ResumeLayout(true);
        Arrange();
    }

    private static Label LabelFor(string text, float size, bool heading = false) => new()
    {
        Text = text, AutoEllipsis = true, UseMnemonic = false,
        TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent,
        ForeColor = heading ? HotelTheme.Khaki : HotelTheme.Ink,
        Font = new Font(heading ? "Georgia" : "Segoe UI", size)
    };

    private void Link(string text, char icon, Action action, bool current = false)
    {
        var link = new Nav(text, icon, current) { Name=text };
        link.Click += (_, _) => action();
        links.Add(link);
        tips.SetToolTip(link, text);
        sidebar.Controls.Add(link);
    }

    private void ShowOverview()
    {
        if (!UserSession.CanRead) return;
        if (activePage != null)
        {
            activePage.Dispose();
            activePage = null;
            foreach (Control c in body.Controls) c.Visible = true;
            Arrange();
        }
        SelectLink("Overview");
        Reload();
        timer.Start();
    }

    private void SelectLink(string text)
    {
        foreach (var link in links)
        {
            link.SetCurrent(link.Name == text);
        }
    }

    private void OpenPage(string name, Func<DeskForm> create, bool admin = false)
    {
        if (admin ? !UserSession.IsAdmin : !UserSession.CanRead) return;
        if (activePage?.Name == name) return;
        var next = create();
        next.Name = name;
        timer.Stop();
        body.SuspendLayout();
        try
        {
            activePage?.Dispose();
            foreach (Control c in body.Controls)
                if (c != sidebar) c.Visible = false;
            activePage = next;
            next.SetBounds(sidebar.Right, 0, body.ClientSize.Width - sidebar.Right, body.ClientSize.Height);
            body.Controls.Add(next);
            SelectLink(name);
        }
        finally { body.ResumeLayout(true); }
        Arrange();
        next.ActivatePage();
    }


    private int Px(int value) => LogicalToDeviceUnits(value);

    private void Arrange()
    {
        int w = body.ClientSize.Width, h = body.ClientSize.Height;
        if (w < Px(300) || h < Px(200)) return;
        bool compact = w < Px(940);
        int rail = Px(compact ? 68 : 214);
        int pad = Px(w < Px(700) ? 14 : 26), gap = Px(12);
        int x = rail + pad, width = w - x - pad;
        sidebar.SetBounds(0, 0, rail, h);
        int menuHeight = Px(82 + links.Count * 44 + 50);
        sidebar.AutoScrollMinSize = new Size(0, menuHeight);
        int y0 = sidebar.AutoScrollPosition.Y, sw = sidebar.ClientSize.Width;
        Ui.Write(brand,compact ? "FD" : "Front desk");
        brand.TextAlign = compact ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
        brand.SetBounds(compact ? 0 : Px(24), y0 + Px(17), compact ? sw : sw - Px(28), Px(42));
        int logout = Math.Max(menuHeight, h) - Px(54);
        user.Visible = !compact;
        user.SetBounds(Px(24), y0 + logout - Px(34), sw - Px(30), Px(26));
        for (int i = 0; i < links.Count; i++)
        {
            var item = links[i];
            item.Compact = compact;
            int inset = Px(compact ? 5 : 10);
            item.SetBounds(inset, y0 + (i == links.Count-1 ? logout : Px(78 + 44*i)), sw - inset*2, Px(38));
        }
        if (activePage != null)
        {
            activePage.SetBounds(rail, 0, w-rail, h);
            return;
        }
        title.SetBounds(x, Px(12), width-Px(106), Px(48));
        date.SetBounds(x+Px(2), Px(60), width, Px(24));
        refresh.SetBounds(x + width-Px(102), Px(22), Px(102), Px(36));

        int columns = width >= Px(688) ? 4 : 2;
        int top = Px(98), row = Px(columns == 4 ? 94 : 78);
        int col = (width + gap) / columns;
        for (int i=0;i<cards.Count;i++)
        {
            int n = i % columns;
            var c = cards[i];
            int cw = n == columns-1 ? width - n*col : col-gap;
            c.SetBounds(x + n*col, top + (i/columns)*(row+gap), cw, row);
            int inset = Px(cw < Px(165) ? 10 : 16);
            c.Controls[0].SetBounds(inset, Px(columns == 4 ? 12 : 6), cw-inset*2, Px(24));
            c.Controls[1].SetBounds(inset, row-Px(columns == 4 ? 56 : 48), cw-inset*2, Px(44));
        }
        if (UserSession.CanRead) top += (4 / columns) * (row + gap);
        int height = Math.Max(Px(110), h - top - Px(38));
        schedule.SetBounds(x, top, width, height);
        Ui.Write(section,!UserSession.CanRead ? "Access" : width < Px(425) ? "Today's schedule" : "Today's arrivals and departures");
        section.SetBounds(Px(16), Px(8), width-Px(32), Px(37));
        grid.SetBounds(Px(12), Px(50), width-Px(24), height-Px(64));
        message.Bounds = grid.Bounds;
        status.SetBounds(x+Px(2), top+height+Px(3), width-Px(4), Px(28));
        grid.Columns["In"]!.Visible = grid.Columns["Out"]!.Visible = width >= Px(720);
        grid.Columns["Status"]!.Visible = width >= Px(475);
        grid.ColumnHeadersHeight = Px(32);
        grid.RowTemplate.Height = Px(36);
    }

    private void InitGrid()
    {
        grid.CellFormatting += Ui.FormatCell;
        grid.CellPainting += HotelCells.Paint;
        var badgeFont = new Font("Segoe UI Semibold", 9f);
        grid.Disposed += (_, _) => badgeFont.Dispose();
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = grid.MultiSelect = grid.EnableHeadersVisualStyles = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = HotelTheme.Paper;
        grid.BorderStyle = BorderStyle.None;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(232,223,211);
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle {
            BackColor = HotelTheme.Sand, SelectionBackColor = HotelTheme.Sand,
            ForeColor = HotelTheme.Khaki, SelectionForeColor = HotelTheme.Khaki,
            WrapMode = DataGridViewTriState.False, Font = new Font("Segoe UI Semibold", 9.5f)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle {
            BackColor = HotelTheme.Paper, ForeColor = HotelTheme.Ink,
            SelectionBackColor = HotelTheme.Khaki, SelectionForeColor = HotelTheme.Paper
        };
        foreach (var (name, header, weight) in new[] {
            ("Guest","Guest",170), ("Room","Room",74), ("Visit","Visit",105),
            ("In","Check-in",100), ("Out","Check-out",100), ("Status","Status",115) })
            grid.Columns.Add(new DataGridViewTextBoxColumn {Name=name,HeaderText=header,FillWeight=weight});
        
        grid.Columns["Status"]!.DefaultCellStyle.Font = badgeFont;
        grid.Columns["In"]!.DefaultCellStyle.Format = grid.Columns["Out"]!.DefaultCellStyle.Format = "dd MMM";
        grid.Columns["In"]!.DefaultCellStyle.FormatProvider = grid.Columns["Out"]!.DefaultCellStyle.FormatProvider = English;
    }

    private void DisplayDay(DailyOverview data)
    {
        dayShown=data.Day;
        date.Text = data.Day.ToString("dddd, d MMMM yyyy", English);
        int arrivals = data.Visits.Count(v => v.Movement == "Arrival");
        int[] totals = {data.Free, data.Occupied, arrivals, data.Visits.Count-arrivals};
        for (int i=0;i<4;i++) numbers[i].Text = totals[i].ToString();
        grid.Rows.Clear();
        foreach (var v in data.Visits)
            grid.Rows.Add(v.Guest, v.Room, v.Movement, v.CheckIn, v.CheckOut, v.Status);
        grid.ClearSelection();
        Ui.Write(message,"No arrivals or departures scheduled for today.");
        message.Visible = data.Visits.Count == 0;
        grid.Visible = !message.Visible;
        Ui.Write(status,"Updated at " + DateTime.Now.ToString("HH:mm", English));
    }

    private async void Reload()
    {
        if (activePage != null || !UserSession.CanRead || IsDisposed || Disposing) return;
        if (loading) { again = true; return; }
        loading = true;
        refresh.Enabled = false;
        Ui.Write(status,"Refreshing…");
        try
        {
            var result = await DashboardService.LoadAsync(lifetime.Token);
            if (activePage == null && !IsDisposed && !Disposing && UserSession.CanRead) DisplayDay(result);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (activePage != null || IsDisposed || Disposing) return;
            foreach (var number in numbers) number.Text = "—";
            grid.Rows.Clear();
            grid.Hide();
            Ui.Write(message,"Schedule unavailable. Select Refresh to try again.");
            message.Show();
            Ui.Write(status,"Could not load hotel data.");
        }
        finally
        {
            loading = false;
            if (!IsDisposed && !Disposing)
            {
                refresh.Enabled = true;
                if (again) { again = false; Reload(); }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            timer.Dispose();
            lifetime.Cancel();
            lifetime.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class Nav : Button
    {
        private readonly char glyph;
        private bool selected;
        public void SetCurrent(bool value)
        {
            selected = value;
            AccessibleDescription = value ? "Current section" : "";
            Invalidate();
        }
        private bool over, down;
        public bool Compact { get; set; }
        public Nav(string label, char glyph, bool selected)
        {
            Text = AccessibleName = label;
            this.glyph = glyph;
            this.selected = selected;
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            DoubleBuffered = ResizeRedraw = true;
            MouseEnter += (_,_) => { over = true; Invalidate(); };
            MouseLeave += (_,_) => { over = false; Invalidate(); };
            MouseDown += (_,_) => { down = true; Invalidate(); };
            MouseCaptureChanged += (_,_) => { down = false; Invalidate(); };
            MouseUp += (_,_) => { down = false; Invalidate(); };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(HotelTheme.Khaki);
            Color fg = selected ? HotelTheme.Khaki : HotelTheme.Sand;
            Color bg = selected ? (over ? HotelTheme.Paper : HotelTheme.Sand) :
                down ? HotelTheme.Ink : over ? Color.FromArgb(95,89,60) : HotelTheme.Khaki;
            RoundedShape.Draw(g, ClientRectangle, bg, fg, Focused && ShowFocusCues ? 1 : 0);
            using var icon = new Font("Segoe MDL2 Assets", 12);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            int offset = LogicalToDeviceUnits(43);
            TextRenderer.DrawText(g, glyph.ToString(), icon, new Rectangle(0,0,Compact?Width:offset,Height),fg,
                flags | TextFormatFlags.HorizontalCenter);
            if (!Compact) TextRenderer.DrawText(g, Text, Font,
                new Rectangle(offset,0,Width-offset-LogicalToDeviceUnits(5),Height), fg, flags | TextFormatFlags.EndEllipsis);
        }
    }
}

