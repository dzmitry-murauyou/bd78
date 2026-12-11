using System.Drawing.Drawing2D;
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
    private readonly CheckBox _chkShowPass = new();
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

        Text = "PostgreSQL Studio — Подключение";
        Size = new Size(580, 575);
        MinimumSize = new Size(540, 540);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        var header = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 112,
            BackColor = UiTheme.SidebarBg,
            Padding = new Padding(22, 24, 22, 18)
        };
        var heroImg = UiTheme.LoadAssetImage("hero_banner.png");
        if (heroImg is not null)
        {
            header.BackgroundImage = heroImg;
            header.BackgroundImageLayout = ImageLayout.Stretch;
        }
        header.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, header.Width), Math.Max(1, header.Height)),
                Color.FromArgb(225, 15, 23, 42),
                Color.FromArgb(80, 15, 23, 42),
                LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(brush, header.ClientRectangle);
        };

        header.Controls.Add(new Label
        {
            Text = "Введите параметры подключения к вашей базе данных PostgreSQL",
            ForeColor = Color.FromArgb(226, 232, 240),
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            Dock = DockStyle.Top,
            Height = 24
        });
        header.Controls.Add(new Label
        {
            Text = "PostgreSQL Studio",
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 34
        });

        var bodyWrap = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            BackColor = UiTheme.PageBg
        };
        var bgImg = UiTheme.LoadAssetImage("app_bg.png");
        if (bgImg is not null)
        {
            bodyWrap.BackgroundImage = bgImg;
            bodyWrap.BackgroundImageLayout = ImageLayout.Stretch;
        }

        var card = UiTheme.CreateCard(new Padding(18, 14, 18, 10));
        card.Dock = DockStyle.Fill;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 9
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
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

        var passRow = new Panel { Dock = DockStyle.Fill, Height = 28 };
        _txtPassword.Dock = DockStyle.Fill;
        _txtPassword.UseSystemPasswordChar = true;
        _txtPassword.Text = ResultSettings.Password;
        _chkShowPass.Text = "Показать";
        _chkShowPass.Dock = DockStyle.Right;
        _chkShowPass.Width = 88;
        _chkShowPass.Padding = new Padding(8, 0, 0, 0);
        _chkShowPass.CheckedChanged += (_, _) => _txtPassword.UseSystemPasswordChar = !_chkShowPass.Checked;
        passRow.Controls.Add(_txtPassword);
        passRow.Controls.Add(_chkShowPass);

        _chkRemember.Text = "Сохранить пароль локально";
        _chkRemember.AutoSize = true;
        _chkRemember.Checked = ResultSettings.RememberPassword;

        var pgPanel = new Panel { Dock = DockStyle.Fill, Height = 28 };
        _txtPgBin.Dock = DockStyle.Fill;
        _txtPgBin.Text = string.IsNullOrWhiteSpace(ResultSettings.PgBinPath)
            ? (BackupService.DetectPgBinDirectory() ?? string.Empty)
            : ResultSettings.PgBinPath;
        var btnBrowsePg = UiTheme.CreateSecondaryButton("Обзор...", 84, 26);
        btnBrowsePg.Dock = DockStyle.Right;
        btnBrowsePg.Margin = new Padding(6, 0, 0, 0);
        btnBrowsePg.Click += (_, _) => BrowsePgBin();
        pgPanel.Controls.Add(_txtPgBin);
        pgPanel.Controls.Add(btnBrowsePg);

        AddRow(table, 0, "Хост (Host):", _txtHost);
        AddRow(table, 1, "Порт (Port):", _numPort);
        AddRow(table, 2, "База данных:", _txtDatabase);
        AddRow(table, 3, "Схема (Schema):", _txtSchema);
        AddRow(table, 4, "Пользователь:", _txtUsername);
        AddRow(table, 5, "Пароль:", passRow);
        AddRow(table, 6, string.Empty, _chkRemember);
        AddRow(table, 7, "Папка bin PostgreSQL:", pgPanel);

        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.ForeColor = UiTheme.TextMuted;
        _lblStatus.Font = UiTheme.SmallFont;
        _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        _lblStatus.AutoEllipsis = true;
        table.Controls.Add(_lblStatus, 0, 8);
        table.SetColumnSpan(_lblStatus, 2);

        card.Controls.Add(table);
        bodyWrap.Controls.Add(card);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(16, 13, 18, 13),
            BackColor = Color.White
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        _btnConnect = UiTheme.CreateButton("Подключиться", UiTheme.SuccessBtn, 145, 38);
        _btnConnect.Margin = new Padding(10, 0, 0, 0);
        _btnTest = UiTheme.CreateSecondaryButton("Проверить связь", 145, 38);
        _btnTest.Margin = new Padding(10, 0, 0, 0);
        _btnCancel = UiTheme.CreateSecondaryButton("Отмена", 100, 38);
        _btnCancel.Margin = new Padding(0);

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

        Controls.Add(bodyWrap);
        Controls.Add(footer);
        Controls.Add(header);

        AcceptButton = _btnConnect;
        CancelButton = _btnCancel;
    }

    private static void AddRow(TableLayoutPanel table, int rowIndex, string labelText, Control control)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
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
            Description = "Выберите папку bin PostgreSQL (содержащую pg_dump.exe и pg_restore.exe)"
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
