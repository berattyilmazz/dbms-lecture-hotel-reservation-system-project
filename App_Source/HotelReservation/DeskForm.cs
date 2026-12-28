using System.Data;
using System.Text.RegularExpressions;

namespace HotelReservation;

// Shared layout for operational screens. Sizes below are in 96-DPI units.
internal class DeskForm : UserControl
{
    private readonly Panel viewport = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Panel page = new() { TabStop = false };
    private readonly List<(Control Control, int Height, int Tab, bool Stretch)> rows = new();
    private readonly List<RoundedButton> tabs = new();
    private int current, maxWidth;
    private bool busy;
    
    private readonly Label heading;
    private static readonly Color Brick = Color.FromArgb(143, 59, 48);
    protected int Px(int n) => LogicalToDeviceUnits(n);

    protected DeskForm()
    {
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI",10);
        ForeColor = HotelTheme.Ink;
        BackColor = HotelTheme.Sand;
        TabStop = false;
        DoubleBuffered = true;
        Controls.Add(viewport);
        viewport.Controls.Add(page);

        heading = Caption("",22,true);
        Row(heading,46);
        viewport.ClientSizeChanged += (_,_) => Arrange();
        DpiChangedAfterParent += (_,_) => Arrange();

        
    }

    protected void Finish(string name,int width = 1020,int height = 670,int limit = 1400)
    {
        Text = heading.Text = name;

        maxWidth = limit;
        Arrange();
    }

    protected event EventHandler? Shown;

    internal void RefreshLayout()
    {
        Arrange();
        Invalidate(true);
    }

    internal void ActivatePage()
    {
        Arrange();
        Ui.Apply(this);
        Arrange();
        Shown?.Invoke(this, EventArgs.Empty);
    }

    protected static Label Caption(string text,float size=10,bool serif=false) => new()
    {
        Text=text, AutoEllipsis=true, UseMnemonic=false,
        Font=new Font(serif ? "Georgia" : "Segoe UI",size),
        ForeColor=serif ? HotelTheme.Khaki : HotelTheme.Ink,
        TextAlign=ContentAlignment.MiddleLeft
    };

    protected void Row(Control child,int height,int tab=-1,bool stretch=false)
    {
        child.TabIndex=rows.Count;
        rows.Add((child,height,tab,stretch));
        page.Controls.Add(child);
    }

    private sealed class Strip : Panel
    {
        public int UnitWidth, MaxCols, CellHeight;
        public bool Buttons;
        public Strip() { DoubleBuffered=true; }
    }

    protected void Fields(int columns,params Control[] controls) => Group(-1,columns,166,66,false,controls);
    protected void Actions(params Control[] controls) => Buttons(-1,controls);
    protected void Buttons(int tab,params Control[] controls)
    {
        int min = controls.Max(c=>Math.Max(102,TextRenderer.MeasureText(c.Text,c.Font).Width*96/DeviceDpi+36));
        Group(tab,controls.Length,min,38,true,controls);
    }

    protected void Group(int tab,int columns,int min,int height,bool buttons,params Control[] controls)
    {
        var strip = new Strip { UnitWidth=min, MaxCols=columns, CellHeight=height, Buttons=buttons };
        for(int i=0;i<controls.Length;i++) controls[i].TabIndex=i;
        strip.Controls.AddRange(controls);
        Row(strip,height,tab);
    }

    private int Fit(Strip strip,int width)
    {
        int spacing=Px(10), cell=Px(strip.CellHeight);
        if(strip.Buttons || strip.Controls[0] is RoundedButton)
            strip.UnitWidth=strip.Controls.Cast<Control>().Max(c=>Math.Max(104,TextRenderer.MeasureText(c.Text,c.Font).Width*96/DeviceDpi+26));
        int cols=Math.Clamp((width+spacing)/(Px(strip.UnitWidth)+spacing),1,strip.MaxCols);
        int count=strip.Controls.Count;
        if(count==4 && cols==3) cols=2;
        if(count==6 && cols is 4 or 5) cols=3;
        int used=strip.Buttons ? Math.Min(width,cols*Px(strip.UnitWidth+18)+(cols-1)*spacing) : width;
        for(int i=0;i<count;i++)
        {
            int c=i%cols;
            int start=c*(used+spacing)/cols;
            int end=(c+1)*(used+spacing)/cols-spacing;
            strip.Controls[i].SetBounds(start,i/cols*(cell+spacing),end-start,cell);
        }
        return ((count+cols-1)/cols)*(cell+spacing)-spacing;
    }

    private void Arrange()
    {
        if (busy || maxWidth==0 || viewport.Width<=0) return;
        busy=true;
        try
        {
            int pad=Px(viewport.Width<Px(700)?14:26), gap=Px(13);
            Ui.Write(heading, Text == "Reservations and payments" && viewport.Width < Px(440) ? "Reservations" : Text);
            int width=Math.Max(1,Math.Min(Px(maxWidth),viewport.Width-pad*2));
            var active=rows.Where(r=>r.Tab<0 || r.Tab==current).ToArray();
            int[] heights=new int[active.Length];
            int Measure()
            {
                for(int i=0;i<active.Length;i++)
                    heights[i]=active[i].Control is Strip s ? Fit(s,width) : Px(active[i].Height);
                return heights.Sum()+gap*(active.Length-1);
            }
            int total=Measure();
            if(total+2*pad>viewport.Height)
            {
                width=Math.Max(1,Math.Min(Px(maxWidth),viewport.Width-pad*2-SystemInformation.VerticalScrollBarWidth));
                total=Measure();
            }
            int stretch=active.Count(r=>r.Stretch);
            int extra=stretch==0?0:Math.Max(0,viewport.Height-pad*2-total)/stretch;
            int y=0;
            page.SuspendLayout();
            foreach(var item in rows) item.Control.Visible=item.Tab<0 || item.Tab==current;
            for(int i=0;i<active.Length;i++)
            {
                int height=heights[i]+(active[i].Stretch?extra:0);
                active[i].Control.SetBounds(0,y,width,height);
                y+=height+gap;
            }
            int h=y-gap;
            page.ResumeLayout(true);
            viewport.AutoScrollMinSize=new Size(0,h+pad*2);
            page.SetBounds(Math.Max(pad,(viewport.ClientSize.Width-width)/2),
                pad+viewport.AutoScrollPosition.Y,width,h);
            viewport.PerformLayout();
        }
        finally {busy=false;}
    }

    protected void Tabs(params string[] names)
    {
        foreach(string text in names)
        {
            int i=tabs.Count;
            tabs.Add(ActionButton(text,(_,_)=>ShowTab(i)));
        }
        Group(-1,names.Length,108,38,false,tabs.ToArray());
        ShowTab(0);
    }

    protected void ShowTab(int index)
    {
        current=index;
        viewport.AutoScrollPosition=Point.Empty;
        for(int i=0;i<tabs.Count;i++)
        {
            HotelTheme.StyleButton(tabs[i],i==index);
            tabs[i].AccessibleDescription=i==index?"Selected":"";
        }
        Arrange();
    }

    protected RoundedButton ActionButton(string text,EventHandler handler,bool enabled=true,
        bool primary=false,bool danger=false)
    {
        var button=new RoundedButton { Text=text,Enabled=enabled,AccessibleName=text };
        HotelTheme.StyleButton(button,primary);
        if(danger)
        {
            button.ForeColor=button.FlatAppearance.BorderColor=Brick;
            button.FlatAppearance.MouseOverBackColor=Color.FromArgb(242,212,201);
            button.FlatAppearance.MouseDownBackColor=Color.FromArgb(230,190,176);
        }
        button.Click+=handler;
        return button;
    }

    protected static TextBox Input(int length=32767) => new() { MaxLength=length };
    protected static DeskChoice Choice() => new();
    protected static CheckBox Check(string caption) => new() {Text=caption,Cursor=Cursors.Hand,AutoEllipsis=true};

    protected Control AlignedButton(RoundedButton button)
    {
        var host = new Panel();
        host.Controls.Add(button);
        host.Resize += (_,_) => button.SetBounds(0,Px(25), Math.Min(host.Width,Px(158)),Px(41));
        return host;
    }

    protected Control Field(string name, Control input)
    {
        var wrapper=new Panel();
        var label=Caption(name);
        var outline=new RoundedPanel(0){Padding=Padding.Empty};
        input.AccessibleName=name;
        input.BackColor=HotelTheme.Paper;
        input.ForeColor=HotelTheme.Ink;
        if(input is TextBox text) text.BorderStyle=BorderStyle.None;
        outline.Controls.Add(input);
        outline.Click+=(_,_)=>{ if(input is DeskPicker picker) picker.Toggle(); else input.Focus(); };
        label.Click+=(_,_)=>input.Focus();
        input.Enter+=(_,_)=>{outline.ForeColor=HotelTheme.Khaki;outline.Invalidate();};
        input.Leave+=(_,_)=>{outline.ForeColor=Color.FromArgb(175,162,143);outline.Invalidate();};
        wrapper.Controls.AddRange(new Control[]{label,outline});
        void LayoutField()
        {
            int top=Px(25);
            label.SetBounds(Px(3),0,wrapper.Width-Px(4),Px(22));
            outline.SetBounds(0,top,wrapper.Width,Math.Max(1,wrapper.Height-top));
            int inset=Px(16);
            input.SetBounds(inset,(outline.Height-input.PreferredSize.Height)/2,
                Math.Max(1,outline.Width-inset*2),input.PreferredSize.Height);
        }
        wrapper.Resize+=(_,_)=>LayoutField();
        input.FontChanged+=(_,_)=>LayoutField();
        return wrapper;
    }

    protected DataGridView Table(string caption,int tab=-1,int height=180,string empty="No records to display.",TextBox? search=null,bool horizontalScroll=false)
    {
        var box=new RoundedPanel { Padding=Padding.Empty };
        var label=Caption(caption,15,true);
        var count=Caption("",9);
        label.BackColor=count.BackColor=HotelTheme.Paper;
        count.TextAlign=ContentAlignment.MiddleRight;
        count.ForeColor=Color.FromArgb(100,84,68);
        var grid=new HotelGrid {
            AccessibleName=caption,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,EnableHeadersVisualStyles=false,
            BackgroundColor=HotelTheme.Paper,BorderStyle=BorderStyle.None,GridColor=Color.FromArgb(232,223,211),
            CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        };
        grid.RowTemplate.Height=Px(35);
        grid.CellFormatting+=Ui.FormatCell;
        var badgeFont = new Font("Segoe UI Semibold", 9f);
        grid.Disposed += (_, _) => badgeFont.Dispose();
        grid.CellPainting += HotelCells.Paint;
        grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle {
            BackColor=HotelTheme.Sand,ForeColor=HotelTheme.Khaki,SelectionBackColor=HotelTheme.Sand,
            SelectionForeColor=HotelTheme.Khaki,Font=new Font("Segoe UI Semibold",9.5f),
            WrapMode=DataGridViewTriState.False
        };
        grid.DefaultCellStyle=new DataGridViewCellStyle {
            BackColor=HotelTheme.Paper,ForeColor=HotelTheme.Ink,
            SelectionBackColor=HotelTheme.Khaki,SelectionForeColor=HotelTheme.Paper
        };
        grid.DataBindingComplete+=(_,_)=>{
            if (grid.Columns.Count==0) return;
            grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
            foreach (DataGridViewColumn c in grid.Columns)
            {
            if (horizontalScroll)
            {
                c.HeaderText=c.Name switch {
                    "ReservationId" => "Reservation ID",
                    "CustomerId" => "Customer ID",
                    "RoomTypeId" => "Room Type ID",
                    "PaymentId" => "Payment ID",
                    "RoomNumber" => "Room",
                    "CheckInDate" => "Check-in",
                    "CheckOutDate" => "Check-out",
                    "FloorNumber" => "Floor",
                    "NationalId" => "National ID",
                    "PassportNo" => "Passport",
                    "UserName" => "Username",
                    "CanUpdate" => "Update",
                    "CanRead" => "Read",
                    "CanDelete" => "Delete",
                    "CanInsert" => "Insert",
                    "IsActive" => "Active",
                    "NightlyPrice" => "Nightly rate",
                    _ => Regex.Replace(c.Name,"(?<!^)[A-Z]"," $0")
                };
                if (c.ValueType == typeof(decimal))
                {
                    c.DefaultCellStyle.Format = "N2";
                    c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                if (c.Name is "CheckInDate" or "CheckOutDate" or "StartDate" or "EndDate")
                    c.DefaultCellStyle.Format = "dd.MM.yyyy";
                if (c.Name is "DeletedAt" or "CreatedAt" or "PaymentDate" or "LastPaymentDate")
                    c.DefaultCellStyle.Format = "dd.MM.yyyy HH:mm";
                if (c.Name == "Status")
                    c.DefaultCellStyle.Font = badgeFont;
                c.MinimumWidth = Px(68);
                continue;
            }
            c.HeaderText=c.Name switch {
                "ReservationId" or "PaymentId" or "CustomerId" => "ID", "RoomNumber"=>"Room",
                "CheckInDate"=>"Check-in", "CheckOutDate"=>"Check-out","FloorNumber"=>"Floor",
                "NationalId"=>"National ID","PassportNo"=>"Passport","UserName"=>"Username",
                "CanUpdate"=>"Update","CanRead"=>"Read","CanDelete"=>"Delete","CanInsert"=>"Insert",
                "IsActive"=>"Active","NightlyPrice"=>"Nightly rate",
                _=>Regex.Replace(c.Name,"(?<!^)[A-Z]"," $0")
            };
            if(c.ValueType==typeof(decimal)) c.DefaultCellStyle.Format="N2";
            if(c.Name is "CheckInDate" or "CheckOutDate") c.DefaultCellStyle.Format="dd.MM.yyyy";
            if(c.Name is "DeletedAt" or "CreatedAt" or "PaymentDate") c.DefaultCellStyle.Format="dd.MM.yyyy HH:mm";
            int unit=c.HeaderText switch {
                "ID"=>55, "Floor" or "Room" or "Read" or "Active" or "Delete" or "Insert" or "Update"=>78,
                "Email" or "Customer" or "Customer Name"=>180, "Created At" or "Deleted At" or "Payment Date"=>158,
                "Status" or "Nightly rate" =>120, _=>128
            };
            if (caption == "Reservations")
            {
                unit = c.Name switch
                {
                    "ReservationId" => 40, "Customer" => 116, "RoomNumber" => 59,
                    "CheckInDate" or "CheckOutDate" => 98, "TotalAmount" => 108,
                    "Paid" => 77, "Status" => 105, _ => unit
                };
            }
            if (c.Name == "Status")
            {
                unit = 112;
                c.DefaultCellStyle.Font = badgeFont;
            }
            if (c.Name == "RoomType") unit = 136;
            c.MinimumWidth=Px(unit);
            c.FillWeight=unit;
            }
            if (horizontalScroll)
            {
                Ui.Headers(grid);
                if (grid.Columns.Count > 8)
                {
                    grid.ScrollBars = ScrollBars.Both;
                    grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
                }
                else
                {
                    grid.ScrollBars = ScrollBars.Vertical;
                    grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                }
                return;
            }
            grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
            Ui.Headers(grid);
        };
        grid.CellPainting+=(_,e)=>{
            if(e.RowIndex<0 || e.ColumnIndex<0 || grid.Columns[e.ColumnIndex] is not DataGridViewCheckBoxColumn || e.Graphics is null) return;
            e.PaintBackground(e.CellBounds,true);
            var rect=e.CellBounds;
            int n=Px(14);
            var mark=new Rectangle(rect.X+(rect.Width-n)/2,rect.Y+(rect.Height-n)/2,n,n);
            bool on=e.Value is true;
            var ink=(e.State & DataGridViewElementStates.Selected)!=0 ? HotelTheme.Paper : HotelTheme.Khaki;
            RoundedShape.Draw(e.Graphics,mark,on?ink:Color.Transparent,ink,1,Px(4));
            if(on)
            {
                using var pen=new Pen(ink==HotelTheme.Paper?HotelTheme.Khaki:HotelTheme.Paper,Math.Max(1,Px(2)));
                e.Graphics.DrawLines(pen,new[]{new Point(mark.X+n/5,mark.Y+n/2),new Point(mark.X+2*n/5,mark.Y+7*n/10),new Point(mark.X+4*n/5,mark.Y+n/4)});
            }
            e.Handled=true;
        };
        grid.Paint+=(_,e)=>{
            if(grid.Rows.Count!=0)return;
            var area=grid.ClientRectangle;
            if(grid.Columns.Count>0){area.Y+=grid.ColumnHeadersHeight;area.Height-=grid.ColumnHeadersHeight;}
            TextRenderer.DrawText(e.Graphics,Ui.T(empty),grid.Font,area,HotelTheme.Khaki,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
        };
        grid.DataBindingComplete+=(_,_)=>Ui.Write(count,grid.Rows.Count==1?"1 record":$"{grid.Rows.Count} records");
        grid.DataSourceChanged+=(_,_)=>{if(grid.DataSource==null)count.Text="";};
        RoundedPanel? searchBox = null;
        if (search != null)
        {
            searchBox = new RoundedPanel(0) { Padding = Padding.Empty };
            search.BorderStyle = BorderStyle.None;
            search.BackColor = HotelTheme.Paper;
            search.ForeColor = HotelTheme.Ink;
            searchBox.Controls.Add(search);
            var icon = new Panel { BackColor=HotelTheme.Paper, Cursor=Cursors.IBeam };
            searchBox.Controls.Add(icon);
            icon.Click += (_, _) => search.Focus();
            searchBox.Resize += (_, _) => icon.SetBounds(Px(10),(searchBox.Height-Px(18))/2,Px(18),Px(18));
            icon.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pen = new Pen(HotelTheme.Khaki, Math.Max(1f, DeviceDpi / 72f));
                int x = Px(2), y = Px(2);
                g.DrawEllipse(pen, x, y, Px(9), Px(9));
                g.DrawLine(pen, x+Px(8), y+Px(8), x+Px(13), y+Px(13));
            };
            searchBox.Click += (_, _) => search.Focus();
            search.Enter += (_, _) => { searchBox.ForeColor = HotelTheme.Khaki; searchBox.Invalidate(); };
            search.Leave += (_, _) => { searchBox.ForeColor = Color.FromArgb(175,162,143); searchBox.Invalidate(); };
            box.Controls.Add(searchBox);
        }
        box.Controls.AddRange(new Control[]{label,count,grid});
        box.Resize+=(_,_)=>{
            label.SetBounds(Px(16),Px(6),Math.Max(1,box.Width-Px(122)),Px(38));
            count.SetBounds(box.Width-Px(108),Px(6),Px(90),Px(38));
            int gridTop = Px(48);
            if (searchBox != null && search != null)
            {
                bool stacked = box.Width < Px(560);
                int w = stacked ? box.Width - Px(24) : Math.Min(Px(296), box.Width * 39 / 100);
                int x = stacked ? Px(12) : count.Left - w;
                searchBox.SetBounds(x, stacked ? Px(48) : Px(8), Math.Max(1,w), Px(34));
                search.SetBounds(Px(32), (searchBox.Height-search.PreferredHeight)/2,
                    Math.Max(1,w-Px(44)), search.PreferredHeight);
                if (!stacked) label.Width = Math.Max(1,x-label.Left-Px(8));
                gridTop = searchBox.Bottom + Px(8);
            }
            grid.SetBounds(Px(12),gridTop,Math.Max(1,box.Width-Px(24)),Math.Max(1,box.Height-gridTop-Px(14)));
            grid.ColumnHeadersHeight=Px(32);
            grid.RowTemplate.Height=Px(35);
        };
        Row(box,height,tab,true);
        return grid;
    }
}

internal static class HotelCells
{
    // Artwork is drawn in a 20-unit square so it follows display scaling.
    public static int DrawRoomIcon(Graphics g, string type, Rectangle area, int size, bool selected)
    {
        if (type is not ("Single" or "Double" or "Suite") || area.Width < size * 2) return 0;
        var saved = g.Save();
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TranslateTransform(area.Left, area.Top + (area.Height - size) / 2f);
        g.ScaleTransform(size / 20f, size / 20f);
        using var pen = new Pen(selected ? HotelTheme.Paper : HotelTheme.Khaki, 1.55f)
        {
            StartCap = System.Drawing.Drawing2D.LineCap.Round,
            EndCap = System.Drawing.Drawing2D.LineCap.Round,
            LineJoin = System.Drawing.Drawing2D.LineJoin.Round
        };
        if (type == "Suite")
        {
            g.DrawPolygon(pen, new PointF[] {new(2,6),new(6.5f,9),new(10,3),new(13.5f,9),
                new(18,6),new(16,14),new(4,14)});
            g.DrawLine(pen, 4.5f, 17, 15.5f, 17);
        }
        else if (type == "Double")
        {
            g.DrawEllipse(pen, 3.4f, 4, 5.4f, 5.4f);
            g.DrawEllipse(pen, 11.2f, 4, 5.4f, 5.4f);
            g.DrawArc(pen, 1.2f, 11.5f, 9.8f, 9f, 180, 180);
            g.DrawArc(pen, 11.8f, 11.5f, 7, 9f, 255, 105);
        }
        else
        {
            g.DrawEllipse(pen, 6.8f, 2.5f, 6.4f, 6.4f);
            g.DrawArc(pen, 3.8f, 11, 12.4f, 11.5f, 180, 180);
        }
        g.Restore(saved);
        return size + size / 3;
    }

    public static void Paint(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || sender is not DataGridView grid ||
            e.Graphics is not Graphics g || e.Value is not string statusKey) return;
        int Px(int n) => grid.LogicalToDeviceUnits(n);
        var column = grid.Columns[e.ColumnIndex];
        if (column.Name == "RoomType" && statusKey is "Single" or "Double" or "Suite")
        {
            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            var area = Rectangle.Inflate(e.CellBounds, -Px(3), 0);
            var offset = DrawRoomIcon(g, statusKey, area, Px(18), selected);
            area.X += offset;
            area.Width -= offset;
            TextRenderer.DrawText(g, Ui.T(statusKey), e.CellStyle?.Font ?? grid.Font, area,
                selected ? HotelTheme.Paper : HotelTheme.Ink, TextFormatFlags.NoPrefix |
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping);
            e.Handled = true;
            return;
        }
        if (column.Name != "Status") return;
        if (statusKey == "CheckedIn") statusKey = "Checked in";
        // Match the stored status, but measure and render the localized label.
        var (fill, ink) = statusKey switch
        {
            "Checked in" or "Available" => (Color.FromArgb(211, 239, 219), Color.FromArgb(22, 99, 60)),
            "Completed" => (Color.FromArgb(220, 236, 221), Color.FromArgb(45, 91, 57)),
            "Reserved" or "Cancelled" or "Occupied" => (Color.FromArgb(252, 221, 215), Color.FromArgb(154, 44, 35)),
            "Maintenance" or "Pending" => (Color.FromArgb(248, 231, 195), Color.FromArgb(123, 71, 14)),
            _ => (Color.Empty, Color.Empty)
        };
        if (fill.IsEmpty) return;
        var cell = e.CellBounds;
        var label = Ui.T(statusKey);
        var font = grid.Columns[e.ColumnIndex].DefaultCellStyle.Font ?? grid.Font;
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
            | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter
            | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping;
        var size = TextRenderer.MeasureText(g, label, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        int w = Math.Min(cell.Width - Px(6), size.Width + Px(22));
        int h = Math.Min(cell.Height - Px(6), Math.Max(Px(24), size.Height + Px(4)));
        if (w < 8 || h < 8) return;

        e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
        var pill = new Rectangle(cell.X + Px(3), cell.Y + (cell.Height - h) / 2, w, h);
        RoundedShape.Draw(g, pill, fill, fill, 1);
        TextRenderer.DrawText(g, label, font, pill, ink, flags);
        e.Handled = true;
    }
}

internal sealed class HotelGrid : DataGridView
{
    private int hoverRow = -1;

    public HotelGrid()
    {
        DoubleBuffered = true;
        Scroll += (_, _) => SetHover(-1);
        DataSourceChanged += (_, _) => SetHover(-1);
        Sorted += (_, _) => SetHover(-1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsDisposed || Disposing) return;
        SetHover(HitTest(e.X, e.Y).RowIndex);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        SetHover(-1);
        base.OnMouseLeave(e);
    }

    private void SetHover(int next)
    {
        if (next == hoverRow) return;
        int previous = hoverRow;
        hoverRow = next;
        if (previous >= 0 && previous < RowCount) InvalidateRow(previous);
        if (next >= 0 && next < RowCount) InvalidateRow(next);
    }

    protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
    {
        base.OnCellFormatting(e);
        if (e.RowIndex >= 0 && e.RowIndex == hoverRow && e.CellStyle != null)
            e.CellStyle.BackColor = HotelTheme.Sand;
    }
}
