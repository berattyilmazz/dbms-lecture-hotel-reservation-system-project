using System.Drawing.Drawing2D;

namespace HotelReservation;

internal sealed class HotelNotice : Form
{
    private enum Kind { Success, Warning, Error, Info, Confirm }
    private readonly Kind kind;
    private readonly Color accent, tint;
    private readonly Label title;
    private readonly Label text;
    private readonly Panel scroll = new() { AutoScroll = true };
    private readonly RoundedButton accept, dismiss;
    private readonly Button close;
    private readonly Form host;
    private int Px(int value) => LogicalToDeviceUnits(value);

    public static DialogResult Success(Control owner, string message) =>
        Open(owner, Kind.Success, "Success", message);
    public static DialogResult Warning(Control owner, string message) =>
        Open(owner, Kind.Warning, "Attention", message);
    public static DialogResult Error(Control owner, string message) =>
        Open(owner, Kind.Error, "Error", message);
    public static DialogResult Info(Control owner, string message) =>
        Open(owner, Kind.Info, "Information", message);
    public static DialogResult Confirm(Control owner, string message, string heading, string action) =>
        Open(owner, Kind.Confirm, heading, message, action);

    private static DialogResult Open(Control owner, Kind kind, string heading, string body, string action = "OK")
    {
        var parent = owner.FindForm() ?? Form.ActiveForm;
        if (parent == null || parent.IsDisposed) return DialogResult.Cancel;
        using var dialog = new HotelNotice(parent,kind,Ui.T(heading),Ui.Message(body),action);
        using var shade = new Form {
            FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
            Bounds = parent.Bounds, ShowInTaskbar = false, BackColor = HotelTheme.Ink, Opacity = 0.26,
            AutoScaleMode = AutoScaleMode.None
        };
        try
        {
            if (!SystemInformation.HighContrast && parent.Visible && parent.WindowState != FormWindowState.Minimized)
                shade.Show(parent);
            return dialog.ShowDialog(shade.Visible ? shade : parent);
        }
        finally { shade.Hide(); if (!parent.IsDisposed) parent.Activate(); }
    }

    private HotelNotice(Form host, Kind kind, string heading, string body, string action)
    {
        this.host = host;
        this.kind = kind;
        (accent,tint) = kind switch {
            Kind.Success => (Color.FromArgb(58,94,65), Color.FromArgb(226,237,222)),
            Kind.Warning => (Color.FromArgb(139,84,15),Color.FromArgb(251,235,204)),
            Kind.Error or Kind.Confirm => (Color.FromArgb(143,55,43),Color.FromArgb(249,226,217)),
            _ => (HotelTheme.Khaki, HotelTheme.Sand)
        };
        SuspendLayout();
        Text = AccessibleName = heading;
        AccessibleDescription = body;
        AccessibleRole = AccessibleRole.Alert;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = host.Location;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = HotelTheme.Paper;
        Font = new Font("Segoe UI",10.5f);

        title = new Label {
            Text = heading, ForeColor = accent, Font = new Font("Georgia",17),
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false
        };
        text = new Label {
            Text = body, ForeColor = HotelTheme.Ink, UseMnemonic = false, AutoSize = false,
            TextAlign = ContentAlignment.TopLeft
        };
        scroll.Controls.Add(text);
        bool confirm = kind == Kind.Confirm;
        accept = new RoundedButton { Text = Ui.T(action), DialogResult = confirm ? DialogResult.Yes : DialogResult.OK,
            TabIndex = 1, AccessibleName = Ui.T(action) };
        HotelTheme.StyleButton(accept);
        var actionColor = kind == Kind.Warning ? Color.FromArgb(152, 62, 48) : accent;
        accept.BackColor = accept.FlatAppearance.BorderColor = actionColor;
        accept.FlatAppearance.MouseOverBackColor = ControlPaint.Light(actionColor,0.14f);
        accept.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(actionColor,0.12f);
        dismiss = new RoundedButton { Text = Ui.T(action == "Yes, cancel" ? "Keep booking" : "Cancel"), Visible = confirm, TabIndex = 0,
            DialogResult = DialogResult.No };
        HotelTheme.StyleButton(dismiss,false);
        dismiss.BackColor = HotelTheme.Paper;
        close = new Button {
            Text = "×", Font = new Font("Segoe UI",15), ForeColor = HotelTheme.Khaki,
            AccessibleName = Ui.T("Close"), TabStop = false, FlatStyle = FlatStyle.Flat,
            BackColor = HotelTheme.Paper, Cursor = Cursors.Hand,
            DialogResult = confirm ? DialogResult.No : DialogResult.OK
        };
        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = HotelTheme.Sand;
        Controls.AddRange(new Control[]{title,scroll,accept,dismiss,close});
        AcceptButton = CancelButton = confirm ? dismiss : accept;
        ActiveControl = confirm ? dismiss : accept;
        ResumeLayout(false);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var screen = Screen.FromControl(host).WorkingArea;
        int w = Math.Min(Px(kind==Kind.Confirm ? 470 : 416),screen.Width-Px(24));
        int pad = Px(24), gap = Px(10), inner = w-2*pad;
        int maxText = Math.Max(Px(46),Math.Min(Px(280),screen.Height-Px(204)));
        int Measure(int width) => TextRenderer.MeasureText(text.Text,text.Font,
            new Size(width, int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+Px(6);
        int height = Math.Max(Px(30),Measure(inner));
        int textWidth = inner;
        if(height>maxText)
        {
            textWidth -= SystemInformation.VerticalScrollBarWidth+Px(4);
            height = Measure(textWidth);
        }
        scroll.SetBounds(pad,Px(80),inner,Math.Min(height,maxText));
        text.SetBounds(0,0,textWidth,height);
        int y = scroll.Bottom+Px(18);
        int bw = kind==Kind.Confirm ? Math.Min(Px(134),(inner-gap)/2) : Px(106);
        accept.SetBounds(w-pad-bw,y,bw,Px(38));
        dismiss.SetBounds(accept.Left-gap-bw,y,bw,Px(38));
        close.SetBounds(w-Px(47),Px(12),Px(34),Px(34));
        title.SetBounds(Px(79),Px(18),w-Px(129),Px(46));
        int h = accept.Bottom+Px(22);
        int x = Math.Clamp(host.Left+(host.Width-w)/2,screen.Left,Math.Max(screen.Left,screen.Right-w));
        int top = Math.Clamp(host.Top+(host.Height-h)/2,screen.Top,Math.Max(screen.Top,screen.Bottom-h));
        Bounds = new Rectangle(x,top,w,h);
        using var path = new GraphicsPath();
        int d=Px(30);
        path.AddArc(0,0,d,d,180,90);
        path.AddArc(w-d,0,d,d,270,90);
        path.AddArc(w-d,h-d,d,d,0,90);
        path.AddArc(0,h-d,d,d,90,90);
        path.CloseFigure();
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var fill=new SolidBrush(tint);
        using var ink=new SolidBrush(accent);
        using var stripe = new SolidBrush(accept.BackColor);
        g.FillRectangle(stripe,0,0,Width,Px(5));
        g.TranslateTransform(Px(46),Px(41));
        g.ScaleTransform(DeviceDpi/96f,DeviceDpi/96f);
        g.FillEllipse(fill,-21,-21,42,42);
        using var pen=new Pen(accent,2.3f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        if(kind==Kind.Success)
            g.DrawLines(pen,new Point[]{new(-9,0),new(-3,6),new(9,-7)});
        else if(kind==Kind.Error)
        {
            g.DrawLine(pen,-6,-6,6,6);
            g.DrawLine(pen,-6,6,6,-6);
        }
        else if(kind==Kind.Info)
        {
            g.FillEllipse(ink,-1.6f,-9,3.2f,3.2f);
            g.DrawLine(pen,0,-2,0,8);
        }
        else
        {
            g.DrawPolygon(pen,new Point[]{new(0,-11),new(11,9),new(-11,9)});
            g.DrawLine(pen,0,-3,0,2);
            g.FillEllipse(ink,-1.3f,4,2.6f,2.6f);
        }
    }
}


