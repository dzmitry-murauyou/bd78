namespace DormitoryDbManager.Forms;

public static class UiTheme
{
    public static readonly Color HeaderBg = Color.FromArgb(30, 58, 95);
    public static readonly Color PageBg = Color.FromArgb(245, 247, 250);
    public static readonly Color CardBg = Color.White;
    public static readonly Color PrimaryBtn = Color.FromArgb(37, 99, 235);
    public static readonly Color SuccessBtn = Color.FromArgb(22, 163, 74);
    public static readonly Color DangerBtn = Color.FromArgb(220, 38, 38);
    public static readonly Color NeutralBtn = Color.FromArgb(71, 85, 105);
    public static readonly Color BorderColor = Color.FromArgb(203, 213, 225);
    public static readonly Color TextMain = Color.FromArgb(15, 23, 42);
    public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

    public static Font BaseFont => new("Segoe UI", 9.5f, FontStyle.Regular);
    public static Font BoldFont => new("Segoe UI", 9.5f, FontStyle.Bold);
    public static Font TitleFont => new("Segoe UI", 12f, FontStyle.Bold);
    public static Font MonoFont => new("Consolas", 10f, FontStyle.Regular);

    public static Button CreateButton(string text, Color backColor, int width = 150, int height = 34)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = BoldFont,
            Width = width,
            Height = height,
            Cursor = Cursors.Hand,
            Margin = new Padding(4)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.EnableHeadersVisualStyles = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        grid.RowHeadersVisible = false;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        grid.DefaultCellStyle.SelectionForeColor = TextMain;
        grid.DefaultCellStyle.Font = BaseFont;
        grid.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
        grid.RowTemplate.Height = 28;
        grid.ColumnHeadersHeight = 34;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderBg;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = BoldFont;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.DataError += (_, e) => { e.ThrowException = false; };
    }

    public static void ShowError(IWin32Window? owner, string title, Exception ex)
    {
        MessageBox.Show(owner, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
