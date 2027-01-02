using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace QuickBeam;

public static class Theme
{
    public static bool IsDark { get; private set; } = true;

    public static Color Bg { get; private set; } = Color.FromArgb(15, 23, 42);
    public static Color Surface { get; private set; } = Color.FromArgb(30, 41, 59);
    public static Color SurfaceAlt { get; private set; } = Color.FromArgb(20, 29, 46);
    public static Color ConsoleBg { get; private set; } = Color.FromArgb(11, 17, 32);
    public static Color Border { get; private set; } = Color.FromArgb(51, 65, 85);
    public static Color Primary { get; private set; } = Color.FromArgb(37, 99, 235);
    public static Color PrimaryHover { get; private set; } = Color.FromArgb(59, 130, 246);
    public static Color ButtonHover { get; private set; } = Color.FromArgb(42, 57, 80);
    public static Color Danger { get; private set; } = Color.FromArgb(185, 28, 28);
    public static Color DangerHover { get; private set; } = Color.FromArgb(220, 38, 38);
    public static Color DangerText { get; private set; } = Color.FromArgb(248, 113, 113); // #F87171
    public static Color AccentCyan { get; private set; } = Color.FromArgb(56, 189, 248);
    public static Color Success { get; private set; } = Color.FromArgb(52, 211, 153);
    public static Color SuccessBtn { get; private set; } = Color.FromArgb(5, 150, 105);      // #059669
    public static Color SuccessBtnHover { get; private set; } = Color.FromArgb(16, 185, 129); // #10B981
    public static Color Warning { get; private set; } = Color.FromArgb(251, 191, 36);
    public static Color Text { get; private set; } = Color.FromArgb(241, 245, 249);
    public static Color TextMuted { get; private set; } = Color.FromArgb(148, 163, 184);
    public static Color SelectBg { get; private set; } = Color.FromArgb(30, 58, 138);
    // Unified Soft Tint tokens for selected pills/chips
    public static Color SoftSelectedBg { get; private set; } = Color.FromArgb(30, 58, 95);       // #1E3A5F
    public static Color SoftSelectedHover { get; private set; } = Color.FromArgb(37, 74, 120);   // #254A78
    public static Color SoftSelectedBorder { get; private set; } = Color.FromArgb(59, 130, 246); // #3B82F6
    public static Color SoftSelectedText { get; private set; } = Color.FromArgb(147, 197, 253);  // #93C5FD

    public static void Apply(string preference)
    {
        bool useDark = (preference?.Trim().ToLowerInvariant()) switch
        {
            "dark" => true,
            "light" => false,
            _ => ReadSystemIsDark()
        };

        IsDark = useDark;
        if (useDark)
        {
            Bg = Color.FromArgb(15, 23, 42);           // #0F172A
            Surface = Color.FromArgb(30, 41, 59);      // #1E293B
            SurfaceAlt = Color.FromArgb(20, 29, 46);   // #141D2E
            ConsoleBg = Color.FromArgb(11, 17, 32);    // #0B1120
            Border = Color.FromArgb(51, 65, 85);       // #334155
            Primary = Color.FromArgb(37, 99, 235);     // #2563EB
            PrimaryHover = Color.FromArgb(59, 130, 246);
            ButtonHover = Color.FromArgb(42, 57, 80);
            Danger = Color.FromArgb(185, 28, 28);
            DangerHover = Color.FromArgb(220, 38, 38);
            DangerText = Color.FromArgb(248, 113, 113); // #F87171
            AccentCyan = Color.FromArgb(56, 189, 248); // #38BDF8
            Success = Color.FromArgb(52, 211, 153);    // #34D399
            Warning = Color.FromArgb(251, 191, 36);    // #FBBF24
            Text = Color.FromArgb(241, 245, 249);      // #F1F5F9
            TextMuted = Color.FromArgb(148, 163, 184); // #94A3B8
            SelectBg = Color.FromArgb(30, 58, 138);    // #1E3A8A
            SoftSelectedBg = Color.FromArgb(30, 58, 95);       // #1E3A5F
            SoftSelectedHover = Color.FromArgb(37, 74, 120);   // #254A78
            SoftSelectedBorder = Color.FromArgb(59, 130, 246); // #3B82F6
            SoftSelectedText = Color.FromArgb(147, 197, 253);  // #93C5FD
        }
        else
        {
            Bg = Color.FromArgb(232, 238, 245);        // #E8EEF5 (Cool Slate)
            Surface = Color.FromArgb(255, 255, 255);   // #FFFFFF
            SurfaceAlt = Color.FromArgb(241, 245, 249);// #F1F5F9
            ConsoleBg = Color.FromArgb(241, 245, 249); // #F1F5F9
            Border = Color.FromArgb(194, 206, 222);    // #C2CEDE
            Primary = Color.FromArgb(37, 99, 235);     // #2563EB
            PrimaryHover = Color.FromArgb(29, 78, 216);
            ButtonHover = Color.FromArgb(226, 232, 240);
            Danger = Color.FromArgb(220, 38, 38);
            DangerHover = Color.FromArgb(185, 28, 28);
            DangerText = Color.FromArgb(220, 38, 38);  // #DC2626
            AccentCyan = Color.FromArgb(2, 132, 199);  // #0284C7
            Success = Color.FromArgb(5, 150, 105);     // #059669
            Warning = Color.FromArgb(217, 119, 6);     // #D97706
            Text = Color.FromArgb(15, 23, 42);         // #0F172A
            TextMuted = Color.FromArgb(71, 85, 105);   // #475569
            SelectBg = Color.FromArgb(219, 234, 254);  // #DBEAFE
            SoftSelectedBg = Color.FromArgb(219, 234, 254);    // #DBEAFE
            SoftSelectedHover = Color.FromArgb(191, 219, 254); // #BFDBFE
            SoftSelectedBorder = Color.FromArgb(147, 197, 253);// #93C5FD
            SoftSelectedText = Color.FromArgb(29, 78, 216);    // #1D4ED8
        }
    }

    private static bool ReadSystemIsDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val)
                return val == 0;
        }
        catch { }
        return true;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyDarkTitleBar(Form form)
    {
        try
        {
            int useDark = IsDark ? 1 : 0;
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

        return Icon.FromHandle(bmp.GetHicon());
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

    public static RoundedButton MakeButton(string text, bool primary = false, bool danger = false, bool success = false, bool softSelected = false, int minWidth = 0)
    {
        Color baseCol = primary ? Primary : success ? SuccessBtn : softSelected ? SoftSelectedBg : Surface;
        Color hoverCol = primary ? PrimaryHover : success ? SuccessBtnHover : softSelected ? SoftSelectedHover : ButtonHover;
        Color borderCol = primary || success ? Color.Transparent : softSelected ? SoftSelectedBorder : Border;
        Color foreCol = primary || success ? Color.White : softSelected ? SoftSelectedText : danger ? DangerText : Text;

        var btn = new RoundedButton
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = foreCol,
            BaseColor = baseCol,
            HoverColor = hoverCol,
            BorderColor = borderCol,
            BorderThickness = softSelected ? 1.5f : 1f,
            CornerRadius = 12,
            Padding = new Padding(12, 6, 12, 6),
            Cursor = Cursors.Hand,
            Height = 40,
            AutoSize = false
        };
        var measured = TextRenderer.MeasureText(text, btn.Font, Size.Empty, TextFormatFlags.NoPrefix);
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
    public int CornerRadius { get; set; } = 10;
    public Color BaseColor { get; set; } = Theme.Surface;
    public Color HoverColor { get; set; } = Theme.ButtonHover;
    public Color BorderColor { get; set; } = Theme.Border;
    public float BorderThickness { get; set; } = 1f;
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
        if (ClientRectangle.Width <= 1 || ClientRectangle.Height <= 1) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new SolidBrush(Parent?.BackColor ?? Theme.Bg))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, CornerRadius);
        Color fill = !Enabled ? Theme.SurfaceAlt
            : _pressed ? ControlPaint.Dark(HoverColor, 0.1f)
            : _hovered ? HoverColor : BaseColor;

        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);

        if (BorderColor != Color.Transparent)
        {
            using var pen = new Pen(BorderColor, BorderThickness);
            g.DrawPath(pen, path);
        }

        Color textColor = Enabled ? ForeColor : Theme.TextMuted;
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            ClientRectangle,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

public enum HeaderIconKind { Settings, Back, Power, Trash }

public sealed class IconSquareButton : Button
{
    public HeaderIconKind IconKind { get; set; } = HeaderIconKind.Settings;
    public bool Danger { get; set; }
    public bool ShowBadge { get; set; }
    public int CornerRadius { get; set; } = 12;
    private bool _hovered;
    private bool _pressed;

    public IconSquareButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Size = new Size(40, 40);
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientRectangle.Width <= 1 || ClientRectangle.Height <= 1) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new SolidBrush(Parent?.BackColor ?? Theme.Bg))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, CornerRadius);
        Color fill = _pressed ? ControlPaint.Dark(Theme.ButtonHover, 0.08f)
            : _hovered ? Theme.ButtonHover : Theme.Surface;

        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);
        using (var pen = new Pen(Theme.Border, 1f))
            g.DrawPath(pen, path);

        Color iconCol = Danger ? Theme.DangerText : Theme.Text;
        float cx = Width / 2f;
        float cy = Height / 2f;
        using var ip = new Pen(iconCol, 1.9f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        switch (IconKind)
        {
            case HeaderIconKind.Back:
                g.DrawLine(ip, cx + 6f, cy, cx - 6f, cy);
                g.DrawLine(ip, cx - 1f, cy - 5.5f, cx - 6.5f, cy);
                g.DrawLine(ip, cx - 1f, cy + 5.5f, cx - 6.5f, cy);
                break;

            case HeaderIconKind.Power:
                g.DrawLine(ip, cx, cy - 7.5f, cx, cy - 0.5f);
                g.DrawArc(ip, cx - 7f, cy - 5.5f, 14f, 14f, -45f, 270f);
                break;

            case HeaderIconKind.Trash:
                g.DrawLine(ip, cx - 7f, cy - 4.5f, cx + 7f, cy - 4.5f);
                g.DrawRectangle(ip, cx - 3f, cy - 7f, 6f, 2.5f);
                g.DrawLines(ip, new[]
                {
                    new PointF(cx - 5.2f, cy - 4.5f),
                    new PointF(cx - 4.3f, cy + 6.8f),
                    new PointF(cx + 4.3f, cy + 6.8f),
                    new PointF(cx + 5.2f, cy - 4.5f)
                });
                break;

            case HeaderIconKind.Settings:
            default:
                g.DrawEllipse(ip, cx - 3.2f, cy - 3.2f, 6.4f, 6.4f);
                for (int i = 0; i < 8; i++)
                {
                    double ang = i * Math.PI / 4.0;
                    float x1 = cx + (float)(Math.Cos(ang) * 5.2);
                    float y1 = cy + (float)(Math.Sin(ang) * 5.2);
                    float x2 = cx + (float)(Math.Cos(ang) * 8.0);
                    float y2 = cy + (float)(Math.Sin(ang) * 8.0);
                    g.DrawLine(ip, x1, y1, x2, y2);
                }
                break;
        }

        if (ShowBadge)
        {
            float d = 9f;
            var dotRect = new RectangleF(Width - d - 5f, 5f, d, d);
            using var dotBrush = new SolidBrush(Theme.Success);
            using var ringPen = new Pen(Theme.Surface, 1.5f);
            g.FillEllipse(dotBrush, dotRect);
            g.DrawEllipse(ringPen, dotRect);
        }
    }
}
