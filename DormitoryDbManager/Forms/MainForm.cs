using System.Data;
using System.Drawing.Drawing2D;
using System.Text;
using DormitoryDbManager.Models;
using DormitoryDbManager.Services;

namespace DormitoryDbManager.Forms;

public sealed class MainForm : Form
{
    private readonly DatabaseService _db;
    private readonly QueryRepository _queryRepo;
    private readonly BackupService _backupService = new();

    // Shell navigation & header
    private readonly List<Button> _navButtons = new();
    private readonly List<Panel> _navIndicators = new();
    private readonly List<Panel> _pages = new();
    private readonly Label _lblPageTitle = new();
    private readonly Label _lblStatusBadge = new();
    private readonly Label _lblConnStatusDot = new();
    private readonly Label _lblConnSummary = new();
    private readonly ComboBox _cmbSchema = new();

    // Page 1: Table Data
    private readonly ComboBox _cmbDataTable = new();
    private readonly ComboBox _cmbFilterCol = new();
    private readonly ComboBox _cmbFilterOp = new();
    private readonly TextBox _txtFilterVal = new();
    private readonly DataGridView _gridData = new();
    private List<ColumnMetadata> _currentTableColumns = new();
    private DataTable? _currentTableData;

    // Page 2: DB Structure
    private readonly ListBox _lstStructTables = new();
    private readonly DataGridView _gridStructCols = new();
    private readonly CheckBox _chkDropTableCascade = new();
    private readonly CheckBox _chkDropColCascade = new();
    private List<ColumnMetadata> _selectedStructColumns = new();

    // Page 3: Prebuilt Lab 5 & Lab 6 Queries
    private readonly ComboBox _cmbQueryCategory = new();
    private readonly ListBox _lstQueries = new();
    private readonly TextBox _txtQueryDesc = new();
    private readonly TextBox _txtQuerySqlReadOnly = new();
    private readonly DataGridView _gridQueryResult = new();
    private readonly Button _btnDeleteUserQuery = UiTheme.CreateButton("Удалить запрос", UiTheme.DangerBtn, 130, 32);
    private List<SavedQuery> _allQueries = new();
    private List<SavedQuery> _filteredQueries = new();
    private DataTable? _lastQueryResult;

    // Page 4: Visual Query Builder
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

    // Page 5: Custom SQL / Transactions
    private readonly TextBox _txtCustomSql = new();
    private readonly CheckBox _chkCustomUseTx = new();
    private readonly DataGridView _gridCustomResult = new();
    private DataTable? _lastCustomResult;

    // Page 6: Backup & Restore
    private readonly TextBox _txtPgBackupPath = new();
    private readonly ComboBox _cmbPgRestoreTable = new();
    private readonly TextBox _txtSnapshotPath = new();
    private readonly DataGridView _gridSnapshotTables = new();
    private readonly TextBox _txtBackupLog = new();
    private DatabaseBackupSnapshot? _loadedSnapshot;

    private bool _suppressSchemaChange;
    private bool _isConnected;
    private int _activePageIndex;

    public MainForm(ConnectionSettings initialSettings)
    {
        _db = new DatabaseService(initialSettings);
        _queryRepo = new QueryRepository();

        Text = "АИС «Общежитие» — PostgreSQL Studio";
        Size = new Size(1380, 880);
        MinimumSize = new Size(1100, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.PageBg;
        Font = UiTheme.BaseFont;

        BuildWebShell();
        LoadQueriesList();
        SelectPage(0);

        Shown += async (_, _) => await OnInitialShownAsync();
    }

    private void BuildWebShell()
    {
        // 1. Left Sidebar
        var sidebar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Left,
            Width = 256,
            BackColor = UiTheme.SidebarBg
        };

        // Top Hero Brand Card with Architectural Image
        var brandPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 142,
            BackColor = UiTheme.SidebarBg,
            Padding = new Padding(16, 12, 16, 12)
        };
        var heroImg = UiTheme.LoadAssetImage("hero_banner.png");
        if (heroImg is not null)
        {
            brandPanel.BackgroundImage = heroImg;
            brandPanel.BackgroundImageLayout = ImageLayout.Stretch;
        }
        brandPanel.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, brandPanel.Width), Math.Max(1, brandPanel.Height)),
                Color.FromArgb(45, 15, 23, 42),
                Color.FromArgb(245, 15, 23, 42),
                LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(brush, brandPanel.ClientRectangle);
        };

        brandPanel.Controls.Add(new Label
        {
            Text = "АИС «Общежитие»",
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            Dock = DockStyle.Bottom,
            Height = 28
        });
        brandPanel.Controls.Add(new Label
        {
            Text = "PostgreSQL Studio",
            ForeColor = Color.FromArgb(191, 219, 254),
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Dock = DockStyle.Bottom,
            Height = 18
        });

        // Connection card at bottom of sidebar
        var connCardWrap = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 182,
            Padding = new Padding(12)
        };
        var connCard = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.SidebarCard,
            Padding = new Padding(12)
        };
        UiTheme.ApplyRoundedRegion(connCard, 10);

        var statusRow = new Panel { Dock = DockStyle.Top, Height = 22 };
        _lblConnStatusDot.Text = "● Не подключено";
        _lblConnStatusDot.ForeColor = Color.FromArgb(248, 113, 113);
        _lblConnStatusDot.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _lblConnStatusDot.Dock = DockStyle.Fill;
        statusRow.Controls.Add(_lblConnStatusDot);

        _lblConnSummary.Text = "Нажмите кнопку ниже\nдля подключения к БД";
        _lblConnSummary.ForeColor = UiTheme.SidebarMuted;
        _lblConnSummary.Font = UiTheme.SmallFont;
        _lblConnSummary.Dock = DockStyle.Top;
        _lblConnSummary.Height = 36;
        _lblConnSummary.AutoEllipsis = true;

        var schemaRow = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(0, 4, 0, 4) };
        schemaRow.Controls.Add(new Label
        {
            Text = "Схема:",
            ForeColor = UiTheme.SidebarText,
            Font = UiTheme.SmallFont,
            Left = 0,
            Top = 8,
            Width = 48
        });
        _cmbSchema.Left = 52;
        _cmbSchema.Top = 4;
        _cmbSchema.Width = 154;
        _cmbSchema.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSchema.SelectedIndexChanged += async (_, _) =>
        {
            if (_suppressSchemaChange || _cmbSchema.SelectedItem is null)
                return;
            _db.Settings.Schema = _cmbSchema.SelectedItem.ToString()!;
            _db.Settings.Save();
            UpdateConnectionBanner();
            await ReloadSchemaObjectsAsync();
        };
        schemaRow.Controls.Add(_cmbSchema);

        var btnConn = UiTheme.CreateButton("Подключение к БД", UiTheme.PrimaryBtn, 204, 34);
        btnConn.Dock = DockStyle.Bottom;
        btnConn.Margin = new Padding(0);
        btnConn.Click += async (_, _) => await ShowConnectionDialogAsync();

        connCard.Controls.Add(btnConn);
        connCard.Controls.Add(schemaRow);
        connCard.Controls.Add(_lblConnSummary);
        connCard.Controls.Add(statusRow);
        connCardWrap.Controls.Add(connCard);

        // Navigation menu items
        var navStack = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 10, 10, 8)
        };

        var navItems = new[]
        {
            "Данные таблиц",
            "Структура БД",
            "Запросы ЛР №5 и №6",
            "Конструктор запросов",
            "SQL-редактор",
            "Резервные копии"
        };

        for (int i = navItems.Length - 1; i >= 0; i--)
        {
            int pageIdx = i;
            var row = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                Padding = new Padding(0, 2, 0, 2),
                BackColor = UiTheme.SidebarBg
            };

            var pill = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.SidebarBg
            };
            UiTheme.ApplyRoundedRegion(pill, 8);

            var indicator = new Panel
            {
                Dock = DockStyle.Left,
                Width = 4,
                BackColor = UiTheme.SidebarBg
            };

            var btn = new Button
            {
                Text = "  " + navItems[i],
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = UiTheme.SidebarBg,
                ForeColor = UiTheme.SidebarText,
                Font = new Font("Segoe UI", 10f, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = UiTheme.SidebarHover;
            btn.Click += (_, _) => SelectPage(pageIdx);

            pill.Controls.Add(btn);
            pill.Controls.Add(indicator);
            row.Controls.Add(pill);
            navStack.Controls.Add(row);

            _navButtons.Insert(0, btn);
            _navIndicators.Insert(0, indicator);
        }

        sidebar.Controls.Add(navStack);
        sidebar.Controls.Add(connCardWrap);
        sidebar.Controls.Add(brandPanel);

        // 2. Right Main Content Shell
        var mainShell = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.PageBg
        };

        // Top white bar
        var topBar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 60,
            BackColor = Color.White,
            Padding = new Padding(22, 12, 22, 12)
        };
        topBar.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
        };

        _lblPageTitle.Font = UiTheme.PageTitleFont;
        _lblPageTitle.ForeColor = UiTheme.TextMain;
        _lblPageTitle.Dock = DockStyle.Left;
        _lblPageTitle.AutoSize = true;
        _lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;

        _lblStatusBadge.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblStatusBadge.ForeColor = UiTheme.PrimaryBtn;
        _lblStatusBadge.BackColor = Color.FromArgb(239, 246, 255);
        _lblStatusBadge.Padding = new Padding(10, 5, 10, 5);
        _lblStatusBadge.Dock = DockStyle.Right;
        _lblStatusBadge.AutoSize = true;
        _lblStatusBadge.TextAlign = ContentAlignment.MiddleCenter;
        _lblStatusBadge.Text = "Ожидание подключения";
        UiTheme.ApplyRoundedRegion(_lblStatusBadge, 8);

        topBar.Controls.Add(_lblPageTitle);
        topBar.Controls.Add(_lblStatusBadge);

        // Page host container with subtle web mesh background image
        var pageHost = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            BackColor = UiTheme.PageBg
        };
        var bgImg = UiTheme.LoadAssetImage("app_bg.png");
        if (bgImg is not null)
        {
            pageHost.BackgroundImage = bgImg;
            pageHost.BackgroundImageLayout = ImageLayout.Stretch;
        }

        _pages.Add(BuildDataPage());
        _pages.Add(BuildStructurePage());
        _pages.Add(BuildPrebuiltQueriesPage());
        _pages.Add(BuildQueryBuilderPage());
        _pages.Add(BuildCustomSqlPage());
        _pages.Add(BuildBackupPage());

        foreach (var p in _pages)
        {
            p.Dock = DockStyle.Fill;
            p.BackColor = Color.Transparent;
            p.Visible = false;
            pageHost.Controls.Add(p);
        }

        mainShell.Controls.Add(pageHost);
        mainShell.Controls.Add(topBar);

        Controls.Add(mainShell);
        Controls.Add(sidebar);
    }

    private void SelectPage(int index)
    {
        if (index < 0 || index >= _pages.Count)
            return;

        _activePageIndex = index;
        var titles = new[]
        {
            "Данные таблиц",
            "Структура базы данных",
            "Запросы лабораторных работ №5 и №6",
            "Визуальный конструктор запросов",
            "SQL-редактор и транзакции",
            "Резервное копирование и восстановление"
        };
        _lblPageTitle.Text = titles[index];

        for (int i = 0; i < _pages.Count; i++)
        {
            bool active = i == index;
            _pages[i].Visible = active;
            _navButtons[i].BackColor = active ? UiTheme.SidebarHover : UiTheme.SidebarBg;
            _navButtons[i].ForeColor = active ? Color.White : UiTheme.SidebarText;
            _navButtons[i].Font = new Font("Segoe UI", 10f, active ? FontStyle.Bold : FontStyle.Regular);
            _navIndicators[i].BackColor = active ? UiTheme.AccentBlue : UiTheme.SidebarBg;
        }

        RefreshVisibleGridLayout();
    }

    private void RefreshVisibleGridLayout()
    {
        switch (_activePageIndex)
        {
            case 0: UiTheme.AutoFitGrid(_gridData); break;
            case 1: UiTheme.AutoFitGrid(_gridStructCols); break;
            case 2: UiTheme.AutoFitGrid(_gridQueryResult); break;
            case 3: UiTheme.AutoFitGrid(_gridBuilderResult); break;
            case 4: UiTheme.AutoFitGrid(_gridCustomResult); break;
            case 5: UiTheme.AutoFitGrid(_gridSnapshotTables); break;
        }
    }

    // ==================== PAGE 1: TABLE DATA ====================

    private Panel BuildDataPage()
    {
        var page = new DoubleBufferedPanel { BackColor = Color.Transparent };

        // Filter card (wraps cleanly if window shrinks)
        var filterCard = UiTheme.CreateCard(new Padding(14, 10, 14, 8));
        filterCard.Dock = DockStyle.Top;
        filterCard.AutoSize = true;

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            BackColor = Color.White
        };

        filterFlow.Controls.Add(new Label { Text = "Таблица:", AutoSize = true, Margin = new Padding(0, 8, 6, 4), Font = UiTheme.BoldFont });
        _cmbDataTable.Width = 185;
        _cmbDataTable.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbDataTable.Margin = new Padding(0, 4, 6, 4);
        _cmbDataTable.SelectedIndexChanged += async (_, _) => await LoadSelectedTableDataAsync();
        filterFlow.Controls.Add(_cmbDataTable);

        var btnRefresh = UiTheme.CreateSecondaryButton("↻", 36, 30);
        btnRefresh.Margin = new Padding(0, 3, 14, 4);
        btnRefresh.Click += async (_, _) => await LoadSelectedTableDataAsync();
        filterFlow.Controls.Add(btnRefresh);

        filterFlow.Controls.Add(new Label { Text = "Фильтр:", AutoSize = true, Margin = new Padding(0, 8, 6, 4), ForeColor = UiTheme.TextMuted });
        _cmbFilterCol.Width = 140;
        _cmbFilterCol.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFilterCol.Margin = new Padding(0, 4, 6, 4);
        filterFlow.Controls.Add(_cmbFilterCol);

        _cmbFilterOp.Width = 124;
        _cmbFilterOp.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbFilterOp.Margin = new Padding(0, 4, 6, 4);
        _cmbFilterOp.Items.AddRange(new object[]
        {
            "Содержит", "Равно", "Не равно", "Начинается с", "Больше (>)", "Меньше (<)", "IS NULL", "IS NOT NULL"
        });
        _cmbFilterOp.SelectedIndex = 0;
        filterFlow.Controls.Add(_cmbFilterOp);

        _txtFilterVal.Width = 155;
        _txtFilterVal.Margin = new Padding(0, 5, 8, 4);
        _txtFilterVal.PlaceholderText = "Значение...";
        filterFlow.Controls.Add(_txtFilterVal);

        var btnApply = UiTheme.CreateButton("Найти", UiTheme.PrimaryBtn, 82, 30);
        btnApply.Margin = new Padding(0, 3, 6, 4);
        btnApply.Click += async (_, _) => await LoadSelectedTableDataAsync();
        filterFlow.Controls.Add(btnApply);

        var btnReset = UiTheme.CreateSecondaryButton("Сброс", 76, 30);
        btnReset.Margin = new Padding(0, 3, 0, 4);
        btnReset.Click += async (_, _) =>
        {
            _txtFilterVal.Clear();
            _cmbFilterOp.SelectedIndex = 0;
            await LoadSelectedTableDataAsync();
        };
        filterFlow.Controls.Add(btnReset);

        filterCard.Controls.Add(filterFlow);

        // Action strip (responsive TableLayoutPanel so CRUD & Excel buttons never overlap)
        var actionBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 52,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 10, 0, 6),
            BackColor = Color.Transparent
        };
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        var leftActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        var rightActions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent };

        var btnAddRow = UiTheme.CreateButton("+ Добавить", UiTheme.SuccessBtn, 122, 34);
        var btnEditRow = UiTheme.CreateButton("Изменить", UiTheme.PrimaryBtn, 112, 34);
        var btnDelRow = UiTheme.CreateButton("Удалить", UiTheme.DangerBtn, 110, 34);

        var btnExportAll = UiTheme.CreateSecondaryButton("Excel: вся БД", 130, 34);
        btnExportAll.Margin = new Padding(0);
        var btnExportTable = UiTheme.CreateButton("Excel: таблица", UiTheme.SuccessBtn, 142, 34);

        btnAddRow.Click += async (_, _) => await OnAddRowAsync();
        btnEditRow.Click += async (_, _) => await OnEditRowAsync();
        btnDelRow.Click += async (_, _) => await OnDeleteRowsAsync();
        btnExportTable.Click += (_, _) => ExportCurrentTable();
        btnExportAll.Click += async (_, _) => await ExportEntireDatabaseAsync();

        leftActions.Controls.Add(btnAddRow);
        leftActions.Controls.Add(btnEditRow);
        leftActions.Controls.Add(btnDelRow);

        rightActions.Controls.Add(btnExportAll);
        rightActions.Controls.Add(btnExportTable);

        actionBar.Controls.Add(leftActions, 0, 0);
        actionBar.Controls.Add(rightActions, 1, 0);

        // Data Grid Card
        var gridCard = UiTheme.CreateCard(new Padding(2));
        gridCard.Dock = DockStyle.Fill;

        UiTheme.StyleGrid(_gridData);
        _gridData.Dock = DockStyle.Fill;
        _gridData.MultiSelect = true;
        _gridData.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0)
                await OnEditRowAsync();
        };
        gridCard.Controls.Add(_gridData);

        page.Controls.Add(gridCard);
        page.Controls.Add(actionBar);
        page.Controls.Add(filterCard);
        return page;
    }

    // ==================== PAGE 2: DB STRUCTURE ====================

    private Panel BuildStructurePage()
    {
        var page = new DoubleBufferedPanel { BackColor = Color.Transparent };

        var split = new SplitContainer
        {
            Size = new Size(1060, 720),
            Dock = DockStyle.Fill,
            SplitterDistance = 285,
            SplitterWidth = 14,
            BackColor = Color.Transparent,
            Panel1MinSize = 240,
            Panel2MinSize = 420
        };

        // Left Card: Tables
        var leftCard = UiTheme.CreateCard(new Padding(14));
        leftCard.Dock = DockStyle.Fill;

        var leftTitle = new Label
        {
            Text = "Таблицы схемы",
            Dock = DockStyle.Top,
            Height = 28,
            Font = UiTheme.SectionTitleFont,
            ForeColor = UiTheme.TextMain
        };

        _lstStructTables.Dock = DockStyle.Fill;
        _lstStructTables.BorderStyle = BorderStyle.None;
        _lstStructTables.Font = new Font("Segoe UI", 10f);
        _lstStructTables.IntegralHeight = false;
        _lstStructTables.SelectedIndexChanged += async (_, _) => await LoadStructColumnsAsync();

        var leftFooter = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 114,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = Color.White
        };
        leftFooter.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        leftFooter.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        leftFooter.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        var btnCreateTable = UiTheme.CreateButton("+ Создать таблицу", UiTheme.SuccessBtn, 220, 34);
        btnCreateTable.Dock = DockStyle.Fill;
        btnCreateTable.Margin = new Padding(0, 0, 0, 6);
        btnCreateTable.Click += async (_, _) => await OnCreateTableAsync();

        var btnDropTable = UiTheme.CreateButton("Удалить таблицу", UiTheme.DangerBtn, 220, 34);
        btnDropTable.Dock = DockStyle.Fill;
        btnDropTable.Margin = new Padding(0, 0, 0, 4);
        btnDropTable.Click += async (_, _) => await OnDropTableAsync();

        _chkDropTableCascade.Text = "Каскадное удаление (CASCADE)";
        _chkDropTableCascade.Font = UiTheme.SmallFont;
        _chkDropTableCascade.ForeColor = UiTheme.TextMuted;
        _chkDropTableCascade.Dock = DockStyle.Fill;

        leftFooter.Controls.Add(btnCreateTable, 0, 0);
        leftFooter.Controls.Add(btnDropTable, 0, 1);
        leftFooter.Controls.Add(_chkDropTableCascade, 0, 2);

        leftCard.Controls.Add(_lstStructTables);
        leftCard.Controls.Add(leftFooter);
        leftCard.Controls.Add(leftTitle);
        split.Panel1.Controls.Add(leftCard);

        // Right Card: Columns
        var rightCard = UiTheme.CreateCard(new Padding(14));
        rightCard.Dock = DockStyle.Fill;

        var rightHeader = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 10)
        };
        var lblColsTitle = new Label
        {
            Text = "Столбцы выбранной таблицы",
            Dock = DockStyle.Top,
            Height = 26,
            Font = UiTheme.SectionTitleFont,
            ForeColor = UiTheme.TextMain
        };

        var colBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAddCol = UiTheme.CreateButton("+ Добавить поле", UiTheme.SuccessBtn, 145, 32);
        var btnEditCol = UiTheme.CreateButton("Изменить поле", UiTheme.PrimaryBtn, 135, 32);
        var btnDropCol = UiTheme.CreateButton("Удалить поле", UiTheme.DangerBtn, 130, 32);

        _chkDropColCascade.Text = "CASCADE";
        _chkDropColCascade.Font = UiTheme.SmallFont;
        _chkDropColCascade.ForeColor = UiTheme.TextMuted;
        _chkDropColCascade.AutoSize = true;
        _chkDropColCascade.Margin = new Padding(4, 8, 0, 0);

        btnAddCol.Click += async (_, _) => await OnAddColumnAsync();
        btnEditCol.Click += async (_, _) => await OnEditColumnAsync();
        btnDropCol.Click += async (_, _) => await OnDropColumnAsync();

        colBtns.Controls.Add(btnAddCol);
        colBtns.Controls.Add(btnEditCol);
        colBtns.Controls.Add(btnDropCol);
        colBtns.Controls.Add(_chkDropColCascade);

        rightHeader.Controls.Add(colBtns);
        rightHeader.Controls.Add(lblColsTitle);

        UiTheme.StyleGrid(_gridStructCols);
        _gridStructCols.Dock = DockStyle.Fill;
        _gridStructCols.Columns.Add("Name", "Столбец");
        _gridStructCols.Columns.Add("Type", "Тип данных");
        _gridStructCols.Columns.Add("Nullable", "NULL");
        _gridStructCols.Columns.Add("Default", "По умолчанию");
        _gridStructCols.Columns.Add("PK", "PK");
        _gridStructCols.Columns.Add("FK", "Внешний ключ");
        _gridStructCols.Columns.Add("Auto", "Авто");

        rightCard.Controls.Add(_gridStructCols);
        rightCard.Controls.Add(rightHeader);
        split.Panel2.Controls.Add(rightCard);

        page.Controls.Add(split);
        return page;
    }

    // ==================== PAGE 3: PREBUILT LAB 5 & LAB 6 QUERIES ====================

    private Panel BuildPrebuiltQueriesPage()
    {
        var page = new DoubleBufferedPanel { BackColor = Color.Transparent };

        var mainSplit = new SplitContainer
        {
            Size = new Size(1060, 740),
            Dock = DockStyle.Fill,
            SplitterDistance = 355,
            SplitterWidth = 14,
            BackColor = Color.Transparent,
            Panel1MinSize = 280,
            Panel2MinSize = 460
        };

        // Left Card: Category + Query list
        var leftCard = UiTheme.CreateCard(new Padding(14));
        leftCard.Dock = DockStyle.Fill;

        var catWrap = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(0, 0, 0, 8) };
        _cmbQueryCategory.Dock = DockStyle.Fill;
        _cmbQueryCategory.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbQueryCategory.Items.AddRange(new object[]
        {
            "Все запросы",
            "Лабораторная работа №5",
            "Лабораторная работа №6",
            "Пользовательские запросы"
        });
        _cmbQueryCategory.SelectedIndex = 0;
        _cmbQueryCategory.SelectedIndexChanged += (_, _) => FilterPrebuiltQueries();
        catWrap.Controls.Add(_cmbQueryCategory);

        _lstQueries.Dock = DockStyle.Fill;
        _lstQueries.BorderStyle = BorderStyle.None;
        _lstQueries.IntegralHeight = false;
        _lstQueries.Font = new Font("Segoe UI", 9.5f);
        _lstQueries.SelectedIndexChanged += (_, _) => ShowSelectedPrebuiltQueryDetails();

        leftCard.Controls.Add(_lstQueries);
        leftCard.Controls.Add(catWrap);
        mainSplit.Panel1.Controls.Add(leftCard);

        // Right Side: Vertical Split (Compact SQL Card at top + Large Resizable Result Window at bottom!)
        var rightSplit = new SplitContainer
        {
            Size = new Size(680, 740),
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 195,
            SplitterWidth = 12,
            BackColor = Color.Transparent,
            Panel1MinSize = 165,
            Panel2MinSize = 300
        };

        var topCard = UiTheme.CreateCard(new Padding(14, 12, 14, 10));
        topCard.Dock = DockStyle.Fill;

        _txtQueryDesc.Dock = DockStyle.Top;
        _txtQueryDesc.Height = 38;
        _txtQueryDesc.Multiline = true;
        _txtQueryDesc.ReadOnly = true;
        _txtQueryDesc.BorderStyle = BorderStyle.None;
        _txtQueryDesc.BackColor = Color.White;
        _txtQueryDesc.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _txtQueryDesc.ForeColor = UiTheme.TextMain;

        var sqlWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(10, 6, 10, 6)
        };
        _txtQuerySqlReadOnly.Dock = DockStyle.Fill;
        _txtQuerySqlReadOnly.Multiline = true;
        _txtQuerySqlReadOnly.ReadOnly = true;
        _txtQuerySqlReadOnly.BorderStyle = BorderStyle.None;
        _txtQuerySqlReadOnly.ScrollBars = ScrollBars.Vertical;
        _txtQuerySqlReadOnly.Font = UiTheme.MonoFont;
        _txtQuerySqlReadOnly.BackColor = Color.FromArgb(248, 250, 252);
        _txtQuerySqlReadOnly.ForeColor = Color.FromArgb(51, 65, 85);
        sqlWrap.Controls.Add(_txtQuerySqlReadOnly);

        var btnBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 8, 0, 0)
        };

        var btnRun = UiTheme.CreateButton("▶ Выполнить", UiTheme.SuccessBtn, 125, 32);
        var btnExportXlsx = UiTheme.CreateButton("Excel (.xlsx)", UiTheme.PrimaryBtn, 120, 32);
        var btnSaveSql = UiTheme.CreateSecondaryButton("Экспорт .sql", 110, 32);
        var btnSaveJson = UiTheme.CreateSecondaryButton("Экспорт .json", 115, 32);

        btnRun.Click += async (_, _) => await RunSelectedPrebuiltQueryAsync();
        btnExportXlsx.Click += (_, _) => ExportDataTableDialog(_lastQueryResult, "query_result.xlsx");
        btnSaveSql.Click += (_, _) => SaveSelectedQueryToFile(asJson: false);
        btnSaveJson.Click += (_, _) => SaveSelectedQueryToFile(asJson: true);
        _btnDeleteUserQuery.Click += (_, _) => DeleteSelectedUserQuery();

        btnBar.Controls.Add(btnRun);
        btnBar.Controls.Add(btnExportXlsx);
        btnBar.Controls.Add(btnSaveSql);
        btnBar.Controls.Add(btnSaveJson);
        btnBar.Controls.Add(_btnDeleteUserQuery);

        topCard.Controls.Add(sqlWrap);
        topCard.Controls.Add(btnBar);
        topCard.Controls.Add(_txtQueryDesc);

        var gridCard = UiTheme.CreateCard(new Padding(2));
        gridCard.Dock = DockStyle.Fill;
        UiTheme.StyleGrid(_gridQueryResult);
        _gridQueryResult.Dock = DockStyle.Fill;
        gridCard.Controls.Add(_gridQueryResult);

        rightSplit.Panel1.Controls.Add(topCard);
        rightSplit.Panel2.Controls.Add(gridCard);
        mainSplit.Panel2.Controls.Add(rightSplit);

        page.Controls.Add(mainSplit);
        return page;
    }

    // ==================== PAGE 4: VISUAL QUERY BUILDER ====================

    private Panel BuildQueryBuilderPage()
    {
        var page = new DoubleBufferedPanel { BackColor = Color.Transparent };

        var split = new SplitContainer
        {
            Size = new Size(1060, 740),
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 265,
            SplitterWidth = 12,
            BackColor = Color.Transparent,
            Panel1MinSize = 230,
            Panel2MinSize = 300
        };

        var topSection = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

        var topCard = UiTheme.CreateCard(new Padding(14));
        topCard.Dock = DockStyle.Fill;

        var leftColBox = new Panel { Dock = DockStyle.Left, Width = 245, Padding = new Padding(0, 0, 14, 0) };
        var tblLabel = new Label { Text = "Таблица", Dock = DockStyle.Top, Height = 18, Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted };
        _cmbBuilderTable.Dock = DockStyle.Top;
        _cmbBuilderTable.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderTable.SelectedIndexChanged += async (_, _) => await OnBuilderTableChangedAsync();

        var lblCols = new Label { Text = "Столбцы (пусто = все)", Dock = DockStyle.Top, Height = 24, Padding = new Padding(0, 6, 0, 0), Font = UiTheme.SmallFont, ForeColor = UiTheme.TextMuted };
        _chkBuilderCols.Dock = DockStyle.Fill;
        _chkBuilderCols.BorderStyle = BorderStyle.FixedSingle;
        _chkBuilderCols.CheckOnClick = true;
        _chkBuilderCols.ItemCheck += (_, _) => BeginInvoke(UpdateBuilderPreview);

        leftColBox.Controls.Add(_chkBuilderCols);
        leftColBox.Controls.Add(lblCols);
        leftColBox.Controls.Add(_cmbBuilderTable);
        leftColBox.Controls.Add(tblLabel);

        var rightLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 4
        };
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _cmbBuilderWhereCol.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbBuilderWhereCol.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderWhereCol.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _cmbBuilderWhereOp.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbBuilderWhereOp.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderWhereOp.Items.AddRange(new object[]
        {
            "(без фильтра)", "=", "<>", ">", "<", ">=", "<=", "ILIKE (подстрока)", "ILIKE (начинается с)", "IS NULL", "IS NOT NULL"
        });
        _cmbBuilderWhereOp.SelectedIndex = 0;
        _cmbBuilderWhereOp.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _txtBuilderWhereVal.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _txtBuilderWhereVal.PlaceholderText = "Значение...";
        _txtBuilderWhereVal.TextChanged += (_, _) => UpdateBuilderPreview();

        _cmbBuilderOrderCol.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbBuilderOrderCol.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderOrderCol.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _cmbBuilderOrderDir.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbBuilderOrderDir.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbBuilderOrderDir.Items.AddRange(new object[] { "ASC", "DESC" });
        _cmbBuilderOrderDir.SelectedIndex = 0;
        _cmbBuilderOrderDir.SelectedIndexChanged += (_, _) => UpdateBuilderPreview();

        _numBuilderLimit.Minimum = 1;
        _numBuilderLimit.Maximum = 100000;
        _numBuilderLimit.Value = 200;
        _numBuilderLimit.Width = 105;
        _numBuilderLimit.ValueChanged += (_, _) => UpdateBuilderPreview();

        rightLayout.Controls.Add(new Label { Text = "Условие:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        rightLayout.Controls.Add(_cmbBuilderWhereCol, 1, 0);
        rightLayout.Controls.Add(_cmbBuilderWhereOp, 2, 0);
        rightLayout.Controls.Add(_txtBuilderWhereVal, 3, 0);

        rightLayout.Controls.Add(new Label { Text = "Сортировка:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        rightLayout.Controls.Add(_cmbBuilderOrderCol, 1, 1);
        rightLayout.Controls.Add(_cmbBuilderOrderDir, 2, 1);

        rightLayout.Controls.Add(new Label { Text = "Лимит строк:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        rightLayout.Controls.Add(_numBuilderLimit, 1, 2);

        var previewWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(10, 6, 10, 6)
        };
        _txtBuilderSqlPreview.Dock = DockStyle.Fill;
        _txtBuilderSqlPreview.Multiline = true;
        _txtBuilderSqlPreview.ReadOnly = true;
        _txtBuilderSqlPreview.BorderStyle = BorderStyle.None;
        _txtBuilderSqlPreview.Font = UiTheme.MonoFont;
        _txtBuilderSqlPreview.ScrollBars = ScrollBars.Vertical;
        _txtBuilderSqlPreview.BackColor = Color.FromArgb(248, 250, 252);
        previewWrap.Controls.Add(_txtBuilderSqlPreview);
        rightLayout.Controls.Add(previewWrap, 0, 3);
        rightLayout.SetColumnSpan(previewWrap, 4);

        topCard.Controls.Add(rightLayout);
        topCard.Controls.Add(leftColBox);

        var actionBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            Padding = new Padding(0, 8, 0, 0),
            WrapContents = false,
            BackColor = Color.Transparent
        };
        var btnRunBuilder = UiTheme.CreateButton("▶ Выполнить", UiTheme.SuccessBtn, 135, 34);
        var btnSaveBuilder = UiTheme.CreateButton("Сохранить в запросы", UiTheme.PrimaryBtn, 170, 34);
        var btnExportBuilder = UiTheme.CreateSecondaryButton("Excel (.xlsx)", 125, 34);

        btnRunBuilder.Click += async (_, _) => await RunBuilderQueryAsync();
        btnSaveBuilder.Click += (_, _) => SaveCustomOrBuilderQuery(_txtBuilderSqlPreview.Text, "Запрос из конструктора");
        btnExportBuilder.Click += (_, _) => ExportDataTableDialog(_lastBuilderResult, "builder_result.xlsx");

        actionBar.Controls.Add(btnRunBuilder);
        actionBar.Controls.Add(btnSaveBuilder);
        actionBar.Controls.Add(btnExportBuilder);

        topSection.Controls.Add(topCard);
        topSection.Controls.Add(actionBar);

        var gridCard = UiTheme.CreateCard(new Padding(2));
        gridCard.Dock = DockStyle.Fill;
        UiTheme.StyleGrid(_gridBuilderResult);
        _gridBuilderResult.Dock = DockStyle.Fill;
        gridCard.Controls.Add(_gridBuilderResult);

        split.Panel1.Controls.Add(topSection);
        split.Panel2.Controls.Add(gridCard);

        page.Controls.Add(split);
        return page;
    }

    // ==================== PAGE 5: CUSTOM SQL / TRANSACTIONS ====================

    private Panel BuildCustomSqlPage()
    {
        var page = new DoubleBufferedPanel { BackColor = Color.Transparent };

        var split = new SplitContainer
        {
            Size = new Size(1060, 740),
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 195,
            SplitterWidth = 12,
            BackColor = Color.Transparent,
            Panel1MinSize = 155,
            Panel2MinSize = 300
        };

        var editorCard = UiTheme.CreateCard(new Padding(14));
        editorCard.Dock = DockStyle.Fill;

        var editorWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(10, 8, 10, 8)
        };
        _txtCustomSql.Dock = DockStyle.Fill;
        _txtCustomSql.Multiline = true;
        _txtCustomSql.BorderStyle = BorderStyle.None;
        _txtCustomSql.BackColor = Color.FromArgb(248, 250, 252);
        _txtCustomSql.Font = UiTheme.MonoFont;
        _txtCustomSql.ScrollBars = ScrollBars.Both;
        _txtCustomSql.AcceptsTab = true;
        _txtCustomSql.Text = "SELECT * FROM dormitory.students LIMIT 20;";
        editorWrap.Controls.Add(_txtCustomSql);

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 10, 0, 0)
        };
        var btnExec = UiTheme.CreateButton("▶ Выполнить SQL", UiTheme.SuccessBtn, 145, 32);
        var btnSaveToRepo = UiTheme.CreateButton("Сохранить в запросы", UiTheme.PrimaryBtn, 168, 32);
        var btnSaveSqlFile = UiTheme.CreateSecondaryButton("Экспорт .sql", 115, 32);
        var btnExportCustom = UiTheme.CreateSecondaryButton("Excel (.xlsx)", 120, 32);

        _chkCustomUseTx.Text = "В явной транзакции (ROLLBACK при ошибке)";
        _chkCustomUseTx.Checked = true;
        _chkCustomUseTx.AutoSize = true;
        _chkCustomUseTx.Font = UiTheme.SmallFont;
        _chkCustomUseTx.ForeColor = UiTheme.TextMuted;
        _chkCustomUseTx.Margin = new Padding(8, 8, 0, 0);

        btnExec.Click += async (_, _) => await RunCustomSqlAsync();
        btnSaveToRepo.Click += (_, _) => SaveCustomOrBuilderQuery(_txtCustomSql.Text, "Пользовательский SQL");
        btnSaveSqlFile.Click += (_, _) => SaveTextToSqlFile(_txtCustomSql.Text);
        btnExportCustom.Click += (_, _) => ExportDataTableDialog(_lastCustomResult, "custom_query_result.xlsx");

        bar.Controls.Add(btnExec);
        bar.Controls.Add(btnSaveToRepo);
        bar.Controls.Add(btnSaveSqlFile);
        bar.Controls.Add(btnExportCustom);
        bar.Controls.Add(_chkCustomUseTx);

        editorCard.Controls.Add(editorWrap);
        editorCard.Controls.Add(bar);

        var gridCard = UiTheme.CreateCard(new Padding(2));
        gridCard.Dock = DockStyle.Fill;
        UiTheme.StyleGrid(_gridCustomResult);
        _gridCustomResult.Dock = DockStyle.Fill;
        gridCard.Controls.Add(_gridCustomResult);

        split.Panel1.Controls.Add(editorCard);
        split.Panel2.Controls.Add(gridCard);

        page.Controls.Add(split);
        return page;
    }

    // ==================== PAGE 6: BACKUP & RESTORE ====================

    private Panel BuildBackupPage()
    {
        var page = new DoubleBufferedPanel { BackColor = Color.Transparent };

        var topCols = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        topCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        topCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        // Left Card: pg_dump / pg_restore
        var pgWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 12), BackColor = Color.Transparent };
        var pgCard = UiTheme.CreateCard(new Padding(16));
        pgCard.Dock = DockStyle.Fill;

        var pgLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6
        };
        pgLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        pgLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        pgLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        pgLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        pgLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        pgLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        pgLayout.Controls.Add(new Label
        {
            Text = "PostgreSQL pg_dump / pg_restore",
            Dock = DockStyle.Fill,
            Font = UiTheme.SectionTitleFont
        }, 0, 0);

        var pgCreateRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(0, 4, 0, 0) };
        var btnPgBackup = UiTheme.CreateButton("Создать .backup", UiTheme.SuccessBtn, 165, 34);
        var btnPgSqlBackup = UiTheme.CreateSecondaryButton("Создать .sql дамп", 160, 34);
        btnPgBackup.Click += async (_, _) => await CreatePgDumpAsync(plainSql: false);
        btnPgSqlBackup.Click += async (_, _) => await CreatePgDumpAsync(plainSql: true);
        pgCreateRow.Controls.Add(btnPgBackup);
        pgCreateRow.Controls.Add(btnPgSqlBackup);
        pgLayout.Controls.Add(pgCreateRow, 0, 1);

        pgLayout.Controls.Add(new Label
        {
            Text = "Файл копии (.backup / .sql) для восстановления:",
            Dock = DockStyle.Fill,
            Font = UiTheme.SmallFont,
            ForeColor = UiTheme.TextMuted,
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 2);

        var pgFileRow = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0) };
        _txtPgBackupPath.Dock = DockStyle.Fill;
        _txtPgBackupPath.PlaceholderText = "Выберите файл резервной копии...";
        var btnPickPg = UiTheme.CreateSecondaryButton("Обзор...", 88, 28);
        btnPickPg.Dock = DockStyle.Right;
        btnPickPg.Margin = new Padding(6, 0, 0, 0);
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
        pgLayout.Controls.Add(pgFileRow, 0, 3);

        var pgTableRow = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
        pgTableRow.Controls.Add(new Label
        {
            Text = "Таблица (можно ввести имя удалённой):",
            Dock = DockStyle.Left,
            Width = 248,
            TextAlign = ContentAlignment.MiddleLeft
        });
        _cmbPgRestoreTable.Dock = DockStyle.Fill;
        _cmbPgRestoreTable.DropDownStyle = ComboBoxStyle.DropDown;
        pgTableRow.Controls.Add(_cmbPgRestoreTable);
        pgTableRow.Controls.SetChildIndex(_cmbPgRestoreTable, 0);
        pgLayout.Controls.Add(pgTableRow, 0, 4);

        var pgRestoreRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(0, 10, 0, 0) };
        var btnRestoreFullPg = UiTheme.CreateButton("Восстановить всю БД", UiTheme.DangerBtn, 175, 34);
        var btnRestoreTablePg = UiTheme.CreateButton("Восстановить таблицу", UiTheme.PrimaryBtn, 175, 34);
        var btnRestoreRowsPg = UiTheme.CreateSecondaryButton("Только строки (-a)", 155, 34);
        btnRestoreFullPg.Click += async (_, _) => await RestorePgFullAsync();
        btnRestoreTablePg.Click += async (_, _) => await RestorePgTableAsync(dataOnly: false);
        btnRestoreRowsPg.Click += async (_, _) => await RestorePgTableAsync(dataOnly: true);
        pgRestoreRow.Controls.Add(btnRestoreFullPg);
        pgRestoreRow.Controls.Add(btnRestoreTablePg);
        pgRestoreRow.Controls.Add(btnRestoreRowsPg);
        pgLayout.Controls.Add(pgRestoreRow, 0, 5);

        pgCard.Controls.Add(pgLayout);
        pgWrap.Controls.Add(pgCard);

        // Right Card: Built-in JSON Snapshot
        var snapWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 12), BackColor = Color.Transparent };
        var snapCard = UiTheme.CreateCard(new Padding(16));
        snapCard.Dock = DockStyle.Fill;

        var snapHeader = new Label
        {
            Text = "Встроенный снимок БД (.json)",
            Dock = DockStyle.Top,
            Height = 28,
            Font = UiTheme.SectionTitleFont
        };

        var snapTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
        var btnSnapCreate = UiTheme.CreateButton("Создать снимок", UiTheme.SuccessBtn, 145, 34);
        var btnSnapLoad = UiTheme.CreateSecondaryButton("Открыть снимок...", 150, 34);
        btnSnapCreate.Click += async (_, _) => await CreateJsonSnapshotAsync();
        btnSnapLoad.Click += (_, _) => LoadJsonSnapshot();
        snapTop.Controls.Add(btnSnapCreate);
        snapTop.Controls.Add(btnSnapLoad);

        var snapPathWrap = new Panel { Dock = DockStyle.Top, Height = 32, Padding = new Padding(0, 2, 0, 6) };
        _txtSnapshotPath.Dock = DockStyle.Fill;
        _txtSnapshotPath.ReadOnly = true;
        _txtSnapshotPath.PlaceholderText = "Файл снимка не выбран";
        snapPathWrap.Controls.Add(_txtSnapshotPath);

        UiTheme.StyleGrid(_gridSnapshotTables);
        _gridSnapshotTables.Dock = DockStyle.Fill;
        _gridSnapshotTables.Columns.Add("Table", "Таблица");
        _gridSnapshotTables.Columns.Add("Cols", "Полей");
        _gridSnapshotTables.Columns.Add("Rows", "Строк");

        var snapActions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(0, 10, 0, 0) };
        var btnSnapRestoreTable = UiTheme.CreateButton("Восстановить таблицу", UiTheme.PrimaryBtn, 165, 34);
        var btnSnapRestoreRows = UiTheme.CreateButton("Выбрать строки...", UiTheme.SuccessBtn, 150, 34);
        var btnSnapRestoreAll = UiTheme.CreateButton("Всю БД", UiTheme.DangerBtn, 95, 34);

        btnSnapRestoreTable.Click += async (_, _) => await RestoreSnapshotTableAsync();
        btnSnapRestoreRows.Click += async (_, _) => await RestoreSnapshotRowsAsync();
        btnSnapRestoreAll.Click += async (_, _) => await RestoreSnapshotAllAsync();

        snapActions.Controls.Add(btnSnapRestoreTable);
        snapActions.Controls.Add(btnSnapRestoreRows);
        snapActions.Controls.Add(btnSnapRestoreAll);

        snapCard.Controls.Add(_gridSnapshotTables);
        snapCard.Controls.Add(snapActions);
        snapCard.Controls.Add(snapPathWrap);
        snapCard.Controls.Add(snapTop);
        snapCard.Controls.Add(snapHeader);
        snapWrap.Controls.Add(snapCard);

        topCols.Controls.Add(pgWrap, 0, 0);
        topCols.Controls.Add(snapWrap, 1, 0);

        // Compact Log Card at bottom
        var logCard = UiTheme.CreateCard(new Padding(14, 10, 14, 10));
        logCard.Dock = DockStyle.Bottom;
        logCard.Height = 148;

        var logHeader = new Panel { Dock = DockStyle.Top, Height = 26 };
        logHeader.Controls.Add(new Label
        {
            Text = "Журнал операций",
            Dock = DockStyle.Left,
            Width = 200,
            Font = UiTheme.BoldFont
        });
        var btnClearLog = UiTheme.CreateSecondaryButton("Очистить", 88, 24);
        btnClearLog.Dock = DockStyle.Right;
        btnClearLog.Margin = new Padding(0);
        btnClearLog.Click += (_, _) => _txtBackupLog.Clear();
        logHeader.Controls.Add(btnClearLog);

        _txtBackupLog.Dock = DockStyle.Fill;
        _txtBackupLog.Multiline = true;
        _txtBackupLog.ReadOnly = true;
        _txtBackupLog.BorderStyle = BorderStyle.None;
        _txtBackupLog.BackColor = Color.FromArgb(248, 250, 252);
        _txtBackupLog.Font = UiTheme.MonoFont;
        _txtBackupLog.ScrollBars = ScrollBars.Vertical;

        logCard.Controls.Add(_txtBackupLog);
        logCard.Controls.Add(logHeader);

        page.Controls.Add(topCols);
        page.Controls.Add(logCard);
        return page;
    }

    // ==================== CONNECTION & LIFECYCLE ====================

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
                SetStatus("Подключение не выполнено");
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
        _lblConnStatusDot.Text = "● Подключено";
        _lblConnStatusDot.ForeColor = Color.FromArgb(52, 211, 153);
        _lblConnSummary.Text = $"{_db.Settings.Host}:{_db.Settings.Port}\nБД: {_db.Settings.Database} ({_db.Settings.Schema})";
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
                SetStatus($"Схема «{_db.Settings.Schema}» пуста");
            }
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка загрузки таблиц", ex);
        }
    }

    // ==================== PAGE 1 LOGIC: TABLE DATA ====================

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
            UiTheme.AutoFitGrid(_gridData);
            SetStatus($"Таблица {table} • строк: {_currentTableData.Rows.Count}");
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
            SetStatus($"Добавлена запись в «{table}»");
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
            SetStatus($"Обновлена запись в «{table}»");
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
        if (MessageBox.Show(this, $"Удалить выбранные записи ({count} шт.) из таблицы «{table}»?",
            "Подтверждение удаления", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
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
            SetStatus($"Удалено строк: {deleted}");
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
            SetStatus($"Экспортировано таблиц: {tables.Count}");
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

    // ==================== PAGE 2 LOGIC: DB STRUCTURE ====================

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
            UiTheme.AutoFitGrid(_gridStructCols);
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
            SetStatus($"Создана таблица «{dlg.TableName}»");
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
        if (MessageBox.Show(this,
            $"Удалить таблицу «{table}»? Перед удалением рекомендуется создать резервную копию.",
            "Удаление таблицы", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            await _db.DropTableAsync(_db.Settings.Schema, table, _chkDropTableCascade.Checked);
            await ReloadSchemaObjectsAsync();
            SetStatus($"Удалена таблица «{table}»");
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
            SetStatus($"Добавлено поле «{dlg.ColumnName}»");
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
            SetStatus($"Обновлено поле «{col.Name}»");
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
        if (MessageBox.Show(this, $"Удалить поле «{col.Name}» из таблицы «{table}»?",
            "Удаление столбца", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            await _db.DropColumnAsync(_db.Settings.Schema, table, col.Name, _chkDropColCascade.Checked);
            await LoadStructColumnsAsync();
            await LoadSelectedTableDataAsync();
            SetStatus($"Удалено поле «{col.Name}»");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, "Ошибка удаления поля", ex);
        }
    }

    // ==================== PAGE 3 LOGIC: LAB 5 & LAB 6 QUERIES ====================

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
        {
            _lstQueries.SelectedIndex = 0;
        }
        else
        {
            _txtQueryDesc.Clear();
            _txtQuerySqlReadOnly.Clear();
            UiTheme.SetButtonEnabledStyle(_btnDeleteUserQuery, false, UiTheme.DangerBtn);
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
        UiTheme.SetButtonEnabledStyle(_btnDeleteUserQuery, !q.IsBuiltIn, UiTheme.DangerBtn);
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
            UiTheme.AutoFitGrid(_gridQueryResult);
            int rows = res.Table?.Rows.Count ?? 0;
            SetStatus($"Строк: {rows} • {res.Elapsed.TotalMilliseconds:F0} мс");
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

        SetStatus($"Сохранено: {Path.GetFileName(sfd.FileName)}");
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
        SetStatus("Пользовательский запрос удалён");
    }

    // ==================== PAGE 4 LOGIC: VISUAL QUERY BUILDER ====================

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
            UiTheme.AutoFitGrid(_gridBuilderResult);
            SetStatus($"Конструктор • строк: {res.Table?.Rows.Count ?? 0} • {res.Elapsed.TotalMilliseconds:F0} мс");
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

    // ==================== PAGE 5 LOGIC: CUSTOM SQL ====================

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
                UiTheme.AutoFitGrid(_gridCustomResult);
                SetStatus($"SQL выполнен • строк: {res.Table.Rows.Count} • {res.Elapsed.TotalMilliseconds:F0} мс");
            }
            else
            {
                SetStatus($"Команда выполнена • затронуто: {res.RecordsAffected} • {res.Elapsed.TotalMilliseconds:F0} мс");
                await ReloadSchemaObjectsAsync();
            }
        }
        catch (Exception ex)
        {
            SetStatus("Ошибка SQL (транзакция отменена)");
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
        SetStatus($"Сохранён запрос «{dlg.QueryTitle}»");
        MessageBox.Show(this, "Запрос сохранён в библиотеку (раздел «Запросы ЛР №5 и №6» → «Пользовательские запросы»).",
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
            SetStatus($"Сохранён {Path.GetFileName(sfd.FileName)}");
        }
    }

    // ==================== PAGE 6 LOGIC: BACKUP & RESTORE ====================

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
            SetStatus("Резервная копия создана");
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
            SetStatus("БД восстановлена");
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
            SetStatus($"Восстановлена таблица «{tableName}»");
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
            SetStatus($"Снимок создан ({_loadedSnapshot.Tables.Count} табл.)");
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
            _gridSnapshotTables.Rows.Add(t.TableName, t.Columns.Count, t.Rows.Count);

        UiTheme.AutoFitGrid(_gridSnapshotTables);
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
            AppendBackupLog($"[JSON-снимок] Таблица «{tblSnap.TableName}» восстановлена (строк: {rows}).");
            SetStatus($"Таблица «{tblSnap.TableName}» восстановлена");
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
            SetStatus($"Восстановлено строк: {rows}");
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
            SetStatus($"БД восстановлена ({totalRows} строк)");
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

            SetStatus($"Экспорт: {Path.GetFileName(sfd.FileName)}");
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
        _lblStatusBadge.Text = text;
    }
}
