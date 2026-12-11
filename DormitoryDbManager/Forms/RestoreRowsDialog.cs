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

        Text = $"Восстановление строк — {snapshot.TableName}";
        Size = new Size(880, 560);
        MinimumSize = new Size(680, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 68,
            BackColor = UiTheme.SidebarBg,
            Padding = new Padding(18, 12, 18, 12)
        };
        header.Controls.Add(new Label
        {
            Text = $"Выбор строк для восстановления — {snapshot.TableName}",
            ForeColor = Color.White,
            Font = UiTheme.PageTitleFont,
            Dock = DockStyle.Top,
            Height = 24
        });
        header.Controls.Add(new Label
        {
            Text = $"Строк в снимке: {snapshot.Rows.Count}. Выделите нужные строки (Ctrl/Shift) или нажмите «Восстановить все».",
            ForeColor = UiTheme.SidebarMuted,
            Font = UiTheme.SmallFont,
            Dock = DockStyle.Bottom,
            Height = 16
        });

        var bodyWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
        var card = UiTheme.CreateCard(new Padding(1));
        card.Dock = DockStyle.Fill;

        UiTheme.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.MultiSelect = true;

        var cols = snapshot.Columns.OrderBy(c => c.OrdinalPosition).ToList();
        foreach (var col in cols)
            _grid.Columns.Add(col.Name, col.Name);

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

        card.Controls.Add(_grid);
        bodyWrap.Controls.Add(card);

        Shown += (_, _) => UiTheme.AutoFitGrid(_grid);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(16, 10, 16, 10),
            BackColor = Color.White
        };

        var btnRestoreSelected = UiTheme.CreateButton("Восстановить выбранные", UiTheme.SuccessBtn, 200, 36);
        var btnRestoreAll = UiTheme.CreateButton("Восстановить все", UiTheme.PrimaryBtn, 165, 36);
        var btnCancel = UiTheme.CreateSecondaryButton("Отмена", 96, 36);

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

        Controls.Add(bodyWrap);
        Controls.Add(footer);
        Controls.Add(header);
    }
}
