#if BUILD_ADMIN
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private TextBlock? _lblObscuraStatus;
    private TextBlock? _lblObscuraServerBadge;
    private TextBox? _txtObscuraUrl;
    private ComboBox? _cmbObscuraDumpMode;
    private ComboBox? _cmbObscuraWait;
    private TextBox? _txtObscuraTimeout;
    private TextBox? _txtObscuraSelector;
    private TextBox? _txtObscuraEval;
    private CheckBox? _chkObscuraAllowLocal;
    private TextBox? _txtObscuraOutput;
    private Image? _imgObscuraPreview;
    private TextBlock? _lblObscuraPreviewHint;
    private string? _lastObscuraScreenshotPath;

    private TextBox? _txtObscuraScrapeUrls;
    private TextBox? _txtObscuraScrapeConcurrency;
    private ComboBox? _cmbObscuraScrapeFmt;
    private TextBox? _txtObscuraScrapeEval;
    private TextBox? _txtObscuraScrapeOut;

    private TextBox? _txtObscuraCdpPort;
    private TextBox? _txtObscuraCdpWorkers;
    private TextBox? _txtObscuraMcpPort;
    private TextBox? _txtObscuraServerLog;

    private readonly Dictionary<int, Wpf.Ui.Controls.Button> _obscuraTabBtns = [];
    private ContentControl? _obscuraTabHost;
    private UIElement? _obscuraFetchTab;
    private UIElement? _obscuraScrapeTab;
    private UIElement? _obscuraCdpTab;
    private UIElement? _obscuraMcpTab;
    private int _obscuraActiveTab;

    public UIElement BuildObscuraStudioView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualObscuraStudioContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Obscura Headless Browser & CDP Studio", ShowContent));
        }
        else
        {
            ShowContent();
        }

        AdminAuthService.Instance.AdminModeChanged += (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("Obscura Headless Browser & CDP Studio", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualObscuraStudioContent()
    {
        var mainGrid = new Grid { Margin = new Thickness(0, 0, 8, 0) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Top Header Card
        var headerCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var headerStack = new StackPanel();
        var topDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        var actions = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnInstall = MakeObscuraBtn("⬇ Install / Repair Engine", ButtonTone.M3Tonal, async () => await InstallObscuraFromUiAsync());
        var btnStartCdp = MakeObscuraBtn("🔌 Start CDP (:9222)", ButtonTone.M3Filled, () => ToggleCdpServerFromUi(start: true));
        var btnStartMcp = MakeObscuraBtn("🤖 Start MCP (:8080)", ButtonTone.M3Tonal, () => ToggleMcpServerFromUi(start: true));
        var btnStopAll = MakeObscuraBtn("⏹ Stop Servers", ButtonTone.M3DangerTonal, () =>
        {
            ObscuraService.Instance.StopAllServers();
            RefreshObscuraStatusBanner();
        });
        actions.Children.Add(btnInstall);
        actions.Children.Add(btnStartCdp);
        actions.Children.Add(btnStartMcp);
        actions.Children.Add(btnStopAll);
        DockPanel.SetDock(actions, Dock.Right);
        topDock.Children.Add(actions);

        var titleCol = new StackPanel();
        var titleRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock
        {
            Text = "🕸️ OBSCURA HEADLESS BROWSER, CDP & MCP STUDIO",
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        _lblObscuraStatus = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        titleRow.Children.Add(_lblObscuraStatus);

        _lblObscuraServerBadge = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = InfoText,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(_lblObscuraServerBadge);

        titleCol.Children.Add(titleRow);
        titleCol.Children.Add(new TextBlock
        {
            Text = "Chromium-free V8 web engine (h4ckf0r0day/obscura, Apache-2.0): JS rendering, Markdown/HTML capture, PNG screenshots, Playwright CDP & AI MCP server.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0)
        });
        topDock.Children.Add(titleCol);
        headerStack.Children.Add(topDock);

        // Tab Switcher Row
        var tabRow = new WrapPanel { Orientation = Orientation.Horizontal };
        AddObscuraTabBtn(tabRow, 0, "🌐 Fetch, Eval & Screenshot");
        AddObscuraTabBtn(tabRow, 1, "⚡ Parallel Batch Scraper");
        AddObscuraTabBtn(tabRow, 2, "🔌 CDP & Playwright Server");
        AddObscuraTabBtn(tabRow, 3, "🤖 AI MCP Bridge");
        headerStack.Children.Add(tabRow);

        headerCard.Content = headerStack;
        Grid.SetRow(headerCard, 0);
        mainGrid.Children.Add(headerCard);

        _obscuraTabHost = new ContentControl();
        Grid.SetRow(_obscuraTabHost, 1);
        mainGrid.Children.Add(_obscuraTabHost);

        ObscuraService.Instance.ServerLogReceived -= OnObscuraServerLog;
        ObscuraService.Instance.ServerLogReceived += OnObscuraServerLog;

        SwitchObscuraTab(0);
        RefreshObscuraStatusBanner();
        return mainGrid;
    }

    private void OnObscuraServerLog(string line)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_txtObscuraServerLog == null) return;
            _txtObscuraServerLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
            _txtObscuraServerLog.ScrollToEnd();
        });
    }

    private void RefreshObscuraStatusBanner()
    {
        string? bin = ObscuraService.FindObscuraBinary();
        string ver = ObscuraService.GetInstalledVersion();

        if (_lblObscuraStatus != null)
        {
            _lblObscuraStatus.Text = bin != null ? $"🟢 ENGINE READY ({ver})" : "🟠 NOT INSTALLED";
            _lblObscuraStatus.Foreground = bin != null ? SuccessText : WarningText;
        }

        if (_lblObscuraServerBadge != null)
        {
            var svc = ObscuraService.Instance;
            var active = new List<string>();
            if (svc.IsCdpServerRunning) active.Add($"CDP ws://127.0.0.1:{svc.ActiveCdpPort}");
            if (svc.IsMcpServerRunning) active.Add($"MCP http://127.0.0.1:{svc.ActiveMcpPort}/mcp");
            _lblObscuraServerBadge.Text = active.Count > 0 ? "• " + string.Join(" | ", active) : "• Servers Idle";
        }
    }

    private void AddObscuraTabBtn(Panel parent, int idx, string text)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = text,
            Height = 32,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => SwitchObscuraTab(idx);
        _obscuraTabBtns[idx] = btn;
        parent.Children.Add(btn);
    }

    private void SwitchObscuraTab(int idx)
    {
        _obscuraActiveTab = idx;
        foreach (var kvp in _obscuraTabBtns)
        {
            SvllThemeEngine.ApplySemanticButtonTint(
                kvp.Value,
                kvp.Key == idx ? ButtonTone.M3Filled : ButtonTone.M3Outlined,
                IsDarkMode);
        }

        if (_obscuraTabHost == null) return;
        _obscuraTabHost.Content = idx switch
        {
            0 => _obscuraFetchTab ??= BuildObscuraFetchTab(),
            1 => _obscuraScrapeTab ??= BuildObscuraScrapeTab(),
            2 => _obscuraCdpTab ??= BuildObscuraCdpTab(),
            3 => _obscuraMcpTab ??= BuildObscuraMcpTab(),
            _ => _obscuraFetchTab ??= BuildObscuraFetchTab()
        };
    }

    // -------------------------------------------------------------------------
    // TAB 0: FETCH, RENDER, EVALUATE & SCREENSHOT
    // -------------------------------------------------------------------------

    private UIElement BuildObscuraFetchTab()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var ctrlCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var stack = new StackPanel();

        var urlGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _txtObscuraUrl = new TextBox
        {
            Text = "https://example.com",
            Height = 36,
            FontSize = 12.5,
            Padding = new Thickness(10, 4, 10, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(_txtObscuraUrl, 0);
        urlGrid.Children.Add(_txtObscuraUrl);

        var runBtns = new StackPanel { Orientation = Orientation.Horizontal };
        runBtns.Children.Add(MakeObscuraBtn("▶ Fetch & Dump", ButtonTone.M3Filled, async () => await ExecuteObscuraFetchAsync(captureScreenshot: false)));
        runBtns.Children.Add(MakeObscuraBtn("📸 Render + Screenshot", ButtonTone.M3Tonal, async () => await ExecuteObscuraFetchAsync(captureScreenshot: true)));
        runBtns.Children.Add(MakeObscuraBtn("💾 Save Output", ButtonTone.M3Outlined, () => SaveObscuraOutputToFile()));
        Grid.SetColumn(runBtns, 1);
        urlGrid.Children.Add(runBtns);
        stack.Children.Add(urlGrid);

        var optRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _cmbObscuraDumpMode = new ComboBox
        {
            Width = 155,
            Height = 36,
            SelectedIndex = 0,
            Margin = new Thickness(0, 0, 8, 4),
            ItemsSource = new[] { "Markdown", "Readable Text", "Rendered HTML", "Page Links", "Sub-Assets (NDJSON)", "Raw Original" }
        };
        _cmbObscuraWait = new ComboBox
        {
            Width = 165,
            Height = 36,
            SelectedIndex = 0,
            Margin = new Thickness(0, 0, 8, 4),
            ItemsSource = new[] { "Wait: load", "Wait: domcontentloaded", "Wait: networkidle0" }
        };
        _txtObscuraTimeout = new TextBox { Text = "30", Width = 64, Height = 36, FontSize = 12, ToolTip = "Navigation timeout (seconds)", Margin = new Thickness(0, 0, 8, 4) };
        _txtObscuraSelector = new TextBox { Width = 170, Height = 36, FontSize = 12, ToolTip = "Optional CSS selector wait target (e.g. main, #app)", Margin = new Thickness(0, 0, 8, 4) };
        _txtObscuraEval = new TextBox { Width = 220, Height = 36, FontSize = 12, ToolTip = "Optional JS --eval expression (e.g. document.title)", Margin = new Thickness(0, 0, 10, 4) };
        _chkObscuraAllowLocal = new CheckBox
        {
            Content = "Allow LAN/Localhost (--allow-private-network)",
            IsChecked = false,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 4)
        };

        optRow.Children.Add(LabeledInline("Output:", _cmbObscuraDumpMode));
        optRow.Children.Add(LabeledInline("Wait Until:", _cmbObscuraWait));
        optRow.Children.Add(LabeledInline("Timeout(s):", _txtObscuraTimeout));
        optRow.Children.Add(LabeledInline("CSS Selector:", _txtObscuraSelector));
        optRow.Children.Add(LabeledInline("JS Eval:", _txtObscuraEval));
        optRow.Children.Add(_chkObscuraAllowLocal);
        stack.Children.Add(optRow);

        ctrlCard.Content = stack;
        Grid.SetRow(ctrlCard, 0);
        grid.Children.Add(ctrlCard);

        // Output Split: Text Result (Left) + Rendered PNG Preview (Right)
        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var outCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 8, 0)
        };
        _txtObscuraOutput = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderThickness = new Thickness(0),
            Text = "Enter a URL above and click '▶ Fetch & Dump' or '📸 Render + Screenshot' to inspect rendered web pages using Obscura V8."
        };
        outCard.Content = _txtObscuraOutput;
        Grid.SetColumn(outCard, 0);
        split.Children.Add(outCard);

        var imgCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10)
        };
        var imgDock = new DockPanel();
        var imgHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var btnOpenShot = MakeObscuraBtn("↗ Open PNG", ButtonTone.M3Outlined, () =>
        {
            if (!string.IsNullOrEmpty(_lastObscuraScreenshotPath) && File.Exists(_lastObscuraScreenshotPath))
                Process.Start(new ProcessStartInfo { FileName = _lastObscuraScreenshotPath, UseShellExecute = true });
        });
        DockPanel.SetDock(btnOpenShot, Dock.Right);
        imgHdr.Children.Add(btnOpenShot);
        _lblObscuraPreviewHint = new TextBlock { Text = "Screenshot Preview (None)", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle, VerticalAlignment = VerticalAlignment.Center };
        imgHdr.Children.Add(_lblObscuraPreviewHint);
        DockPanel.SetDock(imgHdr, Dock.Top);
        imgDock.Children.Add(imgHdr);

        var imgScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Background = BgCardAlt };
        _imgObscuraPreview = new Image { Stretch = Stretch.Uniform };
        imgScroll.Content = _imgObscuraPreview;
        imgDock.Children.Add(imgScroll);
        imgCard.Content = imgDock;
        Grid.SetColumn(imgCard, 1);
        split.Children.Add(imgCard);

        Grid.SetRow(split, 1);
        grid.Children.Add(split);
        return grid;
    }

    // -------------------------------------------------------------------------
    // TAB 1: PARALLEL BATCH SCRAPER
    // -------------------------------------------------------------------------

    private UIElement BuildObscuraScrapeTab()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });

        var leftCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 8, 0)
        };
        var leftDock = new DockPanel();

        var topControls = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        topControls.Children.Add(new TextBlock { Text = "Target URLs (One per line):", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 6) });
        var optBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        _txtObscuraScrapeConcurrency = new TextBox { Text = "6", Width = 64, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
        _cmbObscuraScrapeFmt = new ComboBox { Width = 105, Height = 36, SelectedIndex = 0, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "json", "text" } };
        _txtObscuraScrapeEval = new TextBox { Text = "document.title", Width = 180, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
        optBar.Children.Add(LabeledInline("Workers:", _txtObscuraScrapeConcurrency));
        optBar.Children.Add(LabeledInline("Format:", _cmbObscuraScrapeFmt));
        optBar.Children.Add(LabeledInline("JS Eval:", _txtObscuraScrapeEval));
        topControls.Children.Add(optBar);
        topControls.Children.Add(MakeObscuraBtn("⚡ Run Parallel Scrape", ButtonTone.M3Filled, async () => await ExecuteObscuraBatchScrapeAsync()));
        DockPanel.SetDock(topControls, Dock.Top);
        leftDock.Children.Add(topControls);

        _txtObscuraScrapeUrls = new TextBox
        {
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Text = "https://example.com\nhttps://news.ycombinator.com\nhttps://www.rfc-editor.org"
        };
        leftDock.Children.Add(_txtObscuraScrapeUrls);
        leftCard.Content = leftDock;
        Grid.SetColumn(leftCard, 0);
        grid.Children.Add(leftCard);

        var rightCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12)
        };
        _txtObscuraScrapeOut = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            BorderThickness = new Thickness(0),
            Background = BgCardAlt,
            Foreground = TextDark,
            Text = "Parallel Obscura worker results appear here..."
        };
        rightCard.Content = _txtObscuraScrapeOut;
        Grid.SetColumn(rightCard, 1);
        grid.Children.Add(rightCard);

        return grid;
    }

    // -------------------------------------------------------------------------
    // TAB 2: CDP SERVER (PLAYWRIGHT / PUPPETEER)
    // -------------------------------------------------------------------------

    private UIElement BuildObscuraCdpTab()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var st = new StackPanel();
        st.Children.Add(new TextBlock { Text = "Chrome DevTools Protocol (CDP) WebSocket Bridge", FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        st.Children.Add(new TextBlock { Text = "Start Obscura's native Chromium-free CDP server for Playwright (`connectOverCDP`) or Puppeteer (`puppeteer.connect`).", FontSize = 11.5, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 10) });

        var row = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        _txtObscuraCdpPort = new TextBox { Text = "9222", Width = 90, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
        _txtObscuraCdpWorkers = new TextBox { Text = "2", Width = 70, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 10, 0) };
        row.Children.Add(LabeledInline("Port:", _txtObscuraCdpPort));
        row.Children.Add(LabeledInline("Workers:", _txtObscuraCdpWorkers));
        row.Children.Add(MakeObscuraBtn("▶ Start CDP Server", ButtonTone.M3Filled, () => ToggleCdpServerFromUi(start: true)));
        row.Children.Add(MakeObscuraBtn("⏹ Stop CDP Server", ButtonTone.M3DangerTonal, () => ToggleCdpServerFromUi(start: false)));
        row.Children.Add(MakeObscuraBtn("📋 Copy WS Endpoint", ButtonTone.M3Outlined, () =>
        {
            string ws = $"ws://127.0.0.1:{ObscuraService.Instance.ActiveCdpPort}/devtools/browser";
            Clipboard.SetText(ws);
            MessageBox.Show($"Copied CDP WebSocket endpoint:\n{ws}", "Obscura CDP", MessageBoxButton.OK, MessageBoxImage.Information);
        }));
        st.Children.Add(row);

        card.Content = st;
        Grid.SetRow(card, 0);
        grid.Children.Add(card);

        var logCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12)
        };
        _txtObscuraServerLog = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderThickness = new Thickness(0),
            Text = "// Live CDP & MCP server daemon console\n// Playwright: const browser = await chromium.connectOverCDP('ws://127.0.0.1:9222');\n"
        };
        logCard.Content = _txtObscuraServerLog;
        Grid.SetRow(logCard, 1);
        grid.Children.Add(logCard);

        return grid;
    }

    // -------------------------------------------------------------------------
    // TAB 3: AI MCP SERVER CONFIGURATION
    // -------------------------------------------------------------------------

    private UIElement BuildObscuraMcpTab()
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16)
        };
        var st = new StackPanel();
        st.Children.Add(new TextBlock { Text = "🤖 Model Context Protocol (MCP) Server for AI Agents", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        st.Children.Add(new TextBlock { Text = "Exposes 14 browser automation tools (browser_navigate, browser_snapshot, browser_screenshot, browser_pdf, browser_evaluate, etc.) over HTTP or stdio.", FontSize = 11.5, Foreground = TextSubtle, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });

        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        _txtObscuraMcpPort = new TextBox { Text = "8080", Width = 90, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 10, 0) };
        row.Children.Add(LabeledInline("HTTP Port:", _txtObscuraMcpPort));
        row.Children.Add(MakeObscuraBtn("▶ Start MCP HTTP Server", ButtonTone.M3Filled, () => ToggleMcpServerFromUi(start: true)));
        row.Children.Add(MakeObscuraBtn("⏹ Stop MCP Server", ButtonTone.M3DangerTonal, () => ToggleMcpServerFromUi(start: false)));

        string exePath = ObscuraService.FindObscuraBinary() ?? @"C:\Program Files\SVLL-IT-Workstation\tools\obscura\obscura.exe";
        string jsonSnippet =
            "{\n" +
            "  \"mcpServers\": {\n" +
            "    \"obscura\": {\n" +
            $"      \"command\": \"{exePath.Replace("\\", "\\\\")}\",\n" +
            "      \"args\": [\"mcp\"]\n" +
            "    }\n" +
            "  }\n" +
            "}";

        row.Children.Add(MakeObscuraBtn("📋 Copy MCP JSON Config", ButtonTone.M3Tonal, () =>
        {
            Clipboard.SetText(jsonSnippet);
            MessageBox.Show("Copied Obscura MCP client configuration JSON to clipboard.", "Obscura MCP", MessageBoxButton.OK, MessageBoxImage.Information);
        }));
        st.Children.Add(row);

        st.Children.Add(new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            Height = 200,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Background = BgCardAlt,
            Foreground = TextDark,
            Text = jsonSnippet
        });

        card.Content = st;
        return card;
    }

    // -------------------------------------------------------------------------
    // EXECUTION HANDLERS
    // -------------------------------------------------------------------------

    private async Task InstallObscuraFromUiAsync()
    {
        if (_lblObscuraStatus != null)
        {
            _lblObscuraStatus.Text = "⏳ DOWNLOADING & VERIFYING...";
            _lblObscuraStatus.Foreground = InfoText;
        }
        var prog = new Progress<string>(msg =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_lblObscuraStatus != null) _lblObscuraStatus.Text = $"⏳ {msg}";
            });
        });
        var res = await ObscuraService.InstallOrRepairEngineAsync(prog);
        RefreshObscuraStatusBanner();
        MessageBox.Show(res.message, "Obscura Engine Setup", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private async Task ExecuteObscuraFetchAsync(bool captureScreenshot)
    {
        string rawUrl = _txtObscuraUrl?.Text.Trim() ?? "";
        if (!ObscuraService.TryValidateHttpUrl(rawUrl, out _, out string err))
        {
            MessageBox.Show(err, "Invalid URL", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_txtObscuraOutput != null) _txtObscuraOutput.Text = $"⏳ Obscura V8 fetching {rawUrl}...";

        ObscuraDumpMode dumpMode = (_cmbObscuraDumpMode?.SelectedIndex ?? 0) switch
        {
            1 => ObscuraDumpMode.Text,
            2 => ObscuraDumpMode.Html,
            3 => ObscuraDumpMode.Links,
            4 => ObscuraDumpMode.Assets,
            5 => ObscuraDumpMode.Original,
            _ => ObscuraDumpMode.Markdown
        };
        ObscuraWaitUntil waitUntil = (_cmbObscuraWait?.SelectedIndex ?? 0) switch
        {
            1 => ObscuraWaitUntil.DomContentLoaded,
            2 => ObscuraWaitUntil.NetworkIdle0,
            _ => ObscuraWaitUntil.Load
        };
        int timeout = int.TryParse(_txtObscuraTimeout?.Text.Trim(), out int t) ? t : 30;
        string? shotPath = captureScreenshot
            ? Path.Combine(Path.GetTempPath(), $"obscura_shot_{DateTime.Now:yyyyMMdd_HHmmss}.png")
            : null;

        var req = new ObscuraFetchRequest(
            Url: rawUrl,
            DumpMode: dumpMode,
            WaitUntil: waitUntil,
            TimeoutSeconds: timeout,
            CssSelector: _txtObscuraSelector?.Text,
            EvalJs: _txtObscuraEval?.Text,
            ScreenshotPath: shotPath,
            AllowPrivateNetwork: _chkObscuraAllowLocal?.IsChecked == true);

        var res = await ObscuraService.Instance.RunFetchAsync(req);

        if (_txtObscuraOutput != null)
        {
            string header = $"// Status: {(res.Success ? "OK" : $"Failed (Exit {res.ExitCode})")} | Duration: {res.DurationMs} ms\n";
            if (!string.IsNullOrWhiteSpace(res.ErrorText))
                header += $"// Stderr: {res.ErrorText.Trim()}\n";
            _txtObscuraOutput.Text = header + "\n" + res.OutputText;
        }

        if (!string.IsNullOrEmpty(res.ScreenshotPath) && File.Exists(res.ScreenshotPath))
        {
            _lastObscuraScreenshotPath = res.ScreenshotPath;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(res.ScreenshotPath);
                bmp.EndInit();
                if (_imgObscuraPreview != null) _imgObscuraPreview.Source = bmp;
                if (_lblObscuraPreviewHint != null) _lblObscuraPreviewHint.Text = $"Screenshot ({bmp.PixelWidth}x{bmp.PixelHeight} px)";
            }
            catch { }
        }
    }

    private async Task ExecuteObscuraBatchScrapeAsync()
    {
        var urls = (_txtObscuraScrapeUrls?.Text ?? "")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(u => u.Trim())
            .Where(u => !string.IsNullOrEmpty(u))
            .ToList();

        if (urls.Count == 0)
        {
            MessageBox.Show("Enter at least one URL.", "Batch Scraper", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int conc = int.TryParse(_txtObscuraScrapeConcurrency?.Text.Trim(), out int c) ? c : 6;
        string fmt = _cmbObscuraScrapeFmt?.SelectedItem as string ?? "json";
        string? evalJs = _txtObscuraScrapeEval?.Text;
        bool allowLan = _chkObscuraAllowLocal?.IsChecked == true;

        if (_txtObscuraScrapeOut != null) _txtObscuraScrapeOut.Text = $"⏳ Scraping {urls.Count} URLs with {conc} workers...";
        var res = await ObscuraService.Instance.RunBatchScrapeAsync(urls, conc, evalJs, fmt, allowLan);
        if (_txtObscuraScrapeOut != null)
        {
            _txtObscuraScrapeOut.Text = string.IsNullOrWhiteSpace(res.OutputText) ? res.ErrorText : res.OutputText;
        }
    }

    private void ToggleCdpServerFromUi(bool start)
    {
        if (!start)
        {
            ObscuraService.Instance.StopCdpServer();
            RefreshObscuraStatusBanner();
            return;
        }
        int port = int.TryParse(_txtObscuraCdpPort?.Text.Trim(), out int p) ? p : 9222;
        int workers = int.TryParse(_txtObscuraCdpWorkers?.Text.Trim(), out int w) ? w : 2;
        bool allowLan = _chkObscuraAllowLocal?.IsChecked == true;
        var res = ObscuraService.Instance.StartCdpServer(port, workers, allowLan);
        RefreshObscuraStatusBanner();
        MessageBox.Show(res.message, "Obscura CDP Server", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ToggleMcpServerFromUi(bool start)
    {
        if (!start)
        {
            ObscuraService.Instance.StopMcpServer();
            RefreshObscuraStatusBanner();
            return;
        }
        int port = int.TryParse(_txtObscuraMcpPort?.Text.Trim(), out int p) ? p : 8080;
        bool allowLan = _chkObscuraAllowLocal?.IsChecked == true;
        var res = ObscuraService.Instance.StartMcpServer(port, allowLan);
        RefreshObscuraStatusBanner();
        MessageBox.Show(res.message, "Obscura MCP Server", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void SaveObscuraOutputToFile()
    {
        if (string.IsNullOrWhiteSpace(_txtObscuraOutput?.Text)) return;
        var sfd = new SaveFileDialog
        {
            FileName = $"obscura_capture_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
            Filter = "Text / Markdown|*.txt;*.md|HTML|*.html|JSON|*.json|All Files|*.*"
        };
        if (sfd.ShowDialog() == true)
        {
            File.WriteAllText(sfd.FileName, _txtObscuraOutput.Text);
        }
    }

    private StackPanel LabeledInline(string label, Control ctrl)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        sp.Children.Add(ctrl);
        return sp;
    }

    private Wpf.Ui.Controls.Button MakeObscuraBtn(string text, ButtonTone tone, Action onClick)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = text,
            Height = 34,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btn, tone, IsDarkMode);
        btn.Click += (_, _) => onClick();
        return btn;
    }
}
#endif
