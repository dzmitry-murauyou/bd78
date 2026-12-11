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

        Text = "Создание новой таблицы";
        Size = new Size(860, 600);
        MinimumSize = new Size(780, 520);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = UiTheme.HeaderBg,
            Padding = new Padding(14, 8, 14, 8)
        };
        header.Controls.Add(new Label
        {
            Text = "Конструктор новой таблицы PostgreSQL",
            ForeColor = Color.White,
            Font = UiTheme.TitleFont,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        });

        var topPanel = new Panel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(14, 12, 14, 6) };
        var lblTbl = new Label { Text = "Имя новой таблицы:", AutoSize = true, Left = 14, Top = 18 };
        _txtTableName.Left = 170;
        _txtTableName.Top = 14;
        _txtTableName.Width = 280;
        _txtTableName.PlaceholderText = "например: inventory";
        topPanel.Controls.Add(lblTbl);
        topPanel.Controls.Add(_txtTableName);

        var addBox = new GroupBox
        {
            Text = "Добавить столбец",
            Dock = DockStyle.Top,
            Height = 148,
            Padding = new Padding(10)
        };

        _txtColName.SetBounds(16, 44, 160, 26);
        _txtColName.PlaceholderText = "Имя столбца";

        _cmbType.SetBounds(184, 44, 155, 26);
        _cmbType.DropDownStyle = ComboBoxStyle.DropDown;
        _cmbType.Items.AddRange(new object[]
        {
            "INTEGER", "BIGINT", "VARCHAR(50)", "VARCHAR(100)", "VARCHAR(255)",
            "TEXT", "NUMERIC(10,2)", "DATE", "TIMESTAMP", "BOOLEAN"
        });
        _cmbType.Text = "VARCHAR(100)";

        _txtDefault.SetBounds(348, 44, 140, 26);
        _txtDefault.PlaceholderText = "DEFAULT (опц.)";

        _cmbFkTable.SetBounds(498, 44, 150, 26);
        _cmbFkTable.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFkTable.Items.Add("(без FK)");
        foreach (var t in _existingTables)
            _cmbFkTable.Items.Add(t);
        _cmbFkTable.SelectedIndex = 0;

        _txtFkColumn.SetBounds(656, 44, 130, 26);
        _txtFkColumn.PlaceholderText = "Поле FK (напр. id)";
        _txtFkColumn.Text = "id";
        _txtFkColumn.Enabled = false;
        _cmbFkTable.SelectedIndexChanged += (_, _) => _txtFkColumn.Enabled = _cmbFkTable.SelectedIndex > 0;

        addBox.Controls.Add(new Label { Text = "Имя столбца", Left = 16, Top = 24, AutoSize = true });
        addBox.Controls.Add(new Label { Text = "Тип данных", Left = 184, Top = 24, AutoSize = true });
        addBox.Controls.Add(new Label { Text = "Значение по умолчанию", Left = 348, Top = 24, AutoSize = true });
        addBox.Controls.Add(new Label { Text = "Внешний ключ (таблица)", Left = 498, Top = 24, AutoSize = true });
        addBox.Controls.Add(new Label { Text = "Поле FK", Left = 656, Top = 24, AutoSize = true });

        addBox.Controls.Add(_txtColName);
        addBox.Controls.Add(_cmbType);
        addBox.Controls.Add(_txtDefault);
        addBox.Controls.Add(_cmbFkTable);
        addBox.Controls.Add(_txtFkColumn);

        _chkPk.Text = "PRIMARY KEY";
        _chkPk.SetBounds(16, 86, 120, 24);
        _chkIdentity.Text = "Автоинкремент (IDENTITY)";
        _chkIdentity.SetBounds(142, 86, 200, 24);
        _chkNotNull.Text = "NOT NULL";
        _chkNotNull.SetBounds(350, 86, 95, 24);
        _chkUnique.Text = "UNIQUE";
        _chkUnique.SetBounds(452, 86, 85, 24);

        var btnAddCol = UiTheme.CreateButton("Добавить столбец", UiTheme.PrimaryBtn, 160, 30);
        btnAddCol.Location = new Point(550, 82);
        btnAddCol.Click += (_, _) => AddColumnToGrid();

        var btnRemoveCol = UiTheme.CreateButton("Удалить выбранный", UiTheme.DangerBtn, 160, 30);
        btnRemoveCol.Location = new Point(718, 82);
        btnRemoveCol.Click += (_, _) => RemoveSelectedColumn();

        addBox.Controls.Add(_chkPk);
        addBox.Controls.Add(_chkIdentity);
        addBox.Controls.Add(_chkNotNull);
        addBox.Controls.Add(_chkUnique);
        addBox.Controls.Add(btnAddCol);
        addBox.Controls.Add(btnRemoveCol);

        UiTheme.StyleGrid(_gridCols);
        _gridCols.Dock = DockStyle.Fill;
        _gridCols.Columns.Add("Name", "Столбец");
        _gridCols.Columns.Add("Type", "Тип");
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

        var centerPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 6, 14, 6) };
        centerPanel.Controls.Add(_gridCols);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(14, 8, 14, 8),
            BackColor = Color.White
        };

        var btnCreate = UiTheme.CreateButton("Создать таблицу", UiTheme.SuccessBtn, 165);
        var btnCancel = UiTheme.CreateButton("Отмена", UiTheme.NeutralBtn, 100);
        btnCreate.Click += OnCreateClick;
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(btnCreate);
        footer.Controls.Add(btnCancel);

        Controls.Add(centerPanel);
        Controls.Add(addBox);
        Controls.Add(topPanel);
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
                : "-";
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
