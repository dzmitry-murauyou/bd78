using System.Drawing.Drawing2D;
using System.Reflection;

namespace DormitoryDbManager.Forms;

public sealed class DoubleBufferedPanel : Panel
{
    public DoubleBufferedPanel()
    {
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }
}

public sealed class ScaledBackgroundPanel : Panel
{
    private readonly Image? _sourceImage;
    private Bitmap? _cachedBitmap;
    private Size _cachedSize;

    public ScaledBackgroundPanel(Image? sourceImage)
    {
        _sourceImage = sourceImage;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer,
            true);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_cachedSize != ClientSize)
        {
            _cachedBitmap?.Dispose();
            _cachedBitmap = null;
        }
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (_sourceImage is null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
        {
            using var brush = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(brush, ClientRectangle);
            return;
        }

        if (_cachedBitmap is null || _cachedSize != ClientSize)
        {
            _cachedBitmap?.Dispose();
            _cachedSize = ClientSize;
            _cachedBitmap = new Bitmap(ClientSize.Width, ClientSize.Height);
            using var g = Graphics.FromImage(_cachedBitmap);
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(_sourceImage, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        }

        e.Graphics.DrawImageUnscaled(_cachedBitmap, 0, 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cachedBitmap?.Dispose();
            _cachedBitmap = null;
        }
        base.Dispose(disposing);
    }
}

public static class UiTheme
{
    // Modern Web SaaS Palette
    public static readonly Color SidebarBg = Color.FromArgb(15, 23, 42);        // #0F172A
    public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);     // #1E293B
    public static readonly Color SidebarCard = Color.FromArgb(26, 36, 54);      // #1A2436
    public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);   // #CBD5E1
    public static readonly Color SidebarMuted = Color.FromArgb(148, 163, 184);  // #94A3B8
    public static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);     // #3B82F6

    public static readonly Color HeaderBg = Color.FromArgb(15, 23, 42);
    public static readonly Color PageBg = Color.FromArgb(241, 245, 249);        // #F1F5F9
    public static readonly Color CardBg = Color.White;
    public static readonly Color BorderColor = Color.FromArgb(221, 229, 240);   // #DDE5F0

    public static readonly Color PrimaryBtn = Color.FromArgb(37, 99, 235);      // #2563EB
    public static readonly Color PrimaryHover = Color.FromArgb(29, 78, 216);    // #1D4ED8
    public static readonly Color SuccessBtn = Color.FromArgb(16, 185, 129);     // #10B981
    public static readonly Color SuccessHover = Color.FromArgb(5, 150, 105);    // #059669
    public static readonly Color DangerBtn = Color.FromArgb(239, 68, 68);       // #EF4444
    public static readonly Color DangerHover = Color.FromArgb(220, 38, 38);     // #DC2626
    public static readonly Color NeutralBtn = Color.FromArgb(100, 116, 139);    // #64748B
    public static readonly Color NeutralHover = Color.FromArgb(71, 85, 105);    // #475569
    public static readonly Color SoftBtnBg = Color.FromArgb(241, 245, 249);     // #F1F5F9
    public static readonly Color SoftBtnHover = Color.FromArgb(226, 232, 240);  // #E2E8F0
    public static readonly Color DisabledBtnBg = Color.FromArgb(203, 213, 225); // #CBD5E1

    public static readonly Color TextMain = Color.FromArgb(15, 23, 42);
    public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

    // Cached Fonts (no GDI handle churn on layout/paint)
    public static readonly Font BaseFont = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font BoldFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font ButtonFont = new("Segoe UI", 9f, FontStyle.Bold);
    public static readonly Font SmallFont = new("Segoe UI", 8.5f, FontStyle.Regular);
    public static readonly Font PageTitleFont = new("Segoe UI", 13.5f, FontStyle.Bold);
    public static readonly Font SectionTitleFont = new("Segoe UI", 10.5f, FontStyle.Bold);
    public static readonly Font MonoFont = new("Consolas", 9.5f, FontStyle.Regular);

    private static readonly Font NullCellFont = new("Segoe UI", 9f, FontStyle.Italic);
    private static readonly Color NullCellFore = Color.FromArgb(148, 163, 184);
    private static readonly Color NullCellBack = Color.FromArgb(248, 250, 252);
    private static readonly Color NullCellSelFore = Color.FromArgb(100, 116, 139);

    public static Image? LoadAssetImage(string fileName)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
            if (!File.Exists(path))
                return null;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var temp = Image.FromStream(fs);
            return new Bitmap(temp);
        }
        catch
        {
            return null;
        }
    }

    public static void EnableDoubleBuffering(Control control)
    {
        typeof(Control)
            .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?
            .SetValue(control, true, null);

        if (control is SplitContainer sc)
        {
            EnableDoubleBuffering(sc.Panel1);
            EnableDoubleBuffering(sc.Panel2);
        }
    }

    public static Button CreateButton(string text, Color backColor, int width = 140, int height = 34)
    {
        var hoverColor = GetHoverColor(backColor);
        var btn = new Button
        {
            Text = text,
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = ButtonFont,
            Width = width,
            Height = height,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 4),
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = hoverColor;
        btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(hoverColor, 0.08f);
        ApplyRoundedRegion(btn, 8);
        return btn;
    }

    public static Button CreateSecondaryButton(string text, int width = 140, int height = 34)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = SoftBtnBg,
            ForeColor = TextMain,
            FlatStyle = FlatStyle.Flat,
            Font = ButtonFont,
            Width = width,
            Height = height,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 4),
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = BorderColor;
        btn.FlatAppearance.MouseOverBackColor = SoftBtnHover;
        ApplyRoundedRegion(btn, 8);
        return btn;
    }

    public static void SetButtonEnabledStyle(Button btn, bool enabled, Color activeBackColor)
    {
        btn.Enabled = enabled;
        if (enabled)
        {
            btn.BackColor = activeBackColor;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.MouseOverBackColor = GetHoverColor(activeBackColor);
            btn.Cursor = Cursors.Hand;
        }
        else
        {
            btn.BackColor = DisabledBtnBg;
            btn.ForeColor = Color.FromArgb(100, 116, 139);
            btn.FlatAppearance.MouseOverBackColor = DisabledBtnBg;
            btn.Cursor = Cursors.Default;
        }
    }

    public static Panel CreateCard(Padding? padding = null, int cornerRadius = 8)
    {
        // Fast crisp card without per-paint GDI Region clipping on child DataGridViews
        var panel = new DoubleBufferedPanel
        {
            BackColor = CardBg,
            Padding = padding ?? new Padding(14)
        };
        panel.Paint += (_, e) =>
        {
            if (panel.Width < 6 || panel.Height < 6)
                return;
            var rect = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, rect);
        };
        return panel;
    }

    public static void ApplyRoundedRegion(Control control, int radius)
    {
        Size lastSize = Size.Empty;
        void UpdateRegion()
        {
            if (control.Width < 4 || control.Height < 4 || control.Size == lastSize)
                return;
            lastSize = control.Size;
            using var path = CreateRoundedRectPath(new Rectangle(0, 0, control.Width, control.Height), radius);
            var old = control.Region;
            control.Region = new Region(path);
            old?.Dispose();
        }

        UpdateRegion();
        control.SizeChanged += (_, _) => UpdateRegion();
    }

    public static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
    {
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        if (d <= 0)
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

    private static Color GetHoverColor(Color backColor)
    {
        if (backColor == PrimaryBtn) return PrimaryHover;
        if (backColor == SuccessBtn) return SuccessHover;
        if (backColor == DangerBtn) return DangerHover;
        if (backColor == NeutralBtn) return NeutralHover;
        return ControlPaint.Dark(backColor, 0.08f);
    }

    public static void StyleGrid(DataGridView grid)
    {
        EnableDoubleBuffering(grid);

        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(241, 245, 249);
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.RowHeadersVisible = false;

        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.ForeColor = TextMain;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        grid.DefaultCellStyle.SelectionForeColor = TextMain;
        grid.DefaultCellStyle.Font = BaseFont;
        grid.DefaultCellStyle.Padding = new Padding(10, 4, 10, 4);
        grid.DefaultCellStyle.NullValue = "NULL";

        grid.RowTemplate.Height = 36;
        grid.ColumnHeadersHeight = 40;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);

        grid.CellFormatting -= OnGridCellFormatting;
        grid.CellFormatting += OnGridCellFormatting;
        grid.DataError += (_, e) => { e.ThrowException = false; };
    }

    private static void OnGridCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.Value is null || e.Value == DBNull.Value)
        {
            e.Value = "NULL";
            e.FormattingApplied = true;
            if (e.CellStyle is not null)
            {
                e.CellStyle.ForeColor = NullCellFore;
                e.CellStyle.Font = NullCellFont;
                e.CellStyle.BackColor = NullCellBack;
                e.CellStyle.SelectionForeColor = NullCellSelFore;
            }
        }
    }

    public static void AutoFitGrid(DataGridView grid)
    {
        if (grid.Columns.Count == 0)
            return;

        grid.SuspendLayout();
        try
        {
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            foreach (DataGridViewColumn col in grid.Columns)
            {
                col.AutoSizeMode = DataGridViewAutoSizeColumnsMode.None;
            }

            grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells);

            int totalMeasured = 0;
            var widths = new int[grid.Columns.Count];
            for (int i = 0; i < grid.Columns.Count; i++)
            {
                int w = Math.Clamp(grid.Columns[i].Width + 18, 95, 360);
                widths[i] = w;
                grid.Columns[i].MinimumWidth = 80;
                grid.Columns[i].Width = w;
                totalMeasured += w;
            }

            int available = grid.ClientSize.Width - 20;
            if (available > 0 && totalMeasured < available)
            {
                for (int i = 0; i < grid.Columns.Count; i++)
                {
                    grid.Columns[i].FillWeight = Math.Max(20, widths[i]);
                    grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                }
            }
        }
        finally
        {
            grid.ResumeLayout(false);
        }
    }

    public static void ShowError(IWin32Window? owner, string title, Exception ex)
    {
        MessageBox.Show(owner, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
