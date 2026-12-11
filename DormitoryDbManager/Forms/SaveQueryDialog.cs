namespace DormitoryDbManager.Forms;

public sealed class SaveQueryDialog : Form
{
    private readonly TextBox _txtTitle = new();
    private readonly TextBox _txtCategory = new();
    private readonly TextBox _txtDescription = new();

    public string QueryTitle => _txtTitle.Text.Trim();
    public string QueryCategory => string.IsNullOrWhiteSpace(_txtCategory.Text)
        ? "Пользовательские запросы"
        : _txtCategory.Text.Trim();
    public string QueryDescription => _txtDescription.Text.Trim();

    public SaveQueryDialog(string defaultTitle = "", string defaultDescription = "")
    {
        Text = "Сохранение запроса";
        Size = new Size(490, 310);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _txtTitle.Dock = DockStyle.Fill;
        _txtTitle.Text = defaultTitle;
        _txtCategory.Dock = DockStyle.Fill;
        _txtCategory.Text = "Пользовательские запросы";
        _txtDescription.Dock = DockStyle.Fill;
        _txtDescription.Multiline = true;
        _txtDescription.Text = defaultDescription;

        layout.Controls.Add(new Label { Text = "Название:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        layout.Controls.Add(_txtTitle, 1, 0);
        layout.Controls.Add(new Label { Text = "Категория:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        layout.Controls.Add(_txtCategory, 1, 1);
        layout.Controls.Add(new Label { Text = "Описание:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft }, 0, 2);
        layout.Controls.Add(_txtDescription, 1, 2);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(14, 8, 14, 8),
            BackColor = Color.White
        };

        var btnSave = UiTheme.CreateButton("Сохранить", UiTheme.SuccessBtn, 120);
        var btnCancel = UiTheme.CreateButton("Отмена", UiTheme.NeutralBtn, 100);
        btnSave.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(QueryTitle))
            {
                MessageBox.Show(this, "Укажите название запроса.", "Сохранение запроса",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(btnSave);
        footer.Controls.Add(btnCancel);

        Controls.Add(layout);
        Controls.Add(footer);
    }
}
