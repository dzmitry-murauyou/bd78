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
        Text = "PostgreSQL Studio — Сохранение запроса";
        Size = new Size(510, 350);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = UiTheme.SidebarBg,
            Padding = new Padding(18, 10, 18, 10)
        };
        header.Controls.Add(new Label
        {
            Text = "Сохранить запрос в библиотеку",
            ForeColor = Color.White,
            Font = UiTheme.PageTitleFont,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        });

        var bodyWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
        var card = UiTheme.CreateCard(new Padding(16));
        card.Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _txtTitle.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _txtTitle.Text = defaultTitle;
        _txtCategory.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _txtCategory.Text = "Пользовательские запросы";
        _txtDescription.Dock = DockStyle.Fill;
        _txtDescription.Multiline = true;
        _txtDescription.Text = defaultDescription;

        layout.Controls.Add(new Label { Text = "Название:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        layout.Controls.Add(_txtTitle, 1, 0);
        layout.Controls.Add(new Label { Text = "Категория:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        layout.Controls.Add(_txtCategory, 1, 1);
        layout.Controls.Add(new Label { Text = "Описание:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, Padding = new Padding(0, 6, 0, 0) }, 0, 2);
        layout.Controls.Add(_txtDescription, 1, 2);

        card.Controls.Add(layout);
        bodyWrap.Controls.Add(card);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(16, 13, 18, 13),
            BackColor = Color.White
        };

        var btnSave = UiTheme.CreateButton("Сохранить", UiTheme.SuccessBtn, 125, 38);
        btnSave.Margin = new Padding(10, 0, 0, 0);
        var btnCancel = UiTheme.CreateSecondaryButton("Отмена", 100, 38);
        btnCancel.Margin = new Padding(0);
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

        Controls.Add(bodyWrap);
        Controls.Add(footer);
        Controls.Add(header);
    }
}
