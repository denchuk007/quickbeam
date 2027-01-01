using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace QuickBeam;

public static class Theme
{
    // Modern Dark Slate palette matching QuickBeam brand
    public static readonly Color Bg = Color.FromArgb(15, 23, 42);          // #0F172A
    public static readonly Color Surface = Color.FromArgb(30, 41, 59);     // #1E293B
    public static readonly Color SurfaceAlt = Color.FromArgb(20, 29, 46);  // #141D2E
    public static readonly Color ConsoleBg = Color.FromArgb(11, 17, 32);   // #0B1120
    public static readonly Color Border = Color.FromArgb(51, 65, 85);      // #334155
    public static readonly Color Primary = Color.FromArgb(37, 99, 235);    // #2563EB
    public static readonly Color PrimaryHover = Color.FromArgb(59, 130, 246); // #3B82F6
    public static readonly Color Danger = Color.FromArgb(185, 28, 28);     // #B91C1C
    public static readonly Color DangerHover = Color.FromArgb(220, 38, 38); // #DC2626
    public static readonly Color AccentCyan = Color.FromArgb(56, 189, 248); // #38BDF8
    public static readonly Color Success = Color.FromArgb(52, 211, 153);   // #34D399
    public static readonly Color Warning = Color.FromArgb(251, 191, 36);   // #FBBF24
    public static readonly Color Text = Color.FromArgb(241, 245, 249);     // #F1F5F9
    public static readonly Color TextMuted = Color.FromArgb(148, 163, 184); // #94A3B8
    public static readonly Color SelectBg = Color.FromArgb(30, 58, 138);   // #1E3A8A

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyDarkTitleBar(Form form)
    {
        try
        {
            int useDark = 1;
            // Windows 11 / 10 20H1+ (20) and older Windows 10 (19)
            DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int));
            DwmSetWindowAttribute(form.Handle, 19, ref useDark, sizeof(int));
        }
        catch { }
    }

    public static Icon CreateAppIcon()
    {
        const int size = 64;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new LinearGradientBrush(
                new Rectangle(0, 0, size, size),
                Color.FromArgb(37, 99, 235),
                Color.FromArgb(6, 182, 212),
                45f);
            using var path = RoundedRect(new Rectangle(2, 2, size - 4, size - 4), 14);
            g.FillPath(bgBrush, path);

            // Stylized lightning/beam transfer icon
            using var pen = new Pen(Color.White, 5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLine(pen, 18, 25, 44, 25);
            g.DrawLine(pen, 37, 17, 46, 25);
            g.DrawLine(pen, 37, 33, 46, 25);

            g.DrawLine(pen, 46, 40, 20, 40);
            g.DrawLine(pen, 27, 32, 18, 40);
            g.DrawLine(pen, 27, 48, 18, 40);
        }

        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static RoundedButton MakeButton(string text, bool primary = false, bool danger = false, int minWidth = 0)
    {
        var btn = new RoundedButton
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = Text,
            BaseColor = primary ? Primary : (danger ? SurfaceAlt : Surface),
            HoverColor = primary ? PrimaryHover : (danger ? Danger : Color.FromArgb(42, 57, 80)),
            BorderColor = primary ? Color.Transparent : (danger ? Danger : Border),
            CornerRadius = 8,
            Padding = new Padding(14, 7, 14, 7),
            Cursor = Cursors.Hand,
            Height = 36,
            AutoSize = false
        };
        var measured = TextRenderer.MeasureText(text, btn.Font);
        btn.Width = Math.Max(minWidth, measured.Width + 32);
        return btn;
    }
}

public sealed class RoundedCard : Panel
{
    public int CornerRadius { get; set; } = 12;
    public Color FillColor { get; set; } = Theme.Surface;
    public Color BorderColor { get; set; } = Theme.Border;

    public RoundedCard()
    {
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Padding = new Padding(12);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, CornerRadius);
        using var brush = new SolidBrush(FillColor);
        using var pen = new Pen(BorderColor, 1f);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
    }
}

public sealed class RoundedButton : Button
{
    public int CornerRadius { get; set; } = 8;
    public Color BaseColor { get; set; } = Theme.Surface;
    public Color HoverColor { get; set; } = Color.FromArgb(42, 57, 80);
    public Color BorderColor { get; set; } = Theme.Border;
    private bool _hovered;
    private bool _pressed;

    public RoundedButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Paint parent background behind rounded corners
        using (var bg = new SolidBrush(Parent?.BackColor ?? Theme.Bg))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, CornerRadius);
        Color fill = !Enabled ? Color.FromArgb(30, 41, 59)
            : _pressed ? ControlPaint.Dark(HoverColor, 0.1f)
            : _hovered ? HoverColor : BaseColor;

        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);

        if (BorderColor != Color.Transparent)
        {
            using var pen = new Pen(BorderColor, 1f);
            g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            ClientRectangle,
            Enabled ? ForeColor : Theme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}
