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

    public static Font BaseFont => new("Segoe UI", 9.5f, FontStyle.Regular);
    public static Font BoldFont => new("Segoe UI", 9.5f, FontStyle.Bold);
    public static Font SmallFont => new("Segoe UI", 8.5f, FontStyle.Regular);
    public static Font PageTitleFont => new("Segoe UI", 13.5f, FontStyle.Bold);
    public static Font SectionTitleFont => new("Segoe UI", 10.5f, FontStyle.Bold);
    public static Font MonoFont => new("Consolas", 9.5f, FontStyle.Regular);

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

    public static Button CreateButton(string text, Color backColor, int width = 140, int height = 34)
    {
        var hoverColor = GetHoverColor(backColor);
        var btn = new Button
        {
            Text = text,
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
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
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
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

    public static Panel CreateCard(Padding? padding = null, int cornerRadius = 10)
    {
        var panel = new DoubleBufferedPanel
        {
            BackColor = CardBg,
            Padding = padding ?? new Padding(14)
        };
        panel.Paint += (_, e) =>
        {
            if (panel.Width < 6 || panel.Height < 6)
                return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            using var path = CreateRoundedRectPath(rect, cornerRadius);
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawPath(pen, path);
        };
        panel.SizeChanged += (_, _) =>
        {
            if (panel.Width >= 6 && panel.Height >= 6)
            {
                using var path = CreateRoundedRectPath(new Rectangle(0, 0, panel.Width, panel.Height), cornerRadius);
                panel.Region = new Region(path);
            }
        };
        return panel;
    }

    public static void ApplyRoundedRegion(Control control, int radius)
    {
        void UpdateRegion()
        {
            if (control.Width < 4 || control.Height < 4)
                return;
            using var path = CreateRoundedRectPath(new Rectangle(0, 0, control.Width, control.Height), radius);
            control.Region = new Region(path);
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
        typeof(DataGridView)
            .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?
            .SetValue(grid, true, null);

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

        grid.RowTemplate.Height = 36;
        grid.ColumnHeadersHeight = 40;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);

        grid.DataError += (_, e) => { e.ThrowException = false; };
    }

    public static void AutoFitGrid(DataGridView grid)
    {
        if (grid.Columns.Count == 0)
            return;

        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        foreach (DataGridViewColumn col in grid.Columns)
        {
            col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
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

    public static void ShowError(IWin32Window? owner, string title, Exception ex)
    {
        MessageBox.Show(owner, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
