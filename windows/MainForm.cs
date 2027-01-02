using System.Diagnostics;

namespace QuickBeam;

public sealed class MainForm : Form
{
    private readonly ConfigStore _store;
    private readonly DiscoveryService _discovery;
    private readonly PairingState _pairing;
    private readonly TransferServer _server;
    private readonly TransferClient _client;
    private readonly RelayClient _relay;
    private readonly NotifyIcon _tray;
    private readonly Icon _appIcon;

    private readonly List<string> _logLines = new();
    private UpdateInfo? _availableUpdate;
    private bool _downloadingUpdate;
    private string? _activePin;
    private bool _showingSettings;
    private bool _allowClose;
    private bool _startHidden;
    private Size _lastNormalSize = new(920, 680);
    public bool IsExiting { get; private set; }

    private Panel _devicesPage = null!;
    private Panel _settingsPage = null!;
    private IconSquareButton _settingsBtn = null!;
    private RoundedButton? _updateBtn;
    private ListBox _discoveredList = null!;
    private ListBox _pairedList = null!;
    private TextBox _logBox = null!;
    private Label _subtitleLabel = null!;
    private Label _pinLabel = null!;
    private RoundedCard _pinCard = null!;
    private Label _ipLabel = null!;
    private Label _relayStatus = null!;

    private readonly System.Windows.Forms.Timer _updateTimer = new() { Interval = 6 * 60 * 60 * 1000 };
    private DateTime _lastUpdateCheckUtc = DateTime.MinValue;
    private string _updateStatusText = "";
    private bool _updateStatusIsError;
    private string _selectedLang = "system";
    private string _selectedTheme = "system";
    private bool _checkingUpdates;

    private TextBox _nameBox = null!;
    private TextBox _dirBox = null!;
    private TextBox _relayBox = null!;
    private CheckBox _contextMenuChk = null!;
    private CheckBox _autostartChk = null!;
    private Label _settingsSavedLabel = null!;
    private Label _updateStatusLabel = null!;
    private RoundedButton _checkUpdateBtn = null!;
    private readonly List<(string Key, RoundedButton Btn)> _langButtons = new();
    private readonly List<(string Key, RoundedButton Btn)> _themeButtons = new();

    public MainForm(
        ConfigStore store,
        DiscoveryService discovery,
        PairingState pairing,
        TransferServer server,
        TransferClient client,
        RelayClient relay,
        bool startInTray)
    {
        _store = store;
        _discovery = discovery;
        _pairing = pairing;
        _server = server;
        _client = client;
        _relay = relay;

        _appIcon = Theme.CreateAppIcon();
        Icon = _appIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(920, 680);
        MinimumSize = new Size(780, 560);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        _tray = new NotifyIcon
        {
            Icon = _appIcon,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ShowFromTray();

        HandleCreated += (_, _) => Theme.ApplyDarkTitleBar(this);

        _selectedLang = _store.Config.Language.ToLowerInvariant();
        _selectedTheme = _store.Config.Theme.ToLowerInvariant();
        BuildTrayMenu();
        RebuildUi();
        HookEvents();

        // Auto-check updates on startup and periodically every 6 hours while in tray
        _updateTimer.Tick += (_, _) => _ = CheckForUpdatesAsync(force: true);
        _updateTimer.Start();
        _ = CheckForUpdatesAsync(force: true);

        if (startInTray)
        {
            _startHidden = true;
        }
    }

    protected override void SetVisibleCore(bool value)
    {
        if (_startHidden && value)
        {
            base.SetVisibleCore(false);
            return;
        }
        base.SetVisibleCore(value);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (WindowState == FormWindowState.Normal && Width >= MinimumSize.Width && Height >= MinimumSize.Height)
            _lastNormalSize = Size;
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        if (WindowState == FormWindowState.Normal && Width >= MinimumSize.Width && Height >= MinimumSize.Height)
            _lastNormalSize = Size;
    }

    private void BuildTrayMenu()
    {
        _tray.Text = Strings.AppTitle;
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add(Strings.BtnOpen, null, (_, _) => ShowFromTray());
        trayMenu.Items.Add(Strings.BtnSendFile, null, (_, _) => PickAndSendFile());
        trayMenu.Items.Add(Strings.BtnDownloads, null, (_, _) => OpenDownloads());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(Strings.BtnExit, null, (_, _) => ExitApp());
        _tray.ContextMenuStrip = trayMenu;
    }

    private void RebuildUi()
    {
        var oldControls = Controls.Cast<Control>().ToList();
        SuspendLayout();
        Controls.Clear();

        Strings.Apply(_store.Config.Language);
        Theme.Apply(_store.Config.Theme);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Text = $"{Strings.AppTitle} ({_store.Config.DeviceName})";
        if (IsHandleCreated) Theme.ApplyDarkTitleBar(this);
        BuildTrayMenu();

        _devicesPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = !_showingSettings };
        _settingsPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = _showingSettings };

        _discoveredList = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 58,
            IntegralHeight = false
        };
        _pairedList = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 58,
            IntegralHeight = false
        };
        _logBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Theme.ConsoleBg,
            ForeColor = Theme.TextMuted,
            BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 9f),
            Text = string.Join(Environment.NewLine, _logLines)
        };
        if (_logBox.TextLength > 0) _logBox.AppendText(Environment.NewLine);

        _subtitleLabel = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Text = Strings.AppSubtitle(_store.Config.DeviceName)
        };
        _pinLabel = new Label
        {
            Text = _activePin == null ? Strings.PinInactive : Strings.PinActive(_activePin),
            Font = new Font("Segoe UI Semibold", 10f),
            ForeColor = _activePin == null ? Theme.TextMuted : Theme.AccentCyan,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill
        };
        _pinCard = new RoundedCard
        {
            CornerRadius = 8,
            FillColor = Theme.SurfaceAlt,
            BorderColor = _activePin == null ? Theme.Border : Theme.AccentCyan,
            Padding = new Padding(12, 6, 12, 6),
            AutoSize = true,
            Height = 36
        };
        _pinCard.Controls.Add(_pinLabel);

        _ipLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Theme.TextMuted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _relayStatus = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9f),
            ForeColor = Theme.TextMuted,
            TextAlign = ContentAlignment.MiddleRight
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            RowCount = 2,
            ColumnCount = 1,
            Padding = new Padding(18, 14, 18, 16)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Header
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // --- Header (unified with QuickBeam Android, TV Cast, TV Keyboard) ---
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 12)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var tip = new ToolTip();
        if (_showingSettings)
        {
            var backBtn = new IconSquareButton { IconKind = HeaderIconKind.Back, Margin = new Padding(0, 2, 10, 0) };
            tip.SetToolTip(backBtn, Strings.BtnBack);
            backBtn.Click += (_, _) => SwitchTab(false);
            header.Controls.Add(backBtn, 0, 0);

            header.Controls.Add(new Label
            {
                Text = Strings.TabSettings,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI Semibold", 13.5f),
                ForeColor = Theme.Text,
                Margin = new Padding(0, 6, 0, 0)
            }, 1, 0);
        }
        else
        {
            header.Controls.Add(new PictureBox
            {
                Image = _appIcon.ToBitmap(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(40, 40),
                Margin = new Padding(0, 2, 10, 0),
                BackColor = Color.Transparent
            }, 0, 0);

            var titleStack = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                WrapContents = false,
                Margin = new Padding(0),
                BackColor = Color.Transparent
            };
            titleStack.Controls.Add(new Label
            {
                Text = Strings.AppTitle,
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 13.5f),
                ForeColor = Theme.Text,
                Margin = new Padding(0, -2, 0, 0)
            });
            titleStack.Controls.Add(_subtitleLabel);
            header.Controls.Add(titleStack, 1, 0);
        }

        var refreshHeaderBtn = new IconSquareButton
        {
            IconKind = HeaderIconKind.Refresh,
            Visible = !_showingSettings,
            Margin = new Padding(0, 0, 8, 0)
        };
        tip.SetToolTip(refreshHeaderBtn, Strings.BtnRefresh);
        refreshHeaderBtn.Click += async (_, _) => await ManualRefreshAsync();

        _settingsBtn = new IconSquareButton
        {
            IconKind = HeaderIconKind.Settings,
            ShowBadge = _availableUpdate != null,
            Visible = !_showingSettings,
            Margin = new Padding(0, 0, 8, 0)
        };
        tip.SetToolTip(_settingsBtn, Strings.TabSettings);
        _settingsBtn.Click += (_, _) => SwitchTab(true);

        var exitBtn = new IconSquareButton { IconKind = HeaderIconKind.Power, Danger = true };
        tip.SetToolTip(exitBtn, Strings.BtnExit);
        exitBtn.Click += (_, _) => ExitApp();

        var navPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 2, 0, 0),
            BackColor = Theme.Bg
        };
        navPanel.Controls.Add(refreshHeaderBtn);
        navPanel.Controls.Add(_settingsBtn);
        navPanel.Controls.Add(exitBtn);
        header.Controls.Add(navPanel, 2, 0);
        root.Controls.Add(header, 0, 0);

        // --- Pages ---
        var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        BuildDevicesPage();
        BuildSettingsPage();
        contentHost.Controls.Add(_devicesPage);
        contentHost.Controls.Add(_settingsPage);
        root.Controls.Add(contentHost, 0, 1);

        Controls.Add(root);

        RefreshPeers();
        RefreshPaired();
        RefreshIps();
        ResumeLayout(true);

        root.Bounds = ClientRectangle;
        root.PerformLayout();
        PerformLayout();
        Invalidate(true);
        Update();

        foreach (var old in oldControls)
        {
            try { old.Dispose(); } catch { }
        }
    }

    private void SwitchTab(bool showSettings)
    {
        _showingSettings = showSettings;
        RebuildUi();
    }

    private void BuildDevicesPage()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            RowCount = 4,
            ColumnCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, 12),
            BackColor = Theme.Bg
        };
        var sendBtn = Theme.MakeButton(Strings.BtnSendFile, primary: true, icon: HeaderIconKind.Send);
        sendBtn.Margin = new Padding(0, 0, 8, 6);
        sendBtn.Click += (_, _) => PickAndSendFile();

        var pairBtn = Theme.MakeButton(Strings.BtnShowPin, icon: HeaderIconKind.Pin);
        pairBtn.Margin = new Padding(0, 0, 8, 6);
        pairBtn.Click += (_, _) => ShowNewPin();

        var connectBtn = Theme.MakeButton(Strings.BtnPairIp, icon: HeaderIconKind.Link);
        connectBtn.Margin = new Padding(0, 0, 8, 6);
        connectBtn.Click += async (_, _) => await PairManuallyAsync();

        var openDirBtn = Theme.MakeButton(Strings.BtnDownloads, icon: HeaderIconKind.Folder);
        openDirBtn.Margin = new Padding(0, 0, 12, 6);
        openDirBtn.Click += (_, _) => OpenDownloads();

        _pinCard.Margin = new Padding(0, 0, 0, 6);
        actions.Controls.AddRange(new Control[] { sendBtn, pairBtn, connectBtn, openDirBtn, _pinCard });
        layout.Controls.Add(actions, 0, 0);
        layout.SetColumnSpan(actions, 2);

        // Left card: Discovered peers
        var discCard = new RoundedCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 8) };
        var discLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Theme.Surface };
        discLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        discLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        discLayout.Controls.Add(new Label
        {
            Text = Strings.CardDiscovered,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(2, 0, 0, 4)
        }, 0, 0);
        _discoveredList.DrawItem += DrawPeerItem;
        _discoveredList.DoubleClick += async (_, _) => await PairSelectedDiscoveredAsync();
        discLayout.Controls.Add(_discoveredList, 0, 1);
        discCard.Controls.Add(discLayout);
        layout.Controls.Add(discCard, 0, 1);

        // Right card: Paired peers
        var pairedCard = new RoundedCard { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 8) };
        var pairedLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Theme.Surface };
        pairedLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pairedLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pairedLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pairedLayout.Controls.Add(new Label
        {
            Text = Strings.CardPaired,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(2, 0, 0, 4)
        }, 0, 0);
        _pairedList.DrawItem += DrawPairedItem;
        pairedLayout.Controls.Add(_pairedList, 0, 1);

        var rmBtn = new IconSquareButton { IconKind = HeaderIconKind.Trash, Danger = true };
        new ToolTip().SetToolTip(rmBtn, Strings.BtnRemoveSelected);
        rmBtn.Anchor = AnchorStyles.Right;
        rmBtn.Margin = new Padding(0, 8, 0, 0);
        rmBtn.Click += (_, _) => RemoveSelectedPeer();
        pairedLayout.Controls.Add(rmBtn, 0, 2);
        pairedCard.Controls.Add(pairedLayout);
        layout.Controls.Add(pairedCard, 1, 1);

        // Status bar
        var statusBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(2, 2, 2, 2)
        };
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusBar.Controls.Add(_ipLabel, 0, 0);
        _relayStatus.Anchor = AnchorStyles.Right;
        _relayStatus.Margin = new Padding(12, 0, 0, 0);
        statusBar.Controls.Add(_relayStatus, 1, 0);
        layout.Controls.Add(statusBar, 0, 2);
        layout.SetColumnSpan(statusBar, 2);

        // Log card
        var logCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            FillColor = Theme.ConsoleBg,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0)
        };
        var logLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Theme.ConsoleBg };
        logLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        logLayout.Controls.Add(new Label
        {
            Text = Strings.CardLog,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9f),
            ForeColor = Theme.TextMuted,
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 0);
        logLayout.Controls.Add(_logBox, 0, 1);
        logCard.Controls.Add(logLayout);
        layout.Controls.Add(logCard, 0, 3);
        layout.SetColumnSpan(logCard, 2);

        _devicesPage.Controls.Add(layout);
    }

    private void BuildSettingsPage()
    {
        _settingsPage.AutoScroll = true;
        _settingsPage.Padding = new Padding(0, 0, 4, 8);

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = Theme.Bg
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // --- Card 1: General & Network ---
        var genCard = new RoundedCard { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(20, 16, 20, 14), Margin = new Padding(0, 0, 0, 12) };
        var genGrid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface };
        genGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        genGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        genGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var genTitle = new Label
        {
            Text = Strings.SectionGeneral,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(0, 0, 0, 10)
        };
        genGrid.Controls.Add(genTitle, 0, 0);
        genGrid.SetColumnSpan(genTitle, 2);

        _nameBox = new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f), BackColor = Theme.ConsoleBg, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Text = _store.Config.DeviceName };
        _dirBox = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Font = new Font("Segoe UI", 10f), BackColor = Theme.ConsoleBg, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Text = _store.Config.DownloadDir };
        _relayBox = new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f), BackColor = Theme.ConsoleBg, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, PlaceholderText = Strings.SettingRelayPlaceholder, Text = _store.Config.RelayUrl };

        AddSettingRow(genGrid, 1, Strings.SettingName, _nameBox);
        var dirRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, BackColor = Theme.Surface, Margin = new Padding(0) };
        dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _dirBox.Margin = new Padding(0, 4, 10, 0);
        var browseBtn = Theme.MakeButton(Strings.BtnBrowse, onCard: true, icon: HeaderIconKind.Folder, minWidth: 112);
        browseBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _dirBox.Text };
            if (dlg.ShowDialog(this) == DialogResult.OK) _dirBox.Text = dlg.SelectedPath;
        };
        dirRow.Controls.Add(_dirBox, 0, 0);
        dirRow.Controls.Add(browseBtn, 1, 0);
        AddSettingRow(genGrid, 2, Strings.SettingDir, dirRow);
        AddSettingRow(genGrid, 3, Strings.SettingRelay, _relayBox);
        genCard.Controls.Add(genGrid);
        stack.Controls.Add(genCard);

        // --- Card 2: Appearance & Language (pill segmented selectors instead of ugly white ComboBox) ---
        var appCard = new RoundedCard { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(20, 16, 20, 14), Margin = new Padding(0, 0, 0, 12) };
        var appGrid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface };
        appGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        appGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        appGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var appTitle = new Label
        {
            Text = Strings.SectionAppearance,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(0, 0, 0, 10)
        };
        appGrid.Controls.Add(appTitle, 0, 0);
        appGrid.SetColumnSpan(appTitle, 2);

        _langButtons.Clear();
        var langFlow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Theme.Surface };
        foreach (var (key, label) in new[] { ("system", Strings.OptionSystem), ("en", "English"), ("ru", "Русский") })
        {
            var b = Theme.MakeButton(label, softSelected: _selectedLang == key, onCard: true, minWidth: 108);
            b.Height = 38;
            b.Margin = new Padding(0, 0, 8, 4);
            b.Click += (_, _) => { _selectedLang = key; RefreshPillSelection(_langButtons, key); };
            _langButtons.Add((key, b));
            langFlow.Controls.Add(b);
        }
        AddSettingRow(appGrid, 1, Strings.SettingLanguage, langFlow);

        _themeButtons.Clear();
        var themeFlow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Theme.Surface };
        foreach (var (key, label) in new[] { ("system", Strings.OptionThemeSystem), ("light", Strings.OptionThemeLight), ("dark", Strings.OptionThemeDark) })
        {
            var b = Theme.MakeButton(label, softSelected: _selectedTheme == key, onCard: true, minWidth: 108);
            b.Height = 38;
            b.Margin = new Padding(0, 0, 8, 4);
            b.Click += (_, _) => { _selectedTheme = key; RefreshPillSelection(_themeButtons, key); };
            _themeButtons.Add((key, b));
            themeFlow.Controls.Add(b);
        }
        AddSettingRow(appGrid, 2, Strings.SettingTheme, themeFlow);
        appCard.Controls.Add(appGrid);
        stack.Controls.Add(appCard);

        // --- Card 3: Windows Integration ---
        var intCard = new RoundedCard { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(20, 16, 20, 16), Margin = new Padding(0, 0, 0, 12) };
        var intFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Surface };
        intFlow.Controls.Add(new Label
        {
            Text = Strings.SectionIntegration,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(0, 0, 0, 8)
        });
        _contextMenuChk = new CheckBox { Text = Strings.SettingContextMenu, AutoSize = true, MaximumSize = new Size(680, 0), Font = new Font("Segoe UI", 9.5f), ForeColor = Theme.Text, Checked = ExplorerIntegration.IsContextMenuRegistered(), Margin = new Padding(0, 2, 0, 6) };
        _autostartChk = new CheckBox { Text = Strings.SettingAutostart, AutoSize = true, MaximumSize = new Size(680, 0), Font = new Font("Segoe UI", 9.5f), ForeColor = Theme.Text, Checked = ExplorerIntegration.IsAutostartEnabled(), Margin = new Padding(0, 2, 0, 2) };
        intFlow.Controls.Add(_contextMenuChk);
        intFlow.Controls.Add(_autostartChk);
        intCard.Controls.Add(intFlow);
        stack.Controls.Add(intCard);

        // --- Card 4: Updates & About (only place updates are displayed) ---
        var updCard = new RoundedCard { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(20, 16, 20, 16), Margin = new Padding(0, 0, 0, 14) };
        var updGrid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface };
        updGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        updGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var curVer = UpdateChecker.GetCurrentVersion().ToString(3);
        updGrid.Controls.Add(new Label
        {
            Text = Strings.SectionUpdates,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(0, 0, 12, 10)
        }, 0, 0);
        updGrid.Controls.Add(new Label
        {
            Text = Strings.VersionLabel($"v{curVer}"),
            AutoSize = true,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 2, 0, 10)
        }, 1, 0);

        int updRow = 1;
        updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _updateBtn = Theme.MakeButton(
            _downloadingUpdate ? Strings.UpdateDownloading(0)
                : _availableUpdate != null ? Strings.UpdateAvailable(_availableUpdate.LatestTag) : "",
            success: true,
            icon: HeaderIconKind.Download,
            minWidth: 220);
        _updateBtn.Dock = DockStyle.Fill;
        _updateBtn.Height = 40;
        _updateBtn.Visible = _availableUpdate != null;
        _updateBtn.Enabled = !_downloadingUpdate;
        _updateBtn.Margin = new Padding(0, 0, 0, 8);
        _updateBtn.Click += async (_, _) => await DownloadAndInstallUpdateAsync();
        updGrid.Controls.Add(_updateBtn, 0, updRow);
        updGrid.SetColumnSpan(_updateBtn, 2);
        updRow++;

        updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _checkUpdateBtn = Theme.MakeButton(_checkingUpdates ? Strings.CheckingUpdates : Strings.CheckUpdates, onCard: true, icon: HeaderIconKind.Refresh, minWidth: 200);
        _checkUpdateBtn.Dock = DockStyle.Fill;
        _checkUpdateBtn.Height = 40;
        _checkUpdateBtn.Enabled = !_checkingUpdates;
        _checkUpdateBtn.Margin = new Padding(0, 0, 0, 4);
        _checkUpdateBtn.Click += async (_, _) => await CheckForUpdatesAsync(force: true, showUpToDate: true);
        updGrid.Controls.Add(_checkUpdateBtn, 0, updRow);
        updGrid.SetColumnSpan(_checkUpdateBtn, 2);
        updRow++;

        updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _updateStatusLabel = new Label
        {
            Text = _updateStatusText,
            AutoSize = true,
            Font = new Font("Segoe UI", 9f),
            ForeColor = _updateStatusIsError ? Theme.DangerText : Theme.Success,
            Margin = new Padding(0, 4, 0, 0)
        };
        updGrid.Controls.Add(_updateStatusLabel, 0, updRow);
        updGrid.SetColumnSpan(_updateStatusLabel, 2);

        updCard.Controls.Add(updGrid);
        stack.Controls.Add(updCard);

        // --- Save Bar ---
        var saveRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 8) };
        var saveBtn = Theme.MakeButton(Strings.BtnSaveSettings, primary: true, icon: HeaderIconKind.Check, minWidth: 190);
        saveBtn.Click += (_, _) => SaveSettings();
        _settingsSavedLabel = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 9.5f), ForeColor = Theme.Success, Text = "", Margin = new Padding(14, 9, 0, 0) };
        saveRow.Controls.Add(saveBtn);
        saveRow.Controls.Add(_settingsSavedLabel);
        stack.Controls.Add(saveRow);

        _settingsPage.Controls.Add(stack);
    }

    private static void RefreshPillSelection(List<(string Key, RoundedButton Btn)> items, string selectedKey)
    {
        foreach (var (key, btn) in items)
        {
            bool active = string.Equals(key, selectedKey, StringComparison.OrdinalIgnoreCase);
            btn.BaseColor = active ? Theme.SoftSelectedBg : Theme.SurfaceAlt;
            btn.HoverColor = active ? Theme.SoftSelectedHover : Theme.ButtonHover;
            btn.BorderColor = active ? Theme.SoftSelectedBorder : Theme.Border;
            btn.BorderThickness = active ? 1.5f : 1f;
            btn.ForeColor = active ? Theme.SoftSelectedText : Theme.Text;
            btn.Invalidate();
        }
    }

    private static void AddSettingRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 8, 12, 10)
        }, 0, row);
        control.Margin = new Padding(0, 4, 0, 10);
        panel.Controls.Add(control, 1, row);
    }

    private void DrawPeerItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _discoveredList.Items.Count) return;
        if (_discoveredList.Items[e.Index] is not DiscoveredPeer p) return;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        DrawListRow(e.Graphics, e.Bounds, selected,
            badge: p.ViaRelay ? "RELAY" : "LAN",
            badgeColor: p.ViaRelay ? Theme.AccentCyan : Theme.Success,
            title: $"{p.Name}  ({p.Platform})",
            subtitle: p.ViaRelay ? Strings.PeerRelaySub : Strings.PeerLanSub(p.Address, p.Port));
    }

    private void DrawPairedItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _pairedList.Items.Count) return;
        if (_pairedList.Items[e.Index] is not PairedPeer p) return;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        DrawListRow(e.Graphics, e.Bounds, selected,
            badge: p.Platform.ToUpperInvariant(),
            badgeColor: Theme.PrimaryHover,
            title: p.Name,
            subtitle: string.IsNullOrWhiteSpace(p.LastAddress) ? Strings.PairedWaiting : Strings.PairedLastIp(p.LastAddress, p.LastPort));
    }

    private static void DrawListRow(Graphics g, Rectangle bounds, bool selected, string badge, Color badgeColor, string title, string subtitle)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Theme.Surface))
            g.FillRectangle(bg, bounds);

        var inner = new Rectangle(bounds.X + 2, bounds.Y + 3, bounds.Width - 4, bounds.Height - 6);
        if (selected)
        {
            using var path = Theme.RoundedRect(inner, 8);
            using var sel = new SolidBrush(Theme.SelectBg);
            g.FillPath(sel, path);
        }

        using var badgeFont = new Font("Segoe UI Semibold", 7.5f);
        var badgeSize = TextRenderer.MeasureText(badge, badgeFont);
        int badgeW = Math.Max(56, badgeSize.Width + 16);
        int badgeH = Math.Max(22, badgeSize.Height + 6);
        var badgeRect = new Rectangle(inner.X + 10, inner.Y + (inner.Height - badgeH) / 2, badgeW, badgeH);
        using (var bPath = Theme.RoundedRect(badgeRect, 6))
        using (var bFill = new SolidBrush(Color.FromArgb(40, badgeColor)))
        using (var bBorder = new Pen(badgeColor, 1f))
        {
            g.FillPath(bFill, bPath);
            g.DrawPath(bBorder, bPath);
        }
        TextRenderer.DrawText(g, badge, badgeFont, badgeRect, badgeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

        var textX = badgeRect.Right + 12;
        using var titleFont = new Font("Segoe UI Semibold", 9.5f);
        using var subFont = new Font("Segoe UI", 8.2f);
        int titleH = TextRenderer.MeasureText("Ay", titleFont).Height + 2;
        int subH = TextRenderer.MeasureText("Ay", subFont).Height + 2;
        int startY = inner.Y + Math.Max(2, (inner.Height - (titleH + subH)) / 2);

        TextRenderer.DrawText(g, title, titleFont,
            new Rectangle(textX, startY, inner.Right - textX - 8, titleH), Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, subtitle, subFont,
            new Rectangle(textX, startY + titleH, inner.Right - textX - 8, subH), Theme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private void HookEvents()
    {
        _discovery.PeersChanged += () => SafeUi(RefreshPeers);
        _relay.StatusChanged += () => SafeUi(() => { RefreshPeers(); RefreshIps(); });
        _relay.LogMessage += msg => SafeUi(() => AppendLog(msg));
        _relay.FileReceived += (peer, path, size) => SafeUi(() => OnFileReceived(peer, path, size));

        _server.LogMessage += msg => SafeUi(() => AppendLog(msg));
        _server.PeerPaired += peer => SafeUi(() =>
        {
            _activePin = null;
            _pinLabel.Text = Strings.PinInactive;
            _pinLabel.ForeColor = Theme.TextMuted;
            _pinCard.BorderColor = Theme.Border;
            _pinCard.Invalidate();
            if (!string.IsNullOrWhiteSpace(peer.LastAddress))
                _discovery.MarkPeerSeen(peer.Id, peer.Name, peer.Platform, peer.LastAddress, peer.LastPort);
            RefreshPeers();
            RefreshPaired();
            _tray.ShowBalloonTip(3000, "QuickBeam", Strings.TrayPaired(peer.Name), ToolTipIcon.Info);
        });
        _server.FileReceived += (peer, path, size) => SafeUi(() => OnFileReceived(peer, path, size));
    }

    private async Task CheckForUpdatesAsync(bool force = false, bool showUpToDate = false)
    {
        if (_checkingUpdates) return;
        if (!force && (DateTime.UtcNow - _lastUpdateCheckUtc).TotalMinutes < 15) return;

        _checkingUpdates = true;
        _lastUpdateCheckUtc = DateTime.UtcNow;
        if (showUpToDate)
        {
            SafeUi(() =>
            {
                if (_checkUpdateBtn != null && !_checkUpdateBtn.IsDisposed)
                {
                    _checkUpdateBtn.Enabled = false;
                    _checkUpdateBtn.Text = Strings.CheckingUpdates;
                }
                if (_updateStatusLabel != null && !_updateStatusLabel.IsDisposed)
                {
                    _updateStatusIsError = false;
                    _updateStatusLabel.Text = "";
                }
            });
        }

        try
        {
            var info = await UpdateChecker.CheckAsync();
            SafeUi(() =>
            {
                if (_checkUpdateBtn != null && !_checkUpdateBtn.IsDisposed)
                {
                    _checkUpdateBtn.Enabled = true;
                    _checkUpdateBtn.Text = Strings.CheckUpdates;
                }

                if (info != null)
                {
                    _availableUpdate = info;
                    _updateStatusText = "";
                    _updateStatusIsError = false;
                    if (_settingsBtn != null && !_settingsBtn.IsDisposed)
                    {
                        _settingsBtn.ShowBadge = true;
                        _settingsBtn.Invalidate();
                    }
                    if (!_downloadingUpdate && _updateBtn != null && !_updateBtn.IsDisposed)
                    {
                        _updateBtn.Text = Strings.UpdateAvailable(info.LatestTag);
                        _updateBtn.Visible = true;
                        _updateBtn.Invalidate();
                    }
                    if (_updateStatusLabel != null && !_updateStatusLabel.IsDisposed)
                        _updateStatusLabel.Text = _updateStatusText;
                }
                else if (showUpToDate)
                {
                    var cur = $"v{UpdateChecker.GetCurrentVersion().ToString(3)}";
                    _updateStatusText = Strings.UpToDate(cur);
                    _updateStatusIsError = false;
                    if (_updateStatusLabel != null && !_updateStatusLabel.IsDisposed)
                    {
                        _updateStatusLabel.ForeColor = Theme.Success;
                        _updateStatusLabel.Text = _updateStatusText;
                    }
                }
            });
        }
        finally
        {
            _checkingUpdates = false;
        }
    }

    private async Task DownloadAndInstallUpdateAsync()
    {
        if (_availableUpdate == null || _downloadingUpdate) return;
        var info = _availableUpdate;
        if (!info.DownloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            Process.Start(new ProcessStartInfo(info.ReleasePageUrl) { UseShellExecute = true });
            return;
        }

        _downloadingUpdate = true;
        if (_updateBtn != null && !_updateBtn.IsDisposed)
        {
            _updateBtn.Enabled = false;
            _updateBtn.Text = Strings.UpdateDownloading(0);
        }
        try
        {
            var path = await UpdateChecker.DownloadInstallerAsync(info, pct =>
                SafeUi(() =>
                {
                    if (_updateBtn != null && !_updateBtn.IsDisposed)
                    {
                        _updateBtn.Text = Strings.UpdateDownloading(pct);
                        _updateBtn.Invalidate();
                    }
                }));

            Process.Start(new ProcessStartInfo(path, "/CLOSEAPPLICATIONS") { UseShellExecute = true });
            ExitApp();
        }
        catch (Exception ex)
        {
            _downloadingUpdate = false;
            SafeUi(() =>
            {
                if (_updateBtn != null && !_updateBtn.IsDisposed)
                {
                    _updateBtn.Enabled = true;
                    _updateBtn.Text = Strings.UpdateAvailable(info.LatestTag);
                    _updateBtn.Invalidate();
                }
                _updateStatusText = Strings.UpdateFailed(ex.Message);
                _updateStatusIsError = true;
                if (_updateStatusLabel != null && !_updateStatusLabel.IsDisposed)
                {
                    _updateStatusLabel.ForeColor = Theme.DangerText;
                    _updateStatusLabel.Text = _updateStatusText;
                }
                MessageBox.Show(this, Strings.UpdateFailed(ex.Message), "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Error);
            });
        }
    }

    private void OnFileReceived(string peerName, string savedPath, long size)
    {
        _tray.ShowBalloonTip(
            4000,
            Strings.TrayReceivedTitle,
            Strings.TrayReceivedBody(Path.GetFileName(savedPath), TransferServer.FormatBytes(size), peerName),
            ToolTipIcon.Info);
    }

    private void ShowNewPin()
    {
        _activePin = _pairing.StartPairing(TimeSpan.FromMinutes(3));
        _pinLabel.Text = Strings.PinActive(_activePin);
        _pinLabel.ForeColor = Theme.AccentCyan;
        _pinCard.BorderColor = Theme.AccentCyan;
        _pinCard.Invalidate();
        AppendLog(Strings.LogPairingEnabled(_activePin));
    }

    private void RefreshIps()
    {
        var ips = DiscoveryService.GetLocalIpAddresses();
        var ipText = ips.Count > 0 ? string.Join("  •  ", ips.Take(4)) : Strings.NoNetwork;
        _ipLabel.Text = Strings.IpLabel(ipText, _store.Config.Port);

        if (string.IsNullOrWhiteSpace(_store.Config.RelayUrl))
        {
            _relayStatus.Text = Strings.RelayOff;
            _relayStatus.ForeColor = Theme.TextMuted;
        }
        else if (_relay.IsConnected)
        {
            _relayStatus.Text = Strings.RelayOn;
            _relayStatus.ForeColor = Theme.Success;
        }
        else
        {
            _relayStatus.Text = Strings.RelayReconnecting;
            _relayStatus.ForeColor = Theme.Warning;
        }
    }

    private void RefreshPeers()
    {
        var peers = _discovery.GetPeers().Concat(_relay.GetPeers()).ToList();
        _discoveredList.BeginUpdate();
        _discoveredList.Items.Clear();
        foreach (var p in peers)
            _discoveredList.Items.Add(p);
        _discoveredList.EndUpdate();
    }

    private void RefreshPaired()
    {
        _pairedList.BeginUpdate();
        _pairedList.Items.Clear();
        foreach (var p in _store.Config.Peers)
            _pairedList.Items.Add(p);
        _pairedList.EndUpdate();
    }

    private async Task PairSelectedDiscoveredAsync()
    {
        if (_discoveredList.SelectedItem is not DiscoveredPeer peer) return;
        if (peer.ViaRelay)
        {
            MessageBox.Show(this, Strings.PairRelayHint, "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        await PromptAndPairAsync(peer.Address, peer.Port);
    }

    private async Task PairManuallyAsync()
    {
        using var dlg = CreateStyledDialog(Strings.PairIpTitle, 400, 190);
        var box = new TextBox
        {
            Left = 20, Top = 48, Width = 344,
            PlaceholderText = "192.168.1.15:45679",
            Font = new Font("Segoe UI", 10.5f),
            BackColor = Theme.ConsoleBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle
        };
        var ok = Theme.MakeButton(Strings.BtnNext, primary: true, minWidth: 110);
        ok.Left = 254; ok.Top = 98;
        ok.DialogResult = DialogResult.OK;

        dlg.Controls.Add(new Label { Text = Strings.PairIpPrompt, Left = 20, Top = 20, AutoSize = true, ForeColor = Theme.TextMuted });
        dlg.Controls.Add(box);
        dlg.Controls.Add(ok);
        dlg.AcceptButton = ok;

        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var raw = box.Text.Trim();
        if (string.IsNullOrEmpty(raw)) return;
        var parts = raw.Split(':');
        var host = parts[0].Trim();
        int port = parts.Length > 1 && int.TryParse(parts[1], out var p) ? p : Protocol.TransferPort;
        await PromptAndPairAsync(host, port);
    }

    private async Task PromptAndPairAsync(string host, int port)
    {
        using var dlg = CreateStyledDialog(Strings.EnterPinTitle, 360, 195);
        var pinBox = new TextBox
        {
            Left = 20, Top = 48, Width = 304, MaxLength = 6,
            Font = new Font("Segoe UI Semibold", 14f),
            BackColor = Theme.ConsoleBg,
            ForeColor = Theme.AccentCyan,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center
        };
        var ok = Theme.MakeButton(Strings.BtnPair, primary: true, minWidth: 120);
        ok.Left = 204; ok.Top = 102;
        ok.DialogResult = DialogResult.OK;

        dlg.Controls.Add(new Label { Text = Strings.EnterPinPrompt(host), Left = 20, Top = 20, AutoSize = true, ForeColor = Theme.TextMuted });
        dlg.Controls.Add(pinBox);
        dlg.Controls.Add(ok);
        dlg.AcceptButton = ok;

        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var pin = pinBox.Text.Trim();
        if (pin.Length != 6)
        {
            MessageBox.Show(this, Strings.PinMustBe6, "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            AppendLog(Strings.LogPairing(host, port));
            var peer = await _client.PairAsync(host, port, pin, CancellationToken.None);
            _discovery.MarkPeerSeen(peer.Id, peer.Name, peer.Platform, host, port);
            RefreshPeers();
            RefreshPaired();
            AppendLog(Strings.LogPaired(peer.Name));
            MessageBox.Show(this, Strings.PairSuccess(peer.Name), "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendLog(Strings.LogPairError(ex.Message));
            MessageBox.Show(this, Strings.PairFailed(ex.Message), "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Form CreateStyledDialog(string title, int width, int height)
    {
        var dlg = new Form
        {
            Text = title,
            Width = width,
            Height = height,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9.5f),
            Icon = _appIcon
        };
        dlg.HandleCreated += (_, _) => Theme.ApplyDarkTitleBar(dlg);
        return dlg;
    }

    private void RemoveSelectedPeer()
    {
        if (_pairedList.SelectedItem is not PairedPeer peer) return;
        _store.RemovePeer(peer.Id);
        RefreshPaired();
        AppendLog(Strings.LogRemoved(peer.Name));
    }

    public void OpenSendDialog(string[] files)
    {
        var valid = files.Where(File.Exists).ToArray();
        if (valid.Length == 0) return;
        using var dlg = new SendDialog(_store, _discovery, _client, _relay, valid);
        dlg.ShowDialog(this);
    }

    private void PickAndSendFile()
    {
        using var dlg = new OpenFileDialog { Multiselect = true, Title = Strings.PickFilesTitle };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            OpenSendDialog(dlg.FileNames);
    }

    private void OpenDownloads()
    {
        Directory.CreateDirectory(_store.Config.DownloadDir);
        Process.Start(new ProcessStartInfo("explorer.exe", _store.Config.DownloadDir) { UseShellExecute = true });
    }

    private void SaveSettings()
    {
        _store.Config.DeviceName = string.IsNullOrWhiteSpace(_nameBox.Text) ? Environment.MachineName : _nameBox.Text.Trim();
        _store.Config.DownloadDir = string.IsNullOrWhiteSpace(_dirBox.Text) ? ConfigStore.GetDefaultDownloadDir() : _dirBox.Text.Trim();
        _store.Config.RelayUrl = _relayBox.Text.Trim();
        _store.Config.Language = _selectedLang;
        _store.Config.Theme = _selectedTheme;
        _store.Save();

        try
        {
            if (_contextMenuChk.Checked) ExplorerIntegration.RegisterContextMenu();
            else ExplorerIntegration.UnregisterContextMenu();
        }
        catch (Exception ex) { AppendLog($"Explorer menu error: {ex.Message}"); }

        try { ExplorerIntegration.SetAutostart(_autostartChk.Checked); }
        catch (Exception ex) { AppendLog($"Autostart error: {ex.Message}"); }

        _relay.Restart();
        AppendLog(Strings.LogSaved);
        BeginInvoke(() =>
        {
            if (IsDisposed || IsExiting) return;
            RebuildUi();
            _settingsSavedLabel.Text = Strings.BtnSaved;
        });
    }

    private async Task ManualRefreshAsync()
    {
        AppendLog(Strings.LogRefreshing);
        await _discovery.RefreshNowAsync(_client);
        _ = CheckForUpdatesAsync(force: true);
        RefreshPeers();
        RefreshPaired();
        RefreshIps();
        int found = _discovery.GetPeers().Count + _relay.GetPeers().Count;
        int paired = _store.Config.Peers.Count;
        var msg = Strings.RefreshedMsg(found, paired);
        AppendLog(msg);
        MessageBox.Show(this, msg, "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AppendLog(string msg)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        _logLines.Add(line);
        if (_logLines.Count > 300) _logLines.RemoveAt(0);
        if (_logBox != null && !_logBox.IsDisposed)
            _logBox.AppendText(line + Environment.NewLine);
    }

    private void SafeUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); } catch { }
    }

    public void ShowFromTray()
    {
        if (IsExiting || IsDisposed) return;
        _startHidden = false;
        // Do NOT toggle ShowInTaskbar here — toggling it recreates the Win32 HWND,
        // which causes flickering/reopening and resets window bounds under PerMonitorV2 DPI.
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        if (!Visible)
            Show();
        if (Width < MinimumSize.Width || Height < MinimumSize.Height)
        {
            Size = new Size(Math.Max(_lastNormalSize.Width, 920), Math.Max(_lastNormalSize.Height, 680));
            CenterToScreen();
        }
        BringToFront();
        Activate();
        _ = CheckForUpdatesAsync(force: false);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && !IsExiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (WindowState == FormWindowState.Normal && Width >= MinimumSize.Width && Height >= MinimumSize.Height)
                _lastNormalSize = Size;
            // Hide() automatically removes the window from the taskbar without calling RecreateHandle().
            Hide();
            return;
        }
        try { _updateTimer.Stop(); _updateTimer.Dispose(); } catch { }
        try { _tray.Visible = false; _tray.Dispose(); } catch { }
        base.OnFormClosing(e);
    }

    private void ExitApp()
    {
        if (IsExiting) return;
        IsExiting = true;
        _allowClose = true;
        try { _updateTimer.Stop(); _updateTimer.Dispose(); } catch { }
        try { _tray.Visible = false; _tray.Dispose(); } catch { }
        try { Hide(); } catch { }
        try { _relay.Stop(); } catch { }
        try { _discovery.Stop(); } catch { }
        try { _server.Stop(); } catch { }
        Environment.Exit(0);
    }
}
