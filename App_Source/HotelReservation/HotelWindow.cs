using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HotelReservation;

internal class HotelWindow : Form
{
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style &= ~0x00C00000;
            return cp;
        }
    }


    private readonly Color cream = Color.FromArgb(255, 242, 220);
    private Caption? bar;
    private Button? maximize;

    protected void AddDialogTitleBar()
    {
        SuspendLayout();
        var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        body.SuspendLayout();
        var children = Controls.Cast<Control>().ToArray();
        body.Controls.AddRange(children);
        Controls.Add(body);
        ClientSize = new Size(ClientSize.Width, ClientSize.Height + 36);
        AddTitleBar();
        body.ResumeLayout(true);
        ResumeLayout(true);
    }

    protected void AddTitleBar()
    {
        bar = new Caption(this)
        {
            Dock = DockStyle.Top, Height = 36, BackColor = HotelTheme.Khaki,
            ForeColor = cream, TabStop = false
        };
        var minimize = MakeButton("Minimize", 0, () => WindowState = FormWindowState.Minimized);
        maximize = MakeButton("Maximize", 1, () => WindowState =
            WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized);
        var close = MakeButton("Close", 2, Close);
        maximize.Visible = MaximizeBox;
        minimize.Visible = MinimizeBox;
        bar.Controls.Add(new LanguageBar());
        bar.Controls.Add(minimize);
        bar.Controls.Add(maximize);
        bar.Controls.Add(close);
        Controls.Add(bar);
        bar.SendToBack();
        TextChanged += (_, _) => bar.Invalidate();
        Resize += (_, _) =>
        {
            maximize.AccessibleName = WindowState == FormWindowState.Maximized ? "Restore" : "Maximize";
            maximize.Invalidate();
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        TranslateWindow();
    }

    internal virtual void TranslateWindow()
    {
        Ui.Apply(this);
        bar?.Invalidate(true);
        Invalidate(true);
    }

    private Button MakeButton(string name, int symbol, Action action)
    {
        var b = new Button
        {
            AccessibleName = name, Dock = DockStyle.Right, Width = 46,
            FlatStyle = FlatStyle.Flat, BackColor = HotelTheme.Khaki, ForeColor = cream,
            TabStop = false, UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = symbol == 2
            ? Color.FromArgb(152, 75, 64) : Color.FromArgb(95, 89, 60);
        b.FlatAppearance.MouseDownBackColor = HotelTheme.Ink;
        b.Click += (_, _) => action();
        b.Paint += (_, e) =>
        {
            var g = e.Graphics;
            float unit = b.DeviceDpi / 96f;
            g.TranslateTransform(b.Width / 2, b.Height / 2);
            g.ScaleTransform(unit, unit);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(cream, 1.1f);
            switch(symbol)
            {
                case 0: g.DrawLine(pen, -5, 0, 5, 0); break;
                case 1 when WindowState == FormWindowState.Maximized:
                    g.DrawRectangle(pen, -5, -3, 8, 8);
                    g.DrawLines(pen, new Point[] {new(-3,-3),new(-3,-5),new(5,-5),new(5,3),new(3,3)});
                    break;
                case 1: g.DrawRectangle(pen, -5, -5, 10, 10); break;
                default:
                    g.DrawLine(pen, -5, -5, 5, 5);
                    g.DrawLine(pen, -5, 5, 5, -5);
                    break;
            }
        };
        return b;
    }

    private sealed class Caption : Panel
    {
        private readonly HotelWindow owner;
        public Caption(HotelWindow owner)
        {
            this.owner = owner;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int left = LogicalToDeviceUnits(15);
            int right = Width;
            foreach (Control c in Controls)
                if (c.Visible) right = Math.Min(right, c.Left);
            var area = new Rectangle(left, 0, Math.Max(0, right-left*2), Height);
            TextRenderer.DrawText(e.Graphics, owner.Text, SystemFonts.CaptionFont, area, ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = -1; return; }
            base.WndProc(ref m);
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x84;
        base.WndProc(ref m);
        if (bar != null && m.Msg == WM_NCHITTEST && m.Result == 1)
        {
            var pt = PointToClient(new Point(unchecked((int)m.LParam)));
            if (!bar.Bounds.Contains(pt)) return;
            if (!IsZoomed(Handle) && pt.Y < LogicalToDeviceUnits(4)) m.Result = 12;
            else if (bar.GetChildAtPoint(bar.PointToClient(PointToScreen(pt))) == null) m.Result = 2;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);
}


