using System.Reflection;

namespace DormitoryDbManager.Forms;

public static class UiTheme
{
    // Modern SaaS Web Palette (Tailwind Slate / Indigo / Emerald / Rose)
    public static readonly Color SidebarBg = Color.FromArgb(15, 23, 42);        // #0F172A
    public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);     // #1E293B
    public static readonly Color SidebarCard = Color.FromArgb(30, 41, 59);      // #1E293B
    public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);   // #CBD5E1
    public static readonly Color SidebarMuted = Color.FromArgb(148, 163, 184);  // #94A3B8
    public static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);     // #3B82F6

    public static readonly Color HeaderBg = Color.FromArgb(15, 23, 42);         // #0F172A
    public static readonly Color PageBg = Color.FromArgb(241, 245, 249);        // #F1F5F9
    public static readonly Color CardBg = Color.White;
    public static readonly Color BorderColor = Color.FromArgb(226, 232, 240);   // #E2E8F0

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

    public static readonly Color TextMain = Color.FromArgb(15, 23, 42);         // #0F172A
    public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);     // #64748B

    public static Font BaseFont => new("Segoe UI", 9.5f, FontStyle.Regular);
    public static Font BoldFont => new("Segoe UI", 9.5f, FontStyle.Bold);
    public static Font SmallFont => new("Segoe UI", 8.5f, FontStyle.Regular);
    public static Font PageTitleFont => new("Segoe UI", 13.5f, FontStyle.Bold);
    public static Font SectionTitleFont => new("Segoe UI", 10.5f, FontStyle.Bold);
    public static Font MonoFont => new("Consolas", 9.5f, FontStyle.Regular);

    public static Button CreateButton(string text, Color backColor, int width = 140, int height = 34)
    {
        var hoverColor = ControlPaint.Dark(backColor, 0.08f);
        if (backColor == PrimaryBtn) hoverColor = PrimaryHover;
        else if (backColor == SuccessBtn) hoverColor = SuccessHover;
        else if (backColor == DangerBtn) hoverColor = DangerHover;
        else if (backColor == NeutralBtn) hoverColor = NeutralHover;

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
            Margin = new Padding(0, 0, 8, 0),
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = hoverColor;
        btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(hoverColor, 0.08f);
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
            Margin = new Padding(0, 0, 8, 0),
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = BorderColor;
        btn.FlatAppearance.MouseOverBackColor = SoftBtnHover;
        return btn;
    }

    public static Panel CreateCard(Padding? padding = null)
    {
        var panel = new Panel
        {
            BackColor = CardBg,
            Padding = padding ?? new Padding(14)
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        return panel;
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
        grid.DefaultCellStyle.Padding = new Padding(8, 4, 8, 4);

        grid.RowTemplate.Height = 34;
        grid.ColumnHeadersHeight = 38;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 250, 252);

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
            int w = Math.Clamp(grid.Columns[i].Width + 16, 95, 360);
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
