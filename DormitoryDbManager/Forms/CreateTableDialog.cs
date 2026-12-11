using DormitoryDbManager.Services;

namespace DormitoryDbManager.Forms;

public sealed class CreateTableDialog : Form
{
    private readonly TextBox _txtTableName = new();
    private readonly DataGridView _gridCols = new();
    private readonly List<NewColumnDefinition> _columns = new();
    private readonly List<string> _existingTables;

    private readonly TextBox _txtColName = new();
    private readonly ComboBox _cmbType = new();
    private readonly CheckBox _chkPk = new();
    private readonly CheckBox _chkIdentity = new();
    private readonly CheckBox _chkNotNull = new();
    private readonly CheckBox _chkUnique = new();
    private readonly TextBox _txtDefault = new();
    private readonly ComboBox _cmbFkTable = new();
    private readonly TextBox _txtFkColumn = new();

    public string TableName => _txtTableName.Text.Trim();
    public IReadOnlyList<NewColumnDefinition> Columns => _columns;

    public CreateTableDialog(List<string> existingTables)
    {
        _existingTables = existingTables;

        Text = "PostgreSQL Studio — Создание новой таблицы";
        Size = new Size(920, 640);
        MinimumSize = new Size(800, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = UiTheme.SidebarBg,
            Padding = new Padding(18, 10, 18, 10)
        };
        header.Controls.Add(new Label
        {
            Text = "Конструктор новой таблицы PostgreSQL",
            ForeColor = Color.White,
            Font = UiTheme.PageTitleFont,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        });

        var bodyWrap = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14)
        };

        // Top card: table name
        var topCard = UiTheme.CreateCard(new Padding(14, 10, 14, 10));
        topCard.Dock = DockStyle.Top;
        topCard.Height = 54;

        var topRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topRow.Controls.Add(new Label
        {
            Text = "Имя новой таблицы:",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UiTheme.BoldFont
        }, 0, 0);
        _txtTableName.Anchor = AnchorStyles.Left;
        _txtTableName.Width = 320;
        _txtTableName.PlaceholderText = "например: inventory";
        topRow.Controls.Add(_txtTableName, 1, 0);
        topCard.Controls.Add(topRow);

        // Middle card: add column form (fully responsive TableLayoutPanel)
        var addCardWrap = new Panel { Dock = DockStyle.Top, Height = 152, Padding = new Padding(0, 10, 0, 10) };
        var addCard = UiTheme.CreateCard(new Padding(14, 10, 14, 10));
        addCard.Dock = DockStyle.Fill;

        var formLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 3
        };
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        formLayout.Controls.Add(new Label { Text = "Имя столбца", Dock = DockStyle.Fill, Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted }, 0, 0);
        formLayout.Controls.Add(new Label { Text = "Тип данных", Dock = DockStyle.Fill, Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted }, 1, 0);
        formLayout.Controls.Add(new Label { Text = "DEFAULT", Dock = DockStyle.Fill, Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted }, 2, 0);
        formLayout.Controls.Add(new Label { Text = "Внешний ключ (таблица)", Dock = DockStyle.Fill, Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted }, 3, 0);
        formLayout.Controls.Add(new Label { Text = "Поле FK", Dock = DockStyle.Fill, Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted }, 4, 0);

        _txtColName.Dock = DockStyle.Fill;
        _txtColName.Margin = new Padding(0, 2, 8, 2);
        _txtColName.PlaceholderText = "column_name";

        _cmbType.Dock = DockStyle.Fill;
        _cmbType.Margin = new Padding(0, 2, 8, 2);
        _cmbType.DropDownStyle = ComboBoxStyle.DropDown;
        _cmbType.Items.AddRange(new object[]
        {
            "INTEGER", "BIGINT", "VARCHAR(50)", "VARCHAR(100)", "VARCHAR(255)",
            "TEXT", "NUMERIC(10,2)", "DATE", "TIMESTAMP", "BOOLEAN"
        });
        _cmbType.Text = "VARCHAR(100)";

        _txtDefault.Dock = DockStyle.Fill;
        _txtDefault.Margin = new Padding(0, 2, 8, 2);
        _txtDefault.PlaceholderText = "опционально";

        _cmbFkTable.Dock = DockStyle.Fill;
        _cmbFkTable.Margin = new Padding(0, 2, 8, 2);
        _cmbFkTable.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFkTable.Items.Add("(без FK)");
        foreach (var t in _existingTables)
            _cmbFkTable.Items.Add(t);
        _cmbFkTable.SelectedIndex = 0;

        _txtFkColumn.Dock = DockStyle.Fill;
        _txtFkColumn.Margin = new Padding(0, 2, 0, 2);
        _txtFkColumn.Text = "id";
        _txtFkColumn.Enabled = false;
        _cmbFkTable.SelectedIndexChanged += (_, _) => _txtFkColumn.Enabled = _cmbFkTable.SelectedIndex > 0;

        formLayout.Controls.Add(_txtColName, 0, 1);
        formLayout.Controls.Add(_cmbType, 1, 1);
        formLayout.Controls.Add(_txtDefault, 2, 1);
        formLayout.Controls.Add(_cmbFkTable, 3, 1);
        formLayout.Controls.Add(_txtFkColumn, 4, 1);

        var flagsAndBtns = new Panel { Dock = DockStyle.Fill };
        var flagsFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0), WrapContents = false };
        _chkPk.Text = "PRIMARY KEY";
        _chkPk.AutoSize = true;
        _chkPk.Margin = new Padding(0, 4, 14, 0);
        _chkIdentity.Text = "IDENTITY";
        _chkIdentity.AutoSize = true;
        _chkIdentity.Margin = new Padding(0, 4, 14, 0);
        _chkNotNull.Text = "NOT NULL";
        _chkNotNull.AutoSize = true;
        _chkNotNull.Margin = new Padding(0, 4, 14, 0);
        _chkUnique.Text = "UNIQUE";
        _chkUnique.AutoSize = true;
        _chkUnique.Margin = new Padding(0, 4, 0, 0);

        flagsFlow.Controls.Add(_chkPk);
        flagsFlow.Controls.Add(_chkIdentity);
        flagsFlow.Controls.Add(_chkNotNull);
        flagsFlow.Controls.Add(_chkUnique);

        var btnsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 310,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 4, 0, 0),
            WrapContents = false
        };
        var btnRemoveCol = UiTheme.CreateSecondaryButton("Удалить выбранный", 150, 32);
        btnRemoveCol.Margin = new Padding(0);
        btnRemoveCol.Click += (_, _) => RemoveSelectedColumn();

        var btnAddCol = UiTheme.CreateButton("+ Добавить столбец", UiTheme.PrimaryBtn, 148, 32);
        btnAddCol.Click += (_, _) => AddColumnToGrid();

        btnsFlow.Controls.Add(btnRemoveCol);
        btnsFlow.Controls.Add(btnAddCol);

        flagsAndBtns.Controls.Add(flagsFlow);
        flagsAndBtns.Controls.Add(btnsFlow);

        formLayout.Controls.Add(flagsAndBtns, 0, 2);
        formLayout.SetColumnSpan(flagsAndBtns, 5);

        addCard.Controls.Add(formLayout);
        addCardWrap.Controls.Add(addCard);

        // Bottom card: grid of columns
        var gridCard = UiTheme.CreateCard(new Padding(1));
        gridCard.Dock = DockStyle.Fill;

        UiTheme.StyleGrid(_gridCols);
        _gridCols.Dock = DockStyle.Fill;
        _gridCols.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _gridCols.Columns.Add("Name", "Столбец");
        _gridCols.Columns.Add("Type", "Тип данных");
        _gridCols.Columns.Add("PK", "PK");
        _gridCols.Columns.Add("Identity", "Авто");
        _gridCols.Columns.Add("NotNull", "NOT NULL");
        _gridCols.Columns.Add("Unique", "UNIQUE");
        _gridCols.Columns.Add("Default", "DEFAULT");
        _gridCols.Columns.Add("FK", "Внешний ключ");

        _columns.Add(new NewColumnDefinition
        {
            Name = "id",
            SqlType = "INTEGER",
            IsPrimaryKey = true,
            IsIdentity = true,
            IsNotNull = true
        });
        RefreshGrid();

        gridCard.Controls.Add(_gridCols);

        bodyWrap.Controls.Add(gridCard);
        bodyWrap.Controls.Add(addCardWrap);
        bodyWrap.Controls.Add(topCard);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(16, 13, 18, 13),
            BackColor = Color.White
        };

        var btnCreate = UiTheme.CreateButton("Создать таблицу", UiTheme.SuccessBtn, 160, 38);
        btnCreate.Margin = new Padding(10, 0, 0, 0);
        var btnCancel = UiTheme.CreateSecondaryButton("Отмена", 100, 38);
        btnCancel.Margin = new Padding(0);
        btnCreate.Click += OnCreateClick;
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(btnCreate);
        footer.Controls.Add(btnCancel);

        Controls.Add(bodyWrap);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private void AddColumnToGrid()
    {
        var name = _txtColName.Text.Trim();
        var type = _cmbType.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(type))
        {
            MessageBox.Show(this, "Укажите имя и тип столбца.", "Добавление столбца",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_columns.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, $"Столбец «{name}» уже добавлен.", "Добавление столбца",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _columns.Add(new NewColumnDefinition
        {
            Name = name,
            SqlType = type,
            IsPrimaryKey = _chkPk.Checked,
            IsIdentity = _chkIdentity.Checked,
            IsNotNull = _chkNotNull.Checked || _chkPk.Checked,
            IsUnique = _chkUnique.Checked,
            DefaultExpression = string.IsNullOrWhiteSpace(_txtDefault.Text) ? null : _txtDefault.Text.Trim(),
            ForeignTable = _cmbFkTable.SelectedIndex > 0 ? _cmbFkTable.SelectedItem?.ToString() : null,
            ForeignColumn = _cmbFkTable.SelectedIndex > 0 ? _txtFkColumn.Text.Trim() : null
        });

        _txtColName.Clear();
        _txtDefault.Clear();
        _chkPk.Checked = false;
        _chkIdentity.Checked = false;
        _chkNotNull.Checked = false;
        _chkUnique.Checked = false;
        _cmbFkTable.SelectedIndex = 0;

        RefreshGrid();
    }

    private void RemoveSelectedColumn()
    {
        if (_gridCols.CurrentRow is null)
            return;
        int idx = _gridCols.CurrentRow.Index;
        if (idx >= 0 && idx < _columns.Count)
        {
            _columns.RemoveAt(idx);
            RefreshGrid();
        }
    }

    private void RefreshGrid()
    {
        _gridCols.Rows.Clear();
        foreach (var c in _columns)
        {
            var fkText = !string.IsNullOrWhiteSpace(c.ForeignTable)
                ? $"{c.ForeignTable}({c.ForeignColumn})"
                : "—";
            _gridCols.Rows.Add(
                c.Name,
                c.SqlType,
                c.IsPrimaryKey ? "Да" : "",
                c.IsIdentity ? "Да" : "",
                c.IsNotNull ? "Да" : "",
                c.IsUnique ? "Да" : "",
                c.DefaultExpression ?? "",
                fkText);
        }
    }

    private void OnCreateClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TableName))
        {
            MessageBox.Show(this, "Введите имя новой таблицы.", "Создание таблицы",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_columns.Count == 0)
        {
            MessageBox.Show(this, "Добавьте хотя бы один столбец.", "Создание таблицы",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
