using DormitoryDbManager.Models;

namespace DormitoryDbManager.Forms;

public sealed class RestoreRowsDialog : Form
{
    private readonly DataGridView _grid = new();
    private readonly TableBackupSnapshot _snapshot;

    public List<Dictionary<string, object?>> SelectedRows { get; } = new();

    public RestoreRowsDialog(TableBackupSnapshot snapshot)
    {
        _snapshot = snapshot;

        Text = $"Выбор строк для восстановления — {snapshot.TableName}";
        Size = new Size(820, 520);
        MinimumSize = new Size(640, 400);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var topInfo = new Label
        {
            Text = $"Строк в резервной копии: {snapshot.Rows.Count}. Выделите нужные строки (Ctrl/Shift) или нажмите «Восстановить все».",
            Dock = DockStyle.Top,
            Height = 36,
            Padding = new Padding(12, 8, 12, 4),
            ForeColor = UiTheme.TextMain
        };

        UiTheme.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.MultiSelect = true;

        var cols = snapshot.Columns.OrderBy(c => c.OrdinalPosition).ToList();
        foreach (var col in cols)
        {
            _grid.Columns.Add(col.Name, col.Name);
        }

        foreach (var rowDict in snapshot.Rows)
        {
            var vals = new object[cols.Count];
            for (int i = 0; i < cols.Count; i++)
            {
                rowDict.TryGetValue(cols[i].Name, out var v);
                vals[i] = v ?? string.Empty;
            }
            _grid.Rows.Add(vals);
        }

        var center = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
        center.Controls.Add(_grid);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12, 8, 12, 8),
            BackColor = Color.White
        };

        var btnRestoreSelected = UiTheme.CreateButton("Восстановить выбранные", UiTheme.SuccessBtn, 200);
        var btnRestoreAll = UiTheme.CreateButton("Восстановить все", UiTheme.PrimaryBtn, 165);
        var btnCancel = UiTheme.CreateButton("Отмена", UiTheme.NeutralBtn, 100);

        btnRestoreSelected.Click += (_, _) =>
        {
            SelectedRows.Clear();
            foreach (DataGridViewRow row in _grid.SelectedRows)
            {
                if (row.Index >= 0 && row.Index < _snapshot.Rows.Count)
                    SelectedRows.Add(_snapshot.Rows[row.Index]);
            }
            if (SelectedRows.Count == 0)
            {
                MessageBox.Show(this, "Выберите хотя бы одну строку в таблице.", "Восстановление строк",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };

        btnRestoreAll.Click += (_, _) =>
        {
            SelectedRows.Clear();
            SelectedRows.AddRange(_snapshot.Rows);
            DialogResult = DialogResult.OK;
            Close();
        };

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(btnRestoreSelected);
        footer.Controls.Add(btnRestoreAll);
        footer.Controls.Add(btnCancel);

        Controls.Add(center);
        Controls.Add(topInfo);
        Controls.Add(footer);
    }
}
