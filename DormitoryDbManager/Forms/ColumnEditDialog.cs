using DormitoryDbManager.Models;
using DormitoryDbManager.Services;

namespace DormitoryDbManager.Forms;

public sealed class ColumnEditDialog : Form
{
    private readonly TextBox _txtName = new();
    private readonly ComboBox _cmbType = new();
    private readonly CheckBox _chkNotNull = new();
    private readonly CheckBox _chkUnique = new();
    private readonly TextBox _txtDefault = new();
    private readonly bool _isEditMode;

    public string ColumnName => _txtName.Text.Trim();
    public string SqlType => _cmbType.Text.Trim();
    public bool IsNotNull => _chkNotNull.Checked;
    public bool IsUnique => _chkUnique.Checked;
    public string? DefaultExpression => string.IsNullOrWhiteSpace(_txtDefault.Text) ? null : _txtDefault.Text.Trim();

    public ColumnEditDialog(string tableName, ColumnMetadata? existing = null)
    {
        _isEditMode = existing is not null;

        Text = _isEditMode
            ? $"PostgreSQL Studio — Редактирование столбца ({tableName}.{existing!.Name})"
            : $"PostgreSQL Studio — Новый столбец ({tableName})";
        Size = new Size(490, 380);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 54,
            BackColor = UiTheme.SidebarBg,
            Padding = new Padding(18, 10, 18, 10)
        };
        header.Controls.Add(new Label
        {
            Text = Text,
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
            RowCount = 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _txtName.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbType.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbType.DropDownStyle = ComboBoxStyle.DropDown;
        _cmbType.Items.AddRange(new object[]
        {
            "INTEGER", "BIGINT", "VARCHAR(50)", "VARCHAR(100)", "VARCHAR(255)",
            "TEXT", "NUMERIC(10,2)", "DATE", "TIMESTAMP", "BOOLEAN"
        });

        _txtDefault.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _txtDefault.PlaceholderText = "например: 0 или 'Новая'";

        _chkNotNull.Text = "NOT NULL (обязательное поле)";
        _chkNotNull.AutoSize = true;

        _chkUnique.Text = "UNIQUE (уникальное значение)";
        _chkUnique.AutoSize = true;
        _chkUnique.Visible = !_isEditMode;

        if (existing is not null)
        {
            _txtName.Text = existing.Name;
            _cmbType.Text = existing.FullSqlType;
            _chkNotNull.Checked = !existing.IsNullable;
            _txtDefault.Text = existing.ColumnDefault ?? string.Empty;
        }
        else
        {
            _cmbType.Text = "VARCHAR(100)";
        }

        AddRow(layout, 0, "Имя столбца:", _txtName);
        AddRow(layout, 1, "Тип данных:", _cmbType);
        AddRow(layout, 2, "DEFAULT:", _txtDefault);
        AddRow(layout, 3, "", _chkNotNull);
        AddRow(layout, 4, "", _chkUnique);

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

        var btnOk = UiTheme.CreateButton(_isEditMode ? "Сохранить" : "Добавить", UiTheme.SuccessBtn, 130, 38);
        btnOk.Margin = new Padding(10, 0, 0, 0);
        var btnCancel = UiTheme.CreateSecondaryButton("Отмена", 100, 38);
        btnCancel.Margin = new Padding(0);
        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(ColumnName) || string.IsNullOrWhiteSpace(SqlType))
            {
                MessageBox.Show(this, "Укажите имя столбца и тип данных.", "Столбец",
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

        footer.Controls.Add(btnOk);
        footer.Controls.Add(btnCancel);

        Controls.Add(bodyWrap);
        Controls.Add(footer);
        Controls.Add(header);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
    }

    private static void AddRow(TableLayoutPanel t, int row, string label, Control c)
    {
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        t.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        t.Controls.Add(c, 1, row);
    }

    public NewColumnDefinition ToNewColumnDefinition() => new()
    {
        Name = ColumnName,
        SqlType = SqlType,
        IsNotNull = IsNotNull,
        IsUnique = IsUnique,
        DefaultExpression = DefaultExpression
    };
}
