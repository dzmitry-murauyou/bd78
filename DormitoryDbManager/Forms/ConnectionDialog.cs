using DormitoryDbManager.Models;
using DormitoryDbManager.Services;

namespace DormitoryDbManager.Forms;

public sealed class ConnectionDialog : Form
{
    private readonly TextBox _txtHost = new();
    private readonly NumericUpDown _numPort = new();
    private readonly TextBox _txtDatabase = new();
    private readonly TextBox _txtSchema = new();
    private readonly TextBox _txtUsername = new();
    private readonly TextBox _txtPassword = new();
    private readonly CheckBox _chkRemember = new();
    private readonly TextBox _txtPgBin = new();
    private readonly Label _lblStatus = new();
    private readonly Button _btnTest;
    private readonly Button _btnConnect;
    private readonly Button _btnCancel;

    public ConnectionSettings ResultSettings { get; private set; }

    public ConnectionDialog(ConnectionSettings initialSettings)
    {
        ResultSettings = initialSettings.Clone();

        Text = "Подключение к базе данных PostgreSQL";
        Size = new Size(560, 470);
        MinimumSize = new Size(520, 440);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = UiTheme.HeaderBg,
            Padding = new Padding(16, 10, 16, 10)
        };
        header.Controls.Add(new Label
        {
            Text = "Параметры подключения к PostgreSQL",
            ForeColor = Color.White,
            Font = UiTheme.TitleFont,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        });

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 14, 18, 8),
            ColumnCount = 2,
            RowCount = 9
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _txtHost.Dock = DockStyle.Fill;
        _txtHost.Text = ResultSettings.Host;

        _numPort.Minimum = 1;
        _numPort.Maximum = 65535;
        _numPort.Value = ResultSettings.Port is >= 1 and <= 65535 ? ResultSettings.Port : 5432;
        _numPort.Width = 110;

        _txtDatabase.Dock = DockStyle.Fill;
        _txtDatabase.Text = ResultSettings.Database;

        _txtSchema.Dock = DockStyle.Fill;
        _txtSchema.Text = ResultSettings.Schema;

        _txtUsername.Dock = DockStyle.Fill;
        _txtUsername.Text = ResultSettings.Username;

        _txtPassword.Dock = DockStyle.Fill;
        _txtPassword.UseSystemPasswordChar = true;
        _txtPassword.Text = ResultSettings.Password;

        _chkRemember.Text = "Сохранить пароль локально в connection_settings.json";
        _chkRemember.AutoSize = true;
        _chkRemember.Checked = ResultSettings.RememberPassword;

        var pgPanel = new Panel { Dock = DockStyle.Fill, Height = 30 };
        _txtPgBin.Dock = DockStyle.Fill;
        _txtPgBin.Text = string.IsNullOrWhiteSpace(ResultSettings.PgBinPath)
            ? (BackupService.DetectPgBinDirectory() ?? string.Empty)
            : ResultSettings.PgBinPath;
        var btnBrowsePg = new Button
        {
            Text = "Обзор...",
            Dock = DockStyle.Right,
            Width = 84
        };
        btnBrowsePg.Click += (_, _) => BrowsePgBin();
        pgPanel.Controls.Add(_txtPgBin);
        pgPanel.Controls.Add(btnBrowsePg);

        AddRow(table, 0, "Хост (Host):", _txtHost);
        AddRow(table, 1, "Порт (Port):", _numPort);
        AddRow(table, 2, "База данных:", _txtDatabase);
        AddRow(table, 3, "Схема (Schema):", _txtSchema);
        AddRow(table, 4, "Пользователь:", _txtUsername);
        AddRow(table, 5, "Пароль:", _txtPassword);
        AddRow(table, 6, string.Empty, _chkRemember);
        AddRow(table, 7, "Папка bin PostgreSQL:", pgPanel);

        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.ForeColor = UiTheme.TextMuted;
        _lblStatus.AutoEllipsis = true;
        table.Controls.Add(_lblStatus, 0, 8);
        table.SetColumnSpan(_lblStatus, 2);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(14, 8, 14, 8),
            BackColor = Color.White
        };

        _btnConnect = UiTheme.CreateButton("Подключиться", UiTheme.SuccessBtn, 145);
        _btnTest = UiTheme.CreateButton("Проверить связь", UiTheme.PrimaryBtn, 155);
        _btnCancel = UiTheme.CreateButton("Отмена", UiTheme.NeutralBtn, 100);

        _btnConnect.Click += async (_, _) => await OnConnectAsync();
        _btnTest.Click += async (_, _) => await OnTestAsync();
        _btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(_btnConnect);
        footer.Controls.Add(_btnCancel);
        footer.Controls.Add(_btnTest);

        Controls.Add(table);
        Controls.Add(footer);
        Controls.Add(header);

        AcceptButton = _btnConnect;
        CancelButton = _btnCancel;
    }

    private static void AddRow(TableLayoutPanel table, int rowIndex, string labelText, Control control)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        var lbl = new Label
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = UiTheme.TextMain
        };
        table.Controls.Add(lbl, 0, rowIndex);
        table.Controls.Add(control, 1, rowIndex);
    }

    private void BrowsePgBin()
    {
        using var fbd = new FolderBrowserDialog
        {
            Description = "Выберите папку bin установленного PostgreSQL (содержащую pg_dump.exe и pg_restore.exe)"
        };
        if (Directory.Exists(_txtPgBin.Text))
            fbd.SelectedPath = _txtPgBin.Text;

        if (fbd.ShowDialog(this) == DialogResult.OK)
            _txtPgBin.Text = fbd.SelectedPath;
    }

    private ConnectionSettings CollectSettings()
    {
        return new ConnectionSettings
        {
            Host = string.IsNullOrWhiteSpace(_txtHost.Text) ? "localhost" : _txtHost.Text.Trim(),
            Port = (int)_numPort.Value,
            Database = _txtDatabase.Text.Trim(),
            Schema = string.IsNullOrWhiteSpace(_txtSchema.Text) ? "public" : _txtSchema.Text.Trim(),
            Username = _txtUsername.Text.Trim(),
            Password = _txtPassword.Text,
            RememberPassword = _chkRemember.Checked,
            PgBinPath = _txtPgBin.Text.Trim()
        };
    }

    private async Task OnTestAsync()
    {
        var cfg = CollectSettings();
        if (string.IsNullOrWhiteSpace(cfg.Database) || string.IsNullOrWhiteSpace(cfg.Username))
        {
            MessageBox.Show(this, "Укажите имя базы данных и пользователя.", "Проверка подключения",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ToggleBusy(true, "Проверка подключения...");
        try
        {
            var svc = new DatabaseService(cfg);
            var version = await svc.TestConnectionAsync(cfg);
            _lblStatus.ForeColor = UiTheme.SuccessBtn;
            _lblStatus.Text = "Успешно: " + version;
        }
        catch (Exception ex)
        {
            _lblStatus.ForeColor = UiTheme.DangerBtn;
            _lblStatus.Text = "Ошибка: " + ex.Message;
            UiTheme.ShowError(this, "Ошибка подключения", ex);
        }
        finally
        {
            ToggleBusy(false);
        }
    }

    private async Task OnConnectAsync()
    {
        var cfg = CollectSettings();
        if (string.IsNullOrWhiteSpace(cfg.Database) || string.IsNullOrWhiteSpace(cfg.Username))
        {
            MessageBox.Show(this, "Укажите имя базы данных и пользователя.", "Подключение",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ToggleBusy(true, "Подключение к серверу...");
        try
        {
            var svc = new DatabaseService(cfg);
            await svc.TestConnectionAsync(cfg);
            cfg.Save();
            ResultSettings = cfg;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _lblStatus.ForeColor = UiTheme.DangerBtn;
            _lblStatus.Text = "Ошибка: " + ex.Message;
            UiTheme.ShowError(this, "Не удалось подключиться", ex);
        }
        finally
        {
            ToggleBusy(false);
        }
    }

    private void ToggleBusy(bool busy, string? status = null)
    {
        _btnConnect.Enabled = !busy;
        _btnTest.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        if (status is not null)
        {
            _lblStatus.ForeColor = UiTheme.TextMuted;
            _lblStatus.Text = status;
        }
    }
}
