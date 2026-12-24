using System.Drawing;
using System.Windows.Forms;

namespace HotelReservation;

internal static class HotelTheme
{
    // Main color palette
    public static readonly Color Sand =
        Color.FromArgb(240, 229, 219);

    public static readonly Color Khaki =
        Color.FromArgb(71, 67, 41);

    public static readonly Color Ink =
        Color.FromArgb(43, 41, 31);

    public static readonly Color Paper =
        Color.FromArgb(255, 252, 248);

    // Shared button appearance
    public static void StyleButton(
        Button button,
        bool primary = true)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;

        button.BackColor = primary ? Khaki : Sand;
        button.ForeColor = primary ? Paper : Khaki;

        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Khaki;

        // Mouse hover
        button.FlatAppearance.MouseOverBackColor = primary
            ? Color.FromArgb(92, 87, 55)
            : Color.FromArgb(229, 216, 201);

        // Mouse click
        button.FlatAppearance.MouseDownBackColor = primary
            ? Ink
            : Color.FromArgb(216, 202, 184);

        button.Cursor = Cursors.Hand;
    }
}
internal static class RoundedShape
{
    public static void Draw(Graphics g, Rectangle bounds, Color fill, Color edge, float stroke, int radius = 0)
    {
        if (bounds.Width < 4 || bounds.Height < 4) return;
        var state = g.Save();
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float inset = Math.Max(0.5f, stroke / 2f);
        var box = new RectangleF(bounds.X + inset, bounds.Y + inset,
            bounds.Width - 1 - inset * 2, bounds.Height - 1 - inset * 2);
        float d = Math.Min(box.Width, box.Height);
        if (radius > 0) d = Math.Min(d, radius * 2);
        if (d <= 0) { g.Restore(state); return; }

        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(box.Left, box.Top, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (stroke > 0)
        {
            using var pen = new Pen(edge, stroke);
            g.DrawPath(pen, path);
        }
        g.Restore(state);
    }
}

// Kısa giriş alanlarında tam yuvarlak, geniş kartlarda yumuşak köşeler.
internal sealed class RoundedPanel : Panel
{
    private readonly int radius;
    public RoundedPanel(int radius = 14)
    {
        this.radius = radius;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.Transparent;
        ForeColor = Color.FromArgb(175, 162, 143);
        Padding = new Padding(16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        RoundedShape.Draw(e.Graphics, ClientRectangle, HotelTheme.Paper,
            ForeColor, ContainsFocus && radius == 0 ? 2 : 1, LogicalToDeviceUnits(radius));
    }
}

internal sealed class RoundedButton : Button
{
    private bool hover, pressed, space;

    public RoundedButton()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hover = true;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = false;
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        pressed = e.Button == MouseButtons.Left;
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        pressed = false;
        base.OnMouseUp(e);
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        pressed = false;
        base.OnMouseCaptureChanged(e);
        Invalidate();
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space) { space = true; Invalidate(); }
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        space = false;
        base.OnKeyUp(e);
        Invalidate();
    }
    protected override void OnLostFocus(EventArgs e)
    {
        space = pressed = false;
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color surface = Parent?.BackColor ?? HotelTheme.Sand;
        if (surface.A != 255) surface = HotelTheme.Paper;
        e.Graphics.Clear(surface);
        Color fill = !Enabled ? Color.FromArgb(225, 218, 208)
            : space || (pressed && hover) ? FlatAppearance.MouseDownBackColor
            : hover ? FlatAppearance.MouseOverBackColor : BackColor;
        if (fill.IsEmpty) fill = BackColor;
        Color text = Enabled ? ForeColor : Color.DimGray;
        RoundedShape.Draw(e.Graphics, ClientRectangle, fill,
            Enabled ? FlatAppearance.BorderColor : fill, FlatAppearance.BorderSize);
        if (Focused && ShowFocusCues)
        {
            int n = LogicalToDeviceUnits(4);
            RoundedShape.Draw(e.Graphics, Rectangle.Inflate(ClientRectangle, -n, -n),
                fill, text, 1);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.HidePrefix);
    }
}

