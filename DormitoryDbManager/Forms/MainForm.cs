using System.Data;
using System.Text;
using DormitoryDbManager.Models;
using DormitoryDbManager.Services;

namespace DormitoryDbManager.Forms;

public sealed class MainForm : Form
{
    private readonly DatabaseService _db;
    private readonly QueryRepository _queryRepo;
    private readonly BackupService _backupService = new();

    private readonly Label _lblConnInfo = new();
    private readonly ComboBox _cmbSchema = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private readonly TabControl _tabs = new();

    // Tab 1: Table Data
    private readonly ComboBox _cmbDataTable = new();
    private readonly ComboBox _cmbFilterCol = new();
    private readonly ComboBox _cmbFilterOp = new();
    private readonly TextBox _txtFilterVal = new();
    private readonly DataGridView _gridData = new();
    private List<ColumnMetadata> _currentTableColumns = new();
    private DataTable? _currentTableData;

    // Tab 2: DB Structure
    private readonly ListBox _lstStructTables = new();
    private readonly DataGridView _gridStructCols = new();
    private readonly CheckBox _chkDropTableCascade = new();
    private readonly CheckBox _chkDropColCascade = new();
    private List<ColumnMetadata> _selectedStructColumns = new();

    // Tab 3: Prebuilt Lab 5 & Lab 6 Queries (Read-only SQL, no typing required)
    private readonly ComboBox _cmbQueryCategory = new();
    private readonly ListBox _lstQueries = new();
    private readonly TextBox _txtQueryDesc = new();
    private readonly TextBox _txtQuerySqlReadOnly = new();
    private readonly DataGridView _gridQueryResult = new();
    private readonly Button _btnDeleteUserQuery = UiTheme.CreateButton("Удалить пользовательский", UiTheme.DangerBtn, 195);
    private List<SavedQuery> _allQueries = new();
    private List<SavedQuery> _filteredQueries = new();
    private DataTable? _lastQueryResult;

    // Tab 4: Visual Query Builder
    private readonly ComboBox _cmbBuilderTable = new();
    private readonly CheckedListBox _chkBuilderCols = new();
    private readonly ComboBox _cmbBuilderWhereCol = new();
    private readonly ComboBox _cmbBuilderWhereOp = new();
    private readonly TextBox _txtBuilderWhereVal = new();
    private readonly ComboBox _cmbBuilderOrderCol = new();
    private readonly ComboBox _cmbBuilderOrderDir = new();
    private readonly NumericUpDown _numBuilderLimit = new();
    private readonly TextBox _txtBuilderSqlPreview = new();
    private readonly DataGridView _gridBuilderResult = new();
    private List<ColumnMetadata> _builderColumns = new();
    private DataTable? _lastBuilderResult;

    // Tab 5: Custom SQL / Transactions
    private readonly TextBox _txtCustomSql = new();
    private readonly CheckBox _chkCustomUseTx = new();
    private readonly DataGridView _gridCustomResult = new();
    private readonly Label _lblCustomMeta = new();
    private DataTable? _lastCustomResult;

    // Tab 6: Backup & Restore
    private readonly TextBox _txtPgBackupPath = new();
    private readonly ComboBox _cmbPgRestoreTable = new();
    private readonly TextBox _txtSnapshotPath = new();
    private readonly DataGridView _gridSnapshotTables = new();
    private readonly TextBox _txtBackupLog = new();
    private DatabaseBackupSnapshot? _loadedSnapshot;

    private bool _suppressSchemaChange;
    private bool _isConnected;

    public MainForm(ConnectionSettings initialSettings)
    {
        _db = new DatabaseService(initialSettings);
        _queryRepo = new QueryRepository();

        Text = "АИС «Общежитие» — Управление базой данных PostgreSQL";
        Size = new Size(1260, 800);
        MinimumSize = new Size(1020, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        BuildLayout();
        LoadQueriesList();

        Shown += async (_, _) => await OnInitialShownAsync();
    }

    private void BuildLayout()
    {
        // Header bar
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 60,
            BackColor = UiTheme.HeaderBg,
            Padding = new Padding(14, 10, 14, 10)
        };

        var titleLbl = new Label
        {
            Text = "АИС «Общежитие» — База данных PostgreSQL",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            AutoSize = true,
            Left = 14,
            Top = 8
        };

        _lblConnInfo.ForeColor = Color.FromArgb(203, 213, 225);
        _lblConnInfo.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        _lblConnInfo.AutoSize = true;
        _lblConnInfo.Left = 14;
        _lblConnInfo.Top = 34;
        _lblConnInfo.Text = "Не подключено";

        var rightHeader = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 430,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
            BackColor = Color.Transparent
        };

        var btnReconnect = UiTheme.CreateButton("Подключение к БД...", UiTheme.PrimaryBtn, 175, 34);
        btnReconnect.Click += async (_, _) => await ShowConnectionDialogAsync();

        _cmbSchema.Width = 145;
        _cmbSchema.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSchema.Margin = new Padding(6, 7, 10, 0);
        _cmbSchema.SelectedIndexChanged += async (_, _) =>
        {
            if (_suppressSchemaChange || _cmbSchema.SelectedItem is null)
                return;
            _db.Settings.Schema = _cmbSchema.SelectedItem.ToString()!;
            _db.Settings.Save();
            UpdateConnectionBanner();
            await ReloadSchemaObjectsAsync();
        };

        var lblSchema = new Label
        {
            Text = "Схема:",
            ForeColor = Color.White,
            AutoSize = true,
            Margin = new Padding(0, 10, 4, 0)
        };

        rightHeader.Controls.Add(btnReconnect);
        rightHeader.Controls.Add(_cmbSchema);
        rightHeader.Controls.Add(lblSchema);

        header.Controls.Add(titleLbl);
        header.Controls.Add(_lblConnInfo);
        header.Controls.Add(rightHeader);

        // Status strip
        var statusStrip = new StatusStrip { BackColor = Color.White };
        _statusLabel.Text = "Ожидание подключения к PostgreSQL...";
        statusStrip.Items.Add(_statusLabel);

        // Tabs
        _tabs.Dock = DockStyle.Fill;
        _tabs.Padding = new Point(12, 6);
        _tabs.TabPages.Add(BuildDataTab());
        _tabs.TabPages.Add(BuildStructureTab());
        _tabs.TabPages.Add(BuildPrebuiltQueriesTab());
        _tabs.TabPages.Add(BuildQueryBuilderTab());
        _tabs.TabPages.Add(BuildCustomSqlTab());
        _tabs.TabPages.Add(BuildBackupTab());

        Controls.Add(_tabs);
        Controls.Add(statusStrip);
        Controls.Add(header);
    }

    private TabPage BuildDataTab()
    {
        var page = new TabPage("Данные таблиц") { BackColor = UiTheme.PageBg, Padding = new Padding(10) };

        var topPanel = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Color.White, Padding = new Padding(10) };

        var row1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, WrapContents = false };
        row1.Controls.Add(new Label { Text = "Таблица:", AutoSize = true, Margin = new Padding(0, 8, 6, 0) });

        _cmbDataTable.Width = 220;
        _cmbDataTable.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbDataTable.Margin = new Padding(0, 4, 8, 0);
        _cmbDataTable.SelectedIndexChanged += async (_, _) => await LoadSelectedTableDataAsync();
        row1.Controls.Add(_cmbDataTable);

        var btnRefresh = UiTheme.CreateButton("Обновить", UiTheme.NeutralBtn, 105, 30);
        btnRefresh.Click += async (_, _) => await LoadSelectedTableDataAsync();
        row1.Controls.Add(btnRefresh);

        row1.Controls.Add(new Label { Text = "Фильтр:", AutoSize = true, Margin = new Padding(14, 8, 6, 0) });
        _cmbFilterCol.Width = 155;
        _cmbFilterCol.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFilterCol.Margin = new Padding(0, 4, 6, 0);
        row1.Controls.Add(_cmbFilterCol);

        _cmbFilterOp.Width = 135;
        _cmbFilterOp.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFilterOp.Margin = new Padding(0, 4, 6, 0);
        _cmbFilterOp.Items.AddRange(new object[]
        {
            "Содержит", "Равно", "Не равно", "Начинается с", "Больше (>)", "Меньше (<)", "IS NULL", "IS NOT NULL"
        });
        _cmbFilterOp.SelectedIndex = 0;
        row1.Controls.Add(_cmbFilterOp);

        _txtFilterVal.Width = 175;
        _txtFilterVal.Margin = new Padding(0, 5, 6, 0);
        _txtFilterVal.PlaceholderText = "Значение...";
        row1.Controls.Add(_txtFilterVal);

        var btnApplyFilter = UiTheme.CreateButton("Найти", UiTheme.PrimaryBtn, 90, 30);
        btnApplyFilter.Click += async (_, _) => await LoadSelectedTableDataAsync();
        row1.Controls.Add(btnApplyFilter);

        var btnClearFilter = UiTheme.CreateButton("Сброс", UiTheme.NeutralBtn, 80, 30);
        btnClearFilter.Click += async (_, _) =>
        {
            _txtFilterVal.Clear();
            _cmbFilterOp.SelectedIndex = 0;
            await LoadSelectedTableDataAsync();
        };
        row1.Controls.Add(btnClearFilter);

        var row2 = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, WrapContents = false };
        var btnAddRow = UiTheme.CreateButton("+ Добавить запись", UiTheme.SuccessBtn, 165, 30);
        var btnEditRow = UiTheme.CreateButton("Изменить запись", UiTheme.PrimaryBtn, 155, 30);
        var btnDelRow = UiTheme.CreateButton("Удалить выбранные", UiTheme.DangerBtn, 170, 30);
        var btnExportTable = UiTheme.CreateButton("Экспорт таблицы в Excel", UiTheme.SuccessBtn, 200, 30);
        var btnExportAll = UiTheme.CreateButton("Экспорт всей БД в Excel", UiTheme.NeutralBtn, 200, 30);

        btnAddRow.Click += async (_, _) => await OnAddRowAsync();
        btnEditRow.Click += async (_, _) => await OnEditRowAsync();
        btnDelRow.Click += async (_, _) => await OnDeleteRowsAsync();
        btnExportTable.Click += (_, _) => ExportCurrentTable();
        btnExportAll.Click += async (_, _) => await ExportEntireDatabaseAsync();

        row2.Controls.Add(btnAddRow);
        row2.Controls.Add(btnEditRow);
        row2.Controls.Add(btnDelRow);
        row2.Controls.Add(btnExportTable);
        row2.Controls.Add(btnExportAll);

        topPanel.Controls.Add(row2);
        topPanel.Controls.Add(row1);

        UiTheme.StyleGrid(_gridData);
        _gridData.Dock = DockStyle.Fill;
        _gridData.MultiSelect = true;
        _gridData.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0)
                await OnEditRowAsync();
        };

        var gridWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        gridWrap.Controls.Add(_gridData);

        page.Controls.Add(gridWrap);
        page.Controls.Add(topPanel);
        return page;
    }

    private TabPage BuildStructureTab()
    {
        var page = new TabPage("Структура БД") { BackColor = UiTheme.PageBg, Padding = new Padding(10) };

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 290,
            FixedPanel = FixedPanel.Panel1
        };

        // Left: Tables list
        var leftGroup = new GroupBox
        {
            Text = "Таблицы схемы",
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            BackColor = Color.White
        };

        _lstStructTables.Dock = DockStyle.Fill;
        _lstStructTables.BorderStyle = BorderStyle.FixedSingle;
        _lstStructTables.Font = new Font("Segoe UI", 10f);
        _lstStructTables.SelectedIndexChanged += async (_, _) => await LoadStructColumnsAsync();

        var leftButtons = new Panel { Dock = DockStyle.Bottom, Height = 108, Padding = new Padding(0, 6, 0, 0) };
        var btnCreateTable = UiTheme.CreateButton("+ Создать таблицу...", UiTheme.SuccessBtn, 250, 32);
        btnCreateTable.Dock = DockStyle.Top;
        btnCreateTable.Click += async (_, _) => await OnCreateTableAsync();

        _chkDropTableCascade.Text = "CASCADE при удалении таблицы";
        _chkDropTableCascade.Dock = DockStyle.Bottom;
        _chkDropTableCascade.Height = 24;

        var btnDropTable = UiTheme.CreateButton("Удалить таблицу", UiTheme.DangerBtn, 250, 32);
        btnDropTable.Dock = DockStyle.Bottom;
        btnDropTable.Click += async (_, _) => await OnDropTableAsync();

        leftButtons.Controls.Add(btnCreateTable);
        leftButtons.Controls.Add(btnDropTable);
        leftButtons.Controls.Add(_chkDropTableCascade);

        leftGroup.Controls.Add(_lstStructTables);
        leftGroup.Controls.Add(leftButtons);
        split.Panel1.Controls.Add(leftGroup);

        // Right: Columns grid + actions
        var rightGroup = new GroupBox
        {
            Text = "Поля (столбцы) выбранной таблицы",
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            BackColor = Color.White
        };

        var colToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false };
        var btnAddCol = UiTheme.CreateButton("+ Добавить поле...", UiTheme.SuccessBtn, 160, 32);
        var btnEditCol = UiTheme.CreateButton("Изменить поле...", UiTheme.PrimaryBtn, 155, 32);
        var btnDropCol = UiTheme.CreateButton("Удалить поле", UiTheme.DangerBtn, 140, 32);
        _chkDropColCascade.Text = "CASCADE";
        _chkDropColCascade.AutoSize = true;
        _chkDropColCascade.Margin = new Padding(8, 10, 0, 0);

        btnAddCol.Click += async (_, _) => await OnAddColumnAsync();
        btnEditCol.Click += async (_, _) => await OnEditColumnAsync();
        btnDropCol.Click += async (_, _) => await OnDropColumnAsync();

        colToolbar.Controls.Add(btnAddCol);
        colToolbar.Controls.Add(btnEditCol);
        colToolbar.Controls.Add(btnDropCol);
        colToolbar.Controls.Add(_chkDropColCascade);

        UiTheme.StyleGrid(_gridStructCols);
        _gridStructCols.Dock = DockStyle.Fill;
        _gridStructCols.Columns.Add("Name", "Столбец");
        _gridStructCols.Columns.Add("Type", "Тип данных");
        _gridStructCols.Columns.Add("Nullable", "NULL");
        _gridStructCols.Columns.Add("Default", "По умолчанию");
        _gridStructCols.Columns.Add("PK", "PK");
        _gridStructCols.Columns.Add("FK", "Внешний ключ");
        _gridStructCols.Columns.Add("Auto", "Авто");

        rightGroup.Controls.Add(_gridStructCols);
        rightGroup.Controls.Add(colToolbar);
        split.Panel2.Controls.Add(rightGroup);

        page.Controls.Add(split);
        return page;
    }

    private TabPage BuildPrebuiltQueriesTab()
    {
        var page = new TabPage("Запросы ЛР №5 и №6") { BackColor = UiTheme.PageBg, Padding = new Padding(10) };

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 390
        };

        // Left: query selection
        var leftPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10) };

        var catRow = new Panel { Dock = DockStyle.Top, Height = 36 };
        catRow.Controls.Add(new Label { Text = "Раздел:", Left = 0, Top = 7, AutoSize = true });
        _cmbQueryCategory.SetBounds(68, 3, 290, 26);
        _cmbQueryCategory.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbQueryCategory.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _cmbQueryCategory.Items.AddRange(new object[]
        {
            "Все запросы",
            "Лабораторная работа №5",
            "Лабораторная работа №6",
            "Пользовательские запросы"
        });
        _cmbQueryCategory.SelectedIndex = 0;
        _cmbQueryCategory.SelectedIndexChanged += (_, _) => FilterPrebuiltQueries();
        catRow.Controls.Add(_cmbQueryCategory);

        _lstQueries.Dock = DockStyle.Fill;
        _lstQueries.BorderStyle = BorderStyle.FixedSingle;
        _lstQueries.SelectedIndexChanged += (_, _) => ShowSelectedPrebuiltQueryDetails();

        var detailsBox = new Panel { Dock = DockStyle.Bottom, Height = 235, Padding = new Padding(0, 8, 0, 0) };
        var lblDesc = new Label { Text = "Формулировка задания:", Dock = DockStyle.Top, Height = 20, Font = UiTheme.BoldFont };
        _txtQueryDesc.Dock = DockStyle.Top;
        _txtQueryDesc.Height = 62;
        _txtQueryDesc.Multiline = true;
        _txtQueryDesc.ReadOnly = true;
        _txtQueryDesc.ScrollBars = ScrollBars.Vertical;
        _txtQueryDesc.BackColor = Color.FromArgb(248, 250, 252);

        var lblSql = new Label { Text = "Готовый SQL-код (только просмотр для ЛР 5–6):", Dock = DockStyle.Top, Height = 22, Font = UiTheme.BoldFont };
        _txtQuerySqlReadOnly.Dock = DockStyle.Fill;
        _txtQuerySqlReadOnly.Multiline = true;
        _txtQuerySqlReadOnly.ReadOnly = true;
        _txtQuerySqlReadOnly.ScrollBars = ScrollBars.Both;
        _txtQuerySqlReadOnly.Font = UiTheme.MonoFont;
        _txtQuerySqlReadOnly.BackColor = Color.FromArgb(248, 250, 252);

        detailsBox.Controls.Add(_txtQuerySqlReadOnly);
        detailsBox.Controls.Add(lblSql);
        detailsBox.Controls.Add(_txtQueryDesc);
        detailsBox.Controls.Add(lblDesc);

        leftPanel.Controls.Add(_lstQueries);
        leftPanel.Controls.Add(detailsBox);
        leftPanel.Controls.Add(catRow);
        split.Panel1.Controls.Add(leftPanel);

        // Right: actions + result grid
        var rightPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10) };

        var btnBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 82 };
        var btnRun = UiTheme.CreateButton("▶ Выполнить запрос", UiTheme.SuccessBtn, 175, 34);
        var btnSaveSql = UiTheme.CreateButton("Сохранить в .sql", UiTheme.PrimaryBtn, 150, 34);
        var btnSaveJson = UiTheme.CreateButton("Сохранить в .json", UiTheme.NeutralBtn, 155, 34);
        var btnExportXlsx = UiTheme.CreateButton("Экспорт в Excel (.xlsx)", UiTheme.SuccessBtn, 190, 34);

        btnRun.Click += async (_, _) => await RunSelectedPrebuiltQueryAsync();
        btnSaveSql.Click += (_, _) => SaveSelectedQueryToFile(asJson: false);
        btnSaveJson.Click += (_, _) => SaveSelectedQueryToFile(asJson: true);
        btnExportXlsx.Click += (_, _) => ExportDataTableDialog(_lastQueryResult, "query_result.xlsx");
        _btnDeleteUserQuery.Click += (_, _) => DeleteSelectedUserQuery();
        _btnDeleteUserQuery.Enabled = false;

        btnBar.Controls.Add(btnRun);
        btnBar.Controls.Add(btnSaveSql);
        btnBar.Controls.Add(btnSaveJson);
        btnBar.Controls.Add(btnExportXlsx);
        btnBar.Controls.Add(_btnDeleteUserQuery);

        UiTheme.StyleGrid(_gridQueryResult);
        _gridQueryResult.Dock = DockStyle.Fill;

        rightPanel.Controls.Add(_gridQueryResult);
        rightPanel.Controls.Add(btnBar);
        split.Panel2.Controls.Add(rightPanel);

        page.Controls.Add(split);
        return page;
    }

    private TabPage BuildQueryBuilderTab()
    {
        var page = new TabPage("Конструктор запросов") { BackColor = UiTheme.PageBg, Padding = new Padding(10) };

        var topConfig = new Panel { Dock = DockStyle.Top, Height = 225, BackColor = Color.White, Padding = new Padding(10) };

        var leftColBox = new Panel { Dock = DockStyle.Left, Width = 290, Padding = new Padding(0, 0, 10, 0) };
        var tblRow = new Panel { Dock = DockStyle.Top, Height = 32 };
        tblRow.Controls.Add(new Label { Text = "Таблица:", Left = 0, Top = 6, AutoSize = true });
        _cmbBuilderTable.SetBounds(72, 2, 200, 26);
        _cmbBuilderTable.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderTable.SelectedIndexChanged += async (_, _) => await OnBuilderTableChangedAsync();
        tblRow.Controls.Add(_cmbBuilderTable);

        var lblCols = new Label { Text = "Выберите столбцы (пусто = все):", Dock = DockStyle.Top, Height = 20 };
        _chkBuilderCols.Dock = DockStyle.Fill;
        _chkBuilderCols.CheckOnClick = true;
        _chkBuilderCols.ItemCheck += (_, _) => BeginInvoke(UpdateBuilderPreview);

        leftColBox.Controls.Add(_chkBuilderCols);
        leftColBox.Controls.Add(lblCols);
        leftColBox.Controls.Add(tblRow);

        var rightParams = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 4,
            Padding = new Padding(6)
        };
        rightParams.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        rightParams.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        rightParams.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        rightParams.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        rightParams.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightParams.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightParams.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightParams.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _cmbBuilderWhereCol.Dock = DockStyle.Fill;
        _cmbBuilderWhereCol.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderWhereCol.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _cmbBuilderWhereOp.Dock = DockStyle.Fill;
        _cmbBuilderWhereOp.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderWhereOp.Items.AddRange(new object[]
        {
            "(без фильтра)", "=", "<>", ">", "<", ">=", "<=", "ILIKE (подстрока)", "ILIKE (начинается с)", "IS NULL", "IS NOT NULL"
        });
        _cmbBuilderWhereOp.SelectedIndex = 0;
        _cmbBuilderWhereOp.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _txtBuilderWhereVal.Dock = DockStyle.Fill;
        _txtBuilderWhereVal.PlaceholderText = "Значение фильтра...";
        _txtBuilderWhereVal.TextChanged += (_, _) => UpdateBuilderPreview();

        _cmbBuilderOrderCol.Dock = DockStyle.Fill;
        _cmbBuilderOrderCol.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderOrderCol.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _cmbBuilderOrderDir.Dock = DockStyle.Fill;
        _cmbBuilderOrderDir.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderOrderDir.Items.AddRange(new object[] { "ASC", "DESC" });
        _cmbBuilderOrderDir.SelectedIndex = 0;
        _cmbBuilderOrderDir.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _numBuilderLimit.Minimum = 1;
        _numBuilderLimit.Maximum = 100000;
        _numBuilderLimit.Value = 200;
        _numBuilderLimit.Width = 100;
        _numBuilderLimit.ValueChanged += (_, _) => UpdateBuilderPreview();

        rightParams.Controls.Add(new Label { Text = "Условие WHERE:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        rightParams.Controls.Add(_cmbBuilderWhereCol, 1, 0);
        rightParams.Controls.Add(_cmbBuilderWhereOp, 2, 0);
        rightParams.Controls.Add(_txtBuilderWhereVal, 3, 0);

        rightParams.Controls.Add(new Label { Text = "Сортировка:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        rightParams.Controls.Add(_cmbBuilderOrderCol, 1, 1);
        rightParams.Controls.Add(_cmbBuilderOrderDir, 2, 1);

        rightParams.Controls.Add(new Label { Text = "Лимит строк:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        rightParams.Controls.Add(_numBuilderLimit, 1, 2);

        _txtBuilderSqlPreview.Dock = DockStyle.Fill;
        _txtBuilderSqlPreview.Multiline = true;
        _txtBuilderSqlPreview.ReadOnly = true;
        _txtBuilderSqlPreview.Font = UiTheme.MonoFont;
        _txtBuilderSqlPreview.ScrollBars = ScrollBars.Vertical;
        _txtBuilderSqlPreview.BackColor = Color.FromArgb(248, 250, 252);
        rightParams.Controls.Add(_txtBuilderSqlPreview, 0, 3);
        rightParams.SetColumnSpan(_txtBuilderSqlPreview, 4);

        topConfig.Controls.Add(rightParams);
        topConfig.Controls.Add(leftColBox);

        var actionBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(0, 4, 0, 0) };
        var btnRunBuilder = UiTheme.CreateButton("▶ Выполнить запрос", UiTheme.SuccessBtn, 175, 34);
        var btnSaveBuilder = UiTheme.CreateButton("Сохранить в запросы", UiTheme.PrimaryBtn, 185, 34);
        var btnExportBuilder = UiTheme.CreateButton("Экспорт в Excel (.xlsx)", UiTheme.SuccessBtn, 190, 34);

        btnRunBuilder.Click += async (_, _) => await RunBuilderQueryAsync();
        btnSaveBuilder.Click += (_, _) => SaveCustomOrBuilderQuery(_txtBuilderSqlPreview.Text, "Запрос из конструктора");
        btnExportBuilder.Click += (_, _) => ExportDataTableDialog(_lastBuilderResult, "builder_result.xlsx");

        actionBar.Controls.Add(btnRunBuilder);
        actionBar.Controls.Add(btnSaveBuilder);
        actionBar.Controls.Add(btnExportBuilder);

        UiTheme.StyleGrid(_gridBuilderResult);
        _gridBuilderResult.Dock = DockStyle.Fill;

        page.Controls.Add(_gridBuilderResult);
        page.Controls.Add(actionBar);
        page.Controls.Add(topConfig);
        return page;
    }

    private TabPage BuildCustomSqlTab()
    {
        var page = new TabPage("Новый SQL-запрос / Транзакции") { BackColor = UiTheme.PageBg, Padding = new Padding(10) };

        var infoLbl = new Label
        {
            Text = "Вкладка предназначена для создания новых пользовательских SQL-запросов и транзакций (запросы ЛР №5 и №6 доступны без ввода кода на вкладке «Запросы ЛР №5 и №6»).",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = UiTheme.TextMuted
        };

        var editorPanel = new Panel { Dock = DockStyle.Top, Height = 190, BackColor = Color.White, Padding = new Padding(8) };
        _txtCustomSql.Dock = DockStyle.Fill;
        _txtCustomSql.Multiline = true;
        _txtCustomSql.Font = UiTheme.MonoFont;
        _txtCustomSql.ScrollBars = ScrollBars.Both;
        _txtCustomSql.AcceptsTab = true;
        _txtCustomSql.Text = "-- Введите новый SQL-запрос или транзакцию\nSELECT * FROM dormitory.students LIMIT 20;";
        editorPanel.Controls.Add(_txtCustomSql);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(0, 4, 0, 0) };
        var btnExec = UiTheme.CreateButton("▶ Выполнить SQL", UiTheme.SuccessBtn, 155, 34);
        var btnSaveToRepo = UiTheme.CreateButton("Сохранить в приложение", UiTheme.PrimaryBtn, 195, 34);
        var btnSaveSqlFile = UiTheme.CreateButton("Сохранить в .sql", UiTheme.NeutralBtn, 145, 34);
        var btnExportCustom = UiTheme.CreateButton("Экспорт в Excel (.xlsx)", UiTheme.SuccessBtn, 190, 34);

        _chkCustomUseTx.Text = "Выполнить в транзакции (автооткат при ошибке)";
        _chkCustomUseTx.Checked = true;
        _chkCustomUseTx.AutoSize = true;
        _chkCustomUseTx.Margin = new Padding(10, 10, 0, 0);

        btnExec.Click += async (_, _) => await RunCustomSqlAsync();
        btnSaveToRepo.Click += (_, _) => SaveCustomOrBuilderQuery(_txtCustomSql.Text, "Пользовательский SQL-запрос");
        btnSaveSqlFile.Click += (_, _) => SaveTextToSqlFile(_txtCustomSql.Text);
        btnExportCustom.Click += (_, _) => ExportDataTableDialog(_lastCustomResult, "custom_query_result.xlsx");

        bar.Controls.Add(btnExec);
        bar.Controls.Add(btnSaveToRepo);
        bar.Controls.Add(btnSaveSqlFile);
        bar.Controls.Add(btnExportCustom);
        bar.Controls.Add(_chkCustomUseTx);

        _lblCustomMeta.Dock = DockStyle.Top;
        _lblCustomMeta.Height = 24;
        _lblCustomMeta.ForeColor = UiTheme.TextMain;

        UiTheme.StyleGrid(_gridCustomResult);
        _gridCustomResult.Dock = DockStyle.Fill;

        page.Controls.Add(_gridCustomResult);
        page.Controls.Add(_lblCustomMeta);
        page.Controls.Add(bar);
        page.Controls.Add(editorPanel);
        page.Controls.Add(infoLbl);
        return page;
    }

    private TabPage BuildBackupTab()
    {
        var page = new TabPage("Резервное копирование и восстановление") { BackColor = UiTheme.PageBg, Padding = new Padding(10) };

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 370
        };

        var topCols = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        topCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        topCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        // Left: pg_dump / pg_restore
        var pgGroup = new GroupBox
        {
            Text = "PostgreSQL pg_dump / pg_restore (.backup / .sql)",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10)
        };

        var pgStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        var pgBtnCreateRow = new FlowLayoutPanel { Width = 540, Height = 42 };
        var btnPgBackup = UiTheme.CreateButton("Создать .backup (pg_dump)", UiTheme.SuccessBtn, 225, 34);
        var btnPgSqlBackup = UiTheme.CreateButton("Создать .sql дамп", UiTheme.PrimaryBtn, 175, 34);
        btnPgBackup.Click += async (_, _) => await CreatePgDumpAsync(plainSql: false);
        btnPgSqlBackup.Click += async (_, _) => await CreatePgDumpAsync(plainSql: true);
        pgBtnCreateRow.Controls.Add(btnPgBackup);
        pgBtnCreateRow.Controls.Add(btnPgSqlBackup);

        var pgFileRow = new Panel { Width = 540, Height = 36 };
        _txtPgBackupPath.SetBounds(0, 4, 420, 26);
        _txtPgBackupPath.PlaceholderText = "Выберите файл .backup или .sql для восстановления...";
        var btnPickPg = new Button { Text = "Выбрать...", Left = 428, Top = 3, Width = 100, Height = 28 };
        btnPickPg.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "PostgreSQL Backup (*.backup;*.dump;*.sql)|*.backup;*.dump;*.sql|Все файлы (*.*)|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                _txtPgBackupPath.Text = ofd.FileName;
        };
        pgFileRow.Controls.Add(_txtPgBackupPath);
        pgFileRow.Controls.Add(btnPickPg);

        var pgTableRow = new Panel { Width = 540, Height = 36 };
        pgTableRow.Controls.Add(new Label { Text = "Таблица (или введите имя удалённой):", Left = 0, Top = 8, AutoSize = true });
        _cmbPgRestoreTable.SetBounds(260, 4, 268, 26);
        _cmbPgRestoreTable.DropDownStyle = ComboBoxStyle.DropDown;
        pgTableRow.Controls.Add(_cmbPgRestoreTable);

        var pgRestoreRow = new FlowLayoutPanel { Width = 540, Height = 84 };
        var btnRestoreFullPg = UiTheme.CreateButton("Восстановить всю БД", UiTheme.DangerBtn, 195, 34);
        var btnRestoreTablePg = UiTheme.CreateButton("Восстановить таблицу", UiTheme.PrimaryBtn, 195, 34);
        var btnRestoreRowsPg = UiTheme.CreateButton("Восстановить строки (-a)", UiTheme.NeutralBtn, 200, 34);
        btnRestoreFullPg.Click += async (_, _) => await RestorePgFullAsync();
        btnRestoreTablePg.Click += async (_, _) => await RestorePgTableAsync(dataOnly: false);
        btnRestoreRowsPg.Click += async (_, _) => await RestorePgTableAsync(dataOnly: true);
        pgRestoreRow.Controls.Add(btnRestoreFullPg);
        pgRestoreRow.Controls.Add(btnRestoreTablePg);
        pgRestoreRow.Controls.Add(btnRestoreRowsPg);

        pgStack.Controls.Add(pgBtnCreateRow);
        pgStack.Controls.Add(pgFileRow);
        pgStack.Controls.Add(pgTableRow);
        pgStack.Controls.Add(pgRestoreRow);
        pgGroup.Controls.Add(pgStack);

        // Right: Built-in JSON Snapshot Backup
        var snapGroup = new GroupBox
        {
            Text = "Встроенный снимок БД (.json) — восстановление таблиц, строк и всей БД",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10)
        };

        var snapTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 76 };
        var btnSnapCreate = UiTheme.CreateButton("Создать снимок (.json)", UiTheme.SuccessBtn, 190, 32);
        var btnSnapLoad = UiTheme.CreateButton("Открыть снимок...", UiTheme.PrimaryBtn, 165, 32);
        _txtSnapshotPath.Width = 530;
        _txtSnapshotPath.ReadOnly = true;
        _txtSnapshotPath.PlaceholderText = "Файл снимка не выбран";

        btnSnapCreate.Click += async (_, _) => await CreateJsonSnapshotAsync();
        btnSnapLoad.Click += (_, _) => LoadJsonSnapshot();

        snapTop.Controls.Add(btnSnapCreate);
        snapTop.Controls.Add(btnSnapLoad);
        snapTop.Controls.Add(_txtSnapshotPath);

        UiTheme.StyleGrid(_gridSnapshotTables);
        _gridSnapshotTables.Dock = DockStyle.Fill;
        _gridSnapshotTables.Columns.Add("Table", "Таблица в снимке");
        _gridSnapshotTables.Columns.Add("Cols", "Столбцов");
        _gridSnapshotTables.Columns.Add("Rows", "Строк");

        var snapActions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 82 };
        var btnSnapRestoreTable = UiTheme.CreateButton("Восстановить таблицу", UiTheme.PrimaryBtn, 185, 32);
        var btnSnapRestoreRows = UiTheme.CreateButton("Восстановить строки...", UiTheme.SuccessBtn, 185, 32);
        var btnSnapRestoreAll = UiTheme.CreateButton("Восстановить всю БД", UiTheme.DangerBtn, 180, 32);

        btnSnapRestoreTable.Click += async (_, _) => await RestoreSnapshotTableAsync();
        btnSnapRestoreRows.Click += async (_, _) => await RestoreSnapshotRowsAsync();
        btnSnapRestoreAll.Click += async (_, _) => await RestoreSnapshotAllAsync();

        snapActions.Controls.Add(btnSnapRestoreTable);
        snapActions.Controls.Add(btnSnapRestoreRows);
        snapActions.Controls.Add(btnSnapRestoreAll);

        snapGroup.Controls.Add(_gridSnapshotTables);
        snapGroup.Controls.Add(snapActions);
        snapGroup.Controls.Add(snapTop);

        topCols.Controls.Add(pgGroup, 0, 0);
        topCols.Controls.Add(snapGroup, 1, 0);
        split.Panel1.Controls.Add(topCols);

        // Bottom: Log box
        var logGroup = new GroupBox
        {
            Text = "Журнал операций резервного копирования и восстановления",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8)
        };
        _txtBackupLog.Dock = DockStyle.Fill;
        _txtBackupLog.Multiline = true;
        _txtBackupLog.ReadOnly = true;
        _txtBackupLog.Font = UiTheme.MonoFont;
        _txtBackupLog.ScrollBars = ScrollBars.Vertical;
        logGroup.Controls.Add(_txtBackupLog);
        split.Panel2.Controls.Add(logGroup);

        page.Controls.Add(split);
        return page;
    }

    private async Task OnInitialShownAsync()
    {
        await ShowConnectionDialogAsync();
    }

    private async Task ShowConnectionDialogAsync()
    {
        using var dlg = new ConnectionDialog(_db.Settings);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            if (!_isConnected)
                SetStatus("Подключение не выполнено. Нажмите «Подключение к БД...» в верхнем правом углу.");
            return;
        }

        _db.UpdateSettings(dlg.ResultSettings);
        _isConnected = true;
        UpdateConnectionBanner();
        await LoadSchemasComboAsync();
        await ReloadSchemaObjectsAsync();
    }

    private void UpdateConnectionBanner()
    {
        _lblConnInfo.Text =
            $"Сервер: {_db.Settings.Host}:{_db.Settings.Port}  |  БД: {_db.Settings.Database}  |  Схема: {_db.Settings.Schema}  |  Пользователь: {_db.Settings.Username}";
    }

    private async Task LoadSchemasComboAsync()
    {
        try
        {
            _suppressSchemaChange = true;
            var schemas = await _db.GetSchemasAsync();
            _cmbSchema.Items.Clear();
            foreach (var s in schemas)
                _cmbSchema.Items.Add(s);

            if (!schemas.Contains(_db.Settings.Schema, StringComparer.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(_db.Settings.Schema))
            {
                _cmbSchema.Items.Add(_db.Settings.Schema);
            }

            var idx = _cmbSchema.FindStringExact(_db.Settings.Schema);
            if (idx >= 0)
                _cmbSchema.SelectedIndex = idx;
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка чтения схем", ex);
        }
        finally
        {
            _suppressSchemaChange = false;
        }
    }

    private async Task ReloadSchemaObjectsAsync()
    {
        if (!_isConnected)
            return;

        try
        {
            var tables = await _db.GetTablesAsync(_db.Settings.Schema);

            var prevDataTable = _cmbDataTable.SelectedItem?.ToString();
            _cmbDataTable.Items.Clear();
            _lstStructTables.Items.Clear();
            _cmbBuilderTable.Items.Clear();
            _cmbPgRestoreTable.Items.Clear();

            foreach (var t in tables)
            {
                _cmbDataTable.Items.Add(t);
                _lstStructTables.Items.Add(t);
                _cmbBuilderTable.Items.Add(t);
                _cmbPgRestoreTable.Items.Add(t);
            }

            if (tables.Count > 0)
            {
                int dataIdx = prevDataTable is not null ? _cmbDataTable.FindStringExact(prevDataTable) : -1;
                _cmbDataTable.SelectedIndex = dataIdx >= 0 ? dataIdx : 0;
                _lstStructTables.SelectedIndex = 0;
                _cmbBuilderTable.SelectedIndex = 0;
                _cmbPgRestoreTable.SelectedIndex = 0;
            }
            else
            {
                _gridData.DataSource = null;
                _gridStructCols.Rows.Clear();
                SetStatus($"В схеме «{_db.Settings.Schema}» таблицы не найдены.");
            }
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка загрузки таблиц", ex);
        }
    }

    // ==================== TAB 1: TABLE DATA ====================

    private async Task LoadSelectedTableDataAsync()
    {
        if (!_isConnected || _cmbDataTable.SelectedItem is null)
            return;

        var table = _cmbDataTable.SelectedItem.ToString()!;
        try
        {
            Cursor = Cursors.WaitCursor;
            var prevFilterCol = _cmbFilterCol.SelectedItem?.ToString();
            _currentTableColumns = await _db.GetColumnsAsync(_db.Settings.Schema, table);

            _cmbFilterCol.Items.Clear();
            foreach (var col in _currentTableColumns)
                _cmbFilterCol.Items.Add(col.Name);

            if (_cmbFilterCol.Items.Count > 0)
            {
                int idx = prevFilterCol is not null ? _cmbFilterCol.FindStringExact(prevFilterCol) : -1;
                _cmbFilterCol.SelectedIndex = idx >= 0 ? idx : 0;
            }

            var filterCol = _cmbFilterCol.SelectedItem?.ToString();
            var filterOp = _cmbFilterOp.SelectedItem?.ToString();
            var filterVal = _txtFilterVal.Text;

            _currentTableData = await _db.LoadTableDataAsync(
                _db.Settings.Schema,
                table,
                _currentTableColumns,
                filterCol,
                filterOp,
                filterVal);

            _gridData.DataSource = _currentTableData;
            SetStatus($"Таблица {table}: загружено строк {_currentTableData.Rows.Count}.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"Ошибка загрузки таблицы {table}", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task OnAddRowAsync()
    {
        if (!_isConnected || _cmbDataTable.SelectedItem is null)
            return;

        var table = _cmbDataTable.SelectedItem.ToString()!;
        using var dlg = new RecordEditDialog(table, _currentTableColumns);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _db.InsertRowAsync(_db.Settings.Schema, table, _currentTableColumns, dlg.CollectedValues);
            await LoadSelectedTableDataAsync();
            SetStatus($"В таблицу «{table}» добавлена новая запись.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка добавления записи", ex);
        }
    }

    private async Task OnEditRowAsync()
    {
        if (!_isConnected || _cmbDataTable.SelectedItem is null || _gridData.CurrentRow is null)
            return;

        var pkCols = _currentTableColumns.Where(c => c.IsPrimaryKey).ToList();
        if (pkCols.Count == 0)
        {
            MessageBox.Show(this, "Таблица не имеет первичного ключа (PRIMARY KEY). Редактирование строки невозможно.",
                "Редактирование", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var table = _cmbDataTable.SelectedItem.ToString()!;
        var rowView = _gridData.CurrentRow.DataBoundItem as DataRowView;
        if (rowView is null)
            return;

        var initial = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var pkValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var col in _currentTableColumns)
        {
            var val = rowView.Row[col.Name];
            initial[col.Name] = val == DBNull.Value ? null : val;
            if (col.IsPrimaryKey)
                pkValues[col.Name] = val == DBNull.Value ? null : val;
        }

        using var dlg = new RecordEditDialog(table, _currentTableColumns, initial);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _db.UpdateRowAsync(_db.Settings.Schema, table, dlg.CollectedValues, pkValues);
            await LoadSelectedTableDataAsync();
            SetStatus($"Запись в таблице «{table}» обновлена.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка обновления записи", ex);
        }
    }

    private async Task OnDeleteRowsAsync()
    {
        if (!_isConnected || _cmbDataTable.SelectedItem is null || _gridData.SelectedRows.Count == 0)
            return;

        var pkCols = _currentTableColumns.Where(c => c.IsPrimaryKey).ToList();
        if (pkCols.Count == 0)
        {
            MessageBox.Show(this, "Таблица не имеет первичного ключа (PRIMARY KEY). Удаление строк невозможно.",
                "Удаление", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var table = _cmbDataTable.SelectedItem.ToString()!;
        int count = _gridData.SelectedRows.Count;
        var confirm = MessageBox.Show(
            this,
            $"Удалить выбранные записи ({count} шт.) из таблицы «{table}»?",
            "Подтверждение удаления",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        var pkRows = new List<Dictionary<string, object?>>();
        foreach (DataGridViewRow gridRow in _gridData.SelectedRows)
        {
            if (gridRow.DataBoundItem is not DataRowView rv)
                continue;

            var pkDict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var pk in pkCols)
            {
                var v = rv.Row[pk.Name];
                pkDict[pk.Name] = v == DBNull.Value ? null : v;
            }
            pkRows.Add(pkDict);
        }

        try
        {
            int deleted = await _db.DeleteRowsAsync(_db.Settings.Schema, table, pkRows);
            await LoadSelectedTableDataAsync();
            SetStatus($"Удалено записей: {deleted}.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка удаления записей", ex);
        }
    }

    private void ExportCurrentTable()
    {
        if (_currentTableData is null || _cmbDataTable.SelectedItem is null)
        {
            MessageBox.Show(this, "Сначала выберите таблицу и загрузите данные.", "Экспорт",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var table = _cmbDataTable.SelectedItem.ToString()!;
        ExportDataTableDialog(_currentTableData, $"{table}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx", table);
    }

    private async Task ExportEntireDatabaseAsync()
    {
        if (!_isConnected)
            return;

        using var sfd = new SaveFileDialog
        {
            FileName = $"{_db.Settings.Database}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
            Filter = "Excel (*.xlsx)|*.xlsx"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            var tables = await _db.GetTablesAsync(_db.Settings.Schema);
            var dict = new Dictionary<string, DataTable>();
            foreach (var t in tables)
            {
                var cols = await _db.GetColumnsAsync(_db.Settings.Schema, t);
                dict[t] = await _db.LoadTableDataAsync(_db.Settings.Schema, t, cols, limit: 0);
            }

            ExcelExportService.ExportDatabase(dict, sfd.FileName);
            SetStatus($"Вся база экспортирована в {sfd.FileName}");
            MessageBox.Show(this, $"База данных успешно экспортирована:\n{sfd.FileName}", "Экспорт в Excel",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка экспорта БД", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    // ==================== TAB 2: DB STRUCTURE ====================

    private async Task LoadStructColumnsAsync()
    {
        if (!_isConnected || _lstStructTables.SelectedItem is null)
            return;

        var table = _lstStructTables.SelectedItem.ToString()!;
        try
        {
            _selectedStructColumns = await _db.GetColumnsAsync(_db.Settings.Schema, table);
            _gridStructCols.Rows.Clear();
            foreach (var c in _selectedStructColumns)
            {
                _gridStructCols.Rows.Add(
                    c.Name,
                    c.FullSqlType,
                    c.IsNullable ? "YES" : "NO",
                    c.ColumnDefault ?? "",
                    c.IsPrimaryKey ? "PK" : "",
                    c.IsForeignKey ? $"{c.ForeignTable}({c.ForeignColumn})" : "",
                    c.IsAutoGenerated ? "Да" : "");
            }
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка загрузки структуры таблицы", ex);
        }
    }

    private async Task OnCreateTableAsync()
    {
        if (!_isConnected)
            return;

        var existing = await _db.GetTablesAsync(_db.Settings.Schema);
        using var dlg = new CreateTableDialog(existing);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _db.CreateTableAsync(_db.Settings.Schema, dlg.TableName, dlg.Columns);
            await ReloadSchemaObjectsAsync();
            SetStatus($"Создана новая таблица «{dlg.TableName}».");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка создания таблицы", ex);
        }
    }

    private async Task OnDropTableAsync()
    {
        if (!_isConnected || _lstStructTables.SelectedItem is null)
            return;

        var table = _lstStructTables.SelectedItem.ToString()!;
        var confirm = MessageBox.Show(
            this,
            $"Вы действительно хотите удалить таблицу «{table}»? Перед удалением рекомендуется создать резервную копию.",
            "Удаление таблицы",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _db.DropTableAsync(_db.Settings.Schema, table, _chkDropTableCascade.Checked);
            await ReloadSchemaObjectsAsync();
            SetStatus($"Таблица «{table}» удалена.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка удаления таблицы", ex);
        }
    }

    private async Task OnAddColumnAsync()
    {
        if (!_isConnected || _lstStructTables.SelectedItem is null)
            return;

        var table = _lstStructTables.SelectedItem.ToString()!;
        using var dlg = new ColumnEditDialog(table);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _db.AddColumnAsync(_db.Settings.Schema, table, dlg.ToNewColumnDefinition());
            await LoadStructColumnsAsync();
            await LoadSelectedTableDataAsync();
            SetStatus($"В таблицу «{table}» добавлено поле «{dlg.ColumnName}».");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка добавления поля", ex);
        }
    }

    private async Task OnEditColumnAsync()
    {
        if (!_isConnected || _lstStructTables.SelectedItem is null || _gridStructCols.CurrentRow is null)
            return;

        int idx = _gridStructCols.CurrentRow.Index;
        if (idx < 0 || idx >= _selectedStructColumns.Count)
            return;

        var table = _lstStructTables.SelectedItem.ToString()!;
        var col = _selectedStructColumns[idx];
        using var dlg = new ColumnEditDialog(table, col);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _db.AlterColumnAsync(
                _db.Settings.Schema,
                table,
                col,
                dlg.ColumnName,
                dlg.SqlType,
                !dlg.IsNotNull,
                dlg.DefaultExpression ?? string.Empty);

            await LoadStructColumnsAsync();
            await LoadSelectedTableDataAsync();
            SetStatus($"Поле «{col.Name}» обновлено.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка изменения поля", ex);
        }
    }

    private async Task OnDropColumnAsync()
    {
        if (!_isConnected || _lstStructTables.SelectedItem is null || _gridStructCols.CurrentRow is null)
            return;

        int idx = _gridStructCols.CurrentRow.Index;
        if (idx < 0 || idx >= _selectedStructColumns.Count)
            return;

        var table = _lstStructTables.SelectedItem.ToString()!;
        var col = _selectedStructColumns[idx];
        var confirm = MessageBox.Show(
            this,
            $"Удалить поле «{col.Name}» из таблицы «{table}»?",
            "Удаление столбца",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _db.DropColumnAsync(_db.Settings.Schema, table, col.Name, _chkDropColCascade.Checked);
            await LoadStructColumnsAsync();
            await LoadSelectedTableDataAsync();
            SetStatus($"Поле «{col.Name}» удалено.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка удаления поля", ex);
        }
    }

    // ==================== TAB 3: PREBUILT LAB 5 & LAB 6 QUERIES ====================

    private void LoadQueriesList()
    {
        _allQueries = _queryRepo.LoadAll();
        FilterPrebuiltQueries();
    }

    private void FilterPrebuiltQueries()
    {
        var selectedCat = _cmbQueryCategory.SelectedItem?.ToString() ?? "Все запросы";
        _filteredQueries = selectedCat == "Все запросы"
            ? _allQueries.ToList()
            : _allQueries.Where(q => q.Category.Equals(selectedCat, StringComparison.OrdinalIgnoreCase)).ToList();

        _lstQueries.Items.Clear();
        foreach (var q in _filteredQueries)
            _lstQueries.Items.Add(q.DisplayName);

        if (_filteredQueries.Count > 0)
            _lstQueries.SelectedIndex = 0;
        else
        {
            _txtQueryDesc.Clear();
            _txtQuerySqlReadOnly.Clear();
            _btnDeleteUserQuery.Enabled = false;
        }
    }

    private SavedQuery? GetSelectedPrebuiltQuery()
    {
        int idx = _lstQueries.SelectedIndex;
        if (idx < 0 || idx >= _filteredQueries.Count)
            return null;
        return _filteredQueries[idx];
    }

    private void ShowSelectedPrebuiltQueryDetails()
    {
        var q = GetSelectedPrebuiltQuery();
        if (q is null)
            return;

        _txtQueryDesc.Text = q.Description;
        _txtQuerySqlReadOnly.Text = q.Sql;
        _btnDeleteUserQuery.Enabled = !q.IsBuiltIn;
    }

    private async Task RunSelectedPrebuiltQueryAsync()
    {
        if (!_isConnected)
        {
            MessageBox.Show(this, "Сначала подключитесь к базе данных.", "Запросы",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var q = GetSelectedPrebuiltQuery();
        if (q is null)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            var sql = await _db.ResolveSqlForActiveSchemaAsync(q.Sql);
            var res = await _db.ExecuteQueryAsync(sql, useTransaction: true);
            _lastQueryResult = res.Table;
            _gridQueryResult.DataSource = res.Table;
            int rows = res.Table?.Rows.Count ?? 0;
            SetStatus($"Выполнен запрос «{q.Title}»: строк {rows}, время {res.Elapsed.TotalMilliseconds:F0} мс.");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка выполнения запроса", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void SaveSelectedQueryToFile(bool asJson)
    {
        var q = GetSelectedPrebuiltQuery();
        if (q is null)
            return;

        using var sfd = new SaveFileDialog
        {
            FileName = asJson ? $"{q.Id}.json" : $"{q.Id}.sql",
            Filter = asJson ? "JSON (*.json)|*.json" : "SQL (*.sql)|*.sql"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        if (asJson)
            _queryRepo.ExportQueryToJson(q, sfd.FileName);
        else
            _queryRepo.ExportQueryToSql(q, sfd.FileName);

        SetStatus($"Запрос сохранён: {sfd.FileName}");
        MessageBox.Show(this, $"Запрос сохранён в файл:\n{sfd.FileName}", "Сохранение запроса",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void DeleteSelectedUserQuery()
    {
        var q = GetSelectedPrebuiltQuery();
        if (q is null || q.IsBuiltIn)
            return;

        if (MessageBox.Show(this, $"Удалить сохранённый запрос «{q.Title}»?", "Удаление запроса",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _queryRepo.DeleteUserQuery(q.Id);
        LoadQueriesList();
        SetStatus("Пользовательский запрос удалён.");
    }

    // ==================== TAB 4: VISUAL QUERY BUILDER ====================

    private async Task OnBuilderTableChangedAsync()
    {
        if (!_isConnected || _cmbBuilderTable.SelectedItem is null)
            return;

        var table = _cmbBuilderTable.SelectedItem.ToString()!;
        try
        {
            _builderColumns = await _db.GetColumnsAsync(_db.Settings.Schema, table);
            _chkBuilderCols.Items.Clear();
            _cmbBuilderWhereCol.Items.Clear();
            _cmbBuilderOrderCol.Items.Clear();
            _cmbBuilderOrderCol.Items.Add("(без сортировки)");

            foreach (var c in _builderColumns)
            {
                _chkBuilderCols.Items.Add(c.Name, false);
                _cmbBuilderWhereCol.Items.Add(c.Name);
                _cmbBuilderOrderCol.Items.Add(c.Name);
            }

            if (_cmbBuilderWhereCol.Items.Count > 0)
                _cmbBuilderWhereCol.SelectedIndex = 0;
            _cmbBuilderOrderCol.SelectedIndex = 0;

            UpdateBuilderPreview();
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка конструктора запросов", ex);
        }
    }

    private (string Sql, Dictionary<string, object?> Parameters) BuildVisualQuery(bool inlineValuesForPreview)
    {
        if (_cmbBuilderTable.SelectedItem is null)
            return (string.Empty, new Dictionary<string, object?>());

        var table = _cmbBuilderTable.SelectedItem.ToString()!;
        var checkedCols = _chkBuilderCols.CheckedItems.Cast<string>().ToList();
        var selectCols = checkedCols.Count > 0
            ? string.Join(", ", checkedCols.Select(DatabaseService.QuoteIdent))
            : "*";

        var sb = new StringBuilder();
        sb.Append($"SELECT {selectCols}\nFROM {DatabaseService.QualifiedName(_db.Settings.Schema, table)}");

        var parameters = new Dictionary<string, object?>();
        var whereCol = _cmbBuilderWhereCol.SelectedItem?.ToString();
        var whereOp = _cmbBuilderWhereOp.SelectedItem?.ToString() ?? "(без фильтра)";
        var whereVal = _txtBuilderWhereVal.Text;

        if (!string.IsNullOrWhiteSpace(whereCol) && whereOp != "(без фильтра)")
        {
            var qCol = DatabaseService.QuoteIdent(whereCol);
            if (whereOp is "IS NULL" or "IS NOT NULL")
            {
                sb.Append($"\nWHERE {qCol} {whereOp}");
            }
            else if (whereOp == "ILIKE (подстрока)")
            {
                var pattern = $"%{whereVal}%";
                if (inlineValuesForPreview)
                    sb.Append($"\nWHERE CAST({qCol} AS TEXT) ILIKE '{pattern.Replace("'", "''")}'");
                else
                {
                    sb.Append($"\nWHERE CAST({qCol} AS TEXT) ILIKE @p0");
                    parameters["p0"] = pattern;
                }
            }
            else if (whereOp == "ILIKE (начинается с)")
            {
                var pattern = $"{whereVal}%";
                if (inlineValuesForPreview)
                    sb.Append($"\nWHERE CAST({qCol} AS TEXT) ILIKE '{pattern.Replace("'", "''")}'");
                else
                {
                    sb.Append($"\nWHERE CAST({qCol} AS TEXT) ILIKE @p0");
                    parameters["p0"] = pattern;
                }
            }
            else
            {
                var meta = _builderColumns.FirstOrDefault(c => c.Name == whereCol);
                object? typedVal = whereVal;
                if (meta is not null && !inlineValuesForPreview)
                    typedVal = DatabaseService.ConvertInputToClrValue(whereVal, meta);

                if (inlineValuesForPreview)
                    sb.Append($"\nWHERE {qCol} {whereOp} '{whereVal.Replace("'", "''")}'");
                else
                {
                    sb.Append($"\nWHERE {qCol} {whereOp} @p0");
                    parameters["p0"] = typedVal;
                }
            }
        }

        if (_cmbBuilderOrderCol.SelectedIndex > 0 && _cmbBuilderOrderCol.SelectedItem is not null)
        {
            var orderCol = _cmbBuilderOrderCol.SelectedItem.ToString()!;
            var dir = _cmbBuilderOrderDir.SelectedItem?.ToString() ?? "ASC";
            sb.Append($"\nORDER BY {DatabaseService.QuoteIdent(orderCol)} {dir}");
        }

        sb.Append($"\nLIMIT {(int)_numBuilderLimit.Value};");
        return (sb.ToString(), parameters);
    }

    private void UpdateBuilderPreview()
    {
        var (sql, _) = BuildVisualQuery(inlineValuesForPreview: true);
        _txtBuilderSqlPreview.Text = sql;
    }

    private async Task RunBuilderQueryAsync()
    {
        if (!_isConnected)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            var (sql, parameters) = BuildVisualQuery(inlineValuesForPreview: false);
            if (string.IsNullOrWhiteSpace(sql))
                return;

            var res = await _db.ExecuteQueryAsync(sql, parameters, useTransaction: true);
            _lastBuilderResult = res.Table;
            _gridBuilderResult.DataSource = res.Table;
            SetStatus($"Конструктор: получено строк {res.Table?.Rows.Count ?? 0} ({res.Elapsed.TotalMilliseconds:F0} мс).");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка выполнения запроса конструктора", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    // ==================== TAB 5: CUSTOM SQL / TRANSACTIONS ====================

    private async Task RunCustomSqlAsync()
    {
        if (!_isConnected)
            return;

        var sql = _txtCustomSql.Text.Trim();
        if (string.IsNullOrWhiteSpace(sql))
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            var res = await _db.ExecuteQueryAsync(sql, useTransaction: _chkCustomUseTx.Checked);
            _lastCustomResult = res.Table;
            _gridCustomResult.DataSource = res.Table;

            if (res.Table is not null)
            {
                _lblCustomMeta.Text = $"Выполнено за {res.Elapsed.TotalMilliseconds:F0} мс. Получено строк: {res.Table.Rows.Count}.";
            }
            else
            {
                _lblCustomMeta.Text = $"Команда выполнена за {res.Elapsed.TotalMilliseconds:F0} мс. Затронуто строк: {res.RecordsAffected}.";
                await ReloadSchemaObjectsAsync();
            }

            SetStatus(_lblCustomMeta.Text);
        }
        catch (Exception ex)
        {
            _lblCustomMeta.Text = "Ошибка (транзакция отменена): " + ex.Message;
            UiTheme.ShowError(this, "Ошибка выполнения SQL", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void SaveCustomOrBuilderQuery(string sqlText, string defaultTitle)
    {
        var sql = sqlText.Trim();
        if (string.IsNullOrWhiteSpace(sql))
        {
            MessageBox.Show(this, "Текст SQL-запроса пустой.", "Сохранение запроса",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new SaveQueryDialog(defaultTitle);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        _queryRepo.AddUserQuery(dlg.QueryTitle, dlg.QueryDescription, sql, dlg.QueryCategory);
        LoadQueriesList();
        SetStatus($"Запрос «{dlg.QueryTitle}» сохранён в queries.json.");
        MessageBox.Show(this, "Запрос сохранён и доступен на вкладке «Запросы ЛР №5 и №6» (в разделе «Пользовательские запросы»).",
            "Сохранено", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SaveTextToSqlFile(string sqlText)
    {
        if (string.IsNullOrWhiteSpace(sqlText))
            return;

        using var sfd = new SaveFileDialog
        {
            FileName = "custom_query.sql",
            Filter = "SQL (*.sql)|*.sql|Все файлы (*.*)|*.*"
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllText(sfd.FileName, sqlText.Trim() + Environment.NewLine, Encoding.UTF8);
            SetStatus($"SQL-файл сохранён: {sfd.FileName}");
        }
    }

    // ==================== TAB 6: BACKUP & RESTORE ====================

    private async Task CreatePgDumpAsync(bool plainSql)
    {
        if (!_isConnected)
            return;

        using var sfd = new SaveFileDialog
        {
            FileName = $"{_db.Settings.Database}_{DateTime.Now:yyyyMMdd_HHmmss}.{(plainSql ? "sql" : "backup")}",
            Filter = plainSql ? "SQL дамп (*.sql)|*.sql" : "PostgreSQL Backup (*.backup)|*.backup"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            await _backupService.CreatePgDumpBackupAsync(_db.Settings, sfd.FileName, plainSql);
            _txtPgBackupPath.Text = sfd.FileName;
            AppendBackupLog($"[pg_dump] Создана резервная копия: {sfd.FileName}");
            MessageBox.Show(this, $"Резервная копия создана:\n{sfd.FileName}", "Резервное копирование",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[pg_dump ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка pg_dump", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task RestorePgFullAsync()
    {
        if (!_isConnected || string.IsNullOrWhiteSpace(_txtPgBackupPath.Text))
            return;

        if (MessageBox.Show(this,
            "Восстановление всей базы данных очистит текущие объекты (--clean --if-exists) и заменит их данными из backup. Продолжить?",
            "Подтверждение восстановления БД",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            await _backupService.RestoreFullPgBackupAsync(_db.Settings, _txtPgBackupPath.Text.Trim());
            await ReloadSchemaObjectsAsync();
            AppendBackupLog($"[pg_restore] Полное восстановление БД из {_txtPgBackupPath.Text}");
            MessageBox.Show(this, "База данных восстановлена.", "Восстановление",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[pg_restore ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка восстановления БД", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task RestorePgTableAsync(bool dataOnly)
    {
        if (!_isConnected || string.IsNullOrWhiteSpace(_txtPgBackupPath.Text))
            return;

        var tableName = _cmbPgRestoreTable.Text.Trim();
        if (string.IsNullOrWhiteSpace(tableName))
        {
            MessageBox.Show(this, "Укажите имя таблицы для восстановления.", "Восстановление таблицы",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var modeText = dataOnly ? "строк таблицы (-a)" : "структуры и данных таблицы";
        if (MessageBox.Show(this, $"Восстановить {modeText} «{tableName}» из файла backup?",
            "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            await _backupService.RestoreTablePgBackupAsync(
                _db.Settings,
                _txtPgBackupPath.Text.Trim(),
                _db.Settings.Schema,
                tableName,
                dataOnly);
            await ReloadSchemaObjectsAsync();
            AppendBackupLog($"[pg_restore] Восстановление {modeText} «{tableName}» завершено.");
            MessageBox.Show(this, $"Восстановление «{tableName}» выполнено.", "Восстановление",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[pg_restore ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка восстановления таблицы", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task CreateJsonSnapshotAsync()
    {
        if (!_isConnected)
            return;

        using var sfd = new SaveFileDialog
        {
            FileName = $"snapshot_{_db.Settings.Database}_{DateTime.Now:yyyyMMdd_HHmmss}.json",
            Filter = "JSON-снимок БД (*.json)|*.json"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            _loadedSnapshot = await _backupService.CreateSnapshotAsync(_db, sfd.FileName);
            _txtSnapshotPath.Text = sfd.FileName;
            BindLoadedSnapshot();
            AppendBackupLog($"[JSON-снимок] Сохранено таблиц: {_loadedSnapshot.Tables.Count} → {sfd.FileName}");
            MessageBox.Show(this, $"Снимок базы данных создан:\n{sfd.FileName}", "Снимок БД",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[JSON-снимок ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка создания снимка", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void LoadJsonSnapshot()
    {
        using var ofd = new OpenFileDialog
        {
            Filter = "JSON-снимок БД (*.json)|*.json|Все файлы (*.*)|*.*"
        };
        if (ofd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            _loadedSnapshot = BackupService.LoadSnapshot(ofd.FileName);
            _txtSnapshotPath.Text = ofd.FileName;
            BindLoadedSnapshot();
            AppendBackupLog($"[JSON-снимок] Загружен снимок от {_loadedSnapshot.CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} ({_loadedSnapshot.Tables.Count} табл.).");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка загрузки снимка", ex);
        }
    }

    private void BindLoadedSnapshot()
    {
        _gridSnapshotTables.Rows.Clear();
        if (_loadedSnapshot is null)
            return;

        foreach (var t in _loadedSnapshot.Tables)
        {
            _gridSnapshotTables.Rows.Add(t.TableName, t.Columns.Count, t.Rows.Count);
        }
    }

    private TableBackupSnapshot? GetSelectedSnapshotTable()
    {
        if (_loadedSnapshot is null || _gridSnapshotTables.CurrentRow is null)
            return null;
        int idx = _gridSnapshotTables.CurrentRow.Index;
        if (idx < 0 || idx >= _loadedSnapshot.Tables.Count)
            return null;
        return _loadedSnapshot.Tables[idx];
    }

    private async Task RestoreSnapshotTableAsync()
    {
        if (!_isConnected)
            return;

        var tblSnap = GetSelectedSnapshotTable();
        if (tblSnap is null)
        {
            MessageBox.Show(this, "Сначала выберите таблицу в загруженном снимке.", "Восстановление таблицы",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (MessageBox.Show(this,
            $"Восстановить таблицу «{tblSnap.TableName}» (структура + {tblSnap.Rows.Count} строк) из снимка?",
            "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            int rows = await _backupService.RestoreTableFromSnapshotAsync(
                _db, tblSnap, _db.Settings.Schema, recreateTable: true);
            await ReloadSchemaObjectsAsync();
            AppendBackupLog($"[JSON-снимок] Таблица «{tblSnap.TableName}» восстановлена (строк вставлено: {rows}).");
            MessageBox.Show(this, $"Таблица «{tblSnap.TableName}» восстановлена. Строк: {rows}.",
                "Восстановление завершено", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[JSON-снимок ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка восстановления таблицы из снимка", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task RestoreSnapshotRowsAsync()
    {
        if (!_isConnected)
            return;

        var tblSnap = GetSelectedSnapshotTable();
        if (tblSnap is null)
        {
            MessageBox.Show(this, "Сначала выберите таблицу в загруженном снимке.", "Восстановление строк",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new RestoreRowsDialog(tblSnap);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            int rows = await _backupService.RestoreRowsFromSnapshotAsync(
                _db, tblSnap, _db.Settings.Schema, dlg.SelectedRows);
            await LoadSelectedTableDataAsync();
            AppendBackupLog($"[JSON-снимок] В таблицу «{tblSnap.TableName}» восстановлено строк: {rows}.");
            MessageBox.Show(this, $"Восстановлено строк: {rows} (дубликаты по PK пропущены).",
                "Восстановление строк", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[JSON-снимок ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка восстановления строк", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task RestoreSnapshotAllAsync()
    {
        if (!_isConnected || _loadedSnapshot is null)
        {
            MessageBox.Show(this, "Сначала создайте или откройте JSON-снимок БД.", "Восстановление БД",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (MessageBox.Show(this,
            $"Восстановить ВСЕ таблицы ({_loadedSnapshot.Tables.Count}) схемы «{_db.Settings.Schema}» из снимка? Текущие таблицы будут пересозданы.",
            "Полное восстановление БД", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            int totalRows = await _backupService.RestoreAllFromSnapshotAsync(
                _db, _loadedSnapshot, _db.Settings.Schema);
            await ReloadSchemaObjectsAsync();
            AppendBackupLog($"[JSON-снимок] Полное восстановление завершено. Восстановлено строк: {totalRows}.");
            MessageBox.Show(this, $"База данных восстановлена из снимка. Строк: {totalRows}.",
                "Восстановление завершено", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendBackupLog($"[JSON-снимок ОШИБКА] {ex.Message}");
            UiTheme.ShowError(this, "Ошибка полного восстановления из снимка", ex);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    // ==================== HELPERS ====================

    private void ExportDataTableDialog(DataTable? table, string defaultFileName, string sheetName = "Результат")
    {
        if (table is null || table.Columns.Count == 0)
        {
            MessageBox.Show(this, "Нет данных для экспорта. Сначала выполните запрос или откройте таблицу.",
                "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            FileName = defaultFileName,
            Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            if (sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                ExcelExportService.ExportToCsv(table, sfd.FileName);
            else
                ExcelExportService.ExportDataTable(table, sfd.FileName, sheetName);

            SetStatus($"Экспорт выполнен: {sfd.FileName}");
            MessageBox.Show(this, $"Файл успешно сохранён:\n{sfd.FileName}", "Экспорт",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка экспорта", ex);
        }
    }

    private void AppendBackupLog(string message)
    {
        _txtBackupLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private void SetStatus(string text)
    {
        _statusLabel.Text = text;
    }
}
