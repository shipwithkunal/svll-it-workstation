// =============================================================================
// SVLL IT Workstation v8.5 — CCTV & NVR Surveillance Center
// Smooth Hardware-Accelerated RTSP Streaming (LibVLC 30 FPS) & NVR Playback Studio
// Supports Hikvision, CP PLUS, Dahua, Uniview, and Generic ONVIF/RTSP Hardware.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Path = System.IO.Path;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using LibVLCSharp.Shared;
using LibVLCSharp.WPF;
using MediaPlayer = LibVLCSharp.Shared.MediaPlayer;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // Mode: "LIVE" or "PLAYBACK"
    private string _cctvCurrentMode = "LIVE";

    // LibVLC Global Engine (lazy-loaded on first CCTV unlock/use)
    private static bool _libVlcCoreInitialized = false;
    private static LibVLC? _globalLibVLC;
    private static readonly SemaphoreSlim _streamStartGate = new(6, 6);

    private static void StopPlayerOffThread(MediaPlayer? mp, bool disposeAfter = false)
    {
        if (mp == null) return;
        _ = Task.Run(() =>
        {
            try
            {
                if (mp.NativeReference != IntPtr.Zero && mp.IsPlaying)
                {
                    mp.Stop();
                }
                if (disposeAfter)
                {
                    mp.Dispose();
                }
            }
            catch { }
        });
    }

    private static void StopPlayersOffThread(List<MediaPlayer> players, bool disposeAfter = false)
    {
        if (players == null || players.Count == 0) return;
        _ = Task.Run(() =>
        {
            foreach (var mp in players)
            {
                try
                {
                    if (mp != null && mp.NativeReference != IntPtr.Zero && mp.IsPlaying)
                    {
                        mp.Stop();
                    }
                    if (disposeAfter)
                    {
                        mp?.Dispose();
                    }
                }
                catch { }
            }
        });
    }

    // Live Grid & Monitoring State (Default: lightweight 2x2 empty grid with ZERO auto-opened cameras)
    private int _cctvGridSize = 4; // Dynamically supports 1x1, 2x2, 3x3, 4x4, 5x5, 6x6 (36), 7x7 (49), 8x8 (64)
    private int _previousMultiGridSize = 4; // Used to restore multi-grid from 1x1 zoom
    private int _cctvSelectedSlot = 0;
    private bool _cctvUseSmoothStreaming = true; // True = RTSP 30 FPS, False = Snapshot polling
    private bool _cctvIsMonitoring = false;
    private DispatcherTimer? _cctvRefreshTimer;
    private NvrDevice? _selectedCctvNvr;
    private string? _selectedCctvNvrId;
    private Button? _btnLiveOpenAll;
    private Button? _btnFsOpenAll;
    private Action<bool>? _cctvAdminModeHandler;
    private Action? _cctvDevicesUpdatedHandler;
    private DateTime _playbackRetentionCutoffDate = DateTime.Today.AddDays(-30);

    internal int CctvAssignedSlotCount => _cctvSlots.Count;
    internal bool IsCctvLiveWallHosted => _cctvMainContainer != null && _cctvLiveContent != null && _cctvMainContainer.Children.Contains(_cctvLiveContent);

    // Fullscreen Surveillance Wall State (Dedicated Non-Overlapping Header)
    private bool _isCctvFullscreen = false;
    private WindowState _savedWindowState = WindowState.Normal;
    private WindowStyle _savedWindowStyle = WindowStyle.SingleBorderWindow;
    private ResizeMode _savedResizeMode = ResizeMode.CanResize;
    private Visibility _savedNavVisibility = Visibility.Visible;
    private Border _fullscreenTopBar = null!;

    // Collapsible Sidebar & Wide View State
    private bool _isSidebarCollapsed = false;
    private ColumnDefinition _cctvSidebarCol = null!;
    private Border _cctvSidebarBorder = null!;
    private Button _btnToggleSidebar = null!;
    private Button? _btnBackToMultiGrid;
    private Button? _btnBackToMultiGridTop;
    private Button? _btnFsBackToMultiGrid;

    // Grid slots mapping: SlotIndex -> (NvrDevice, ChannelNumber)
    private readonly Dictionary<int, (NvrDevice Device, int Channel)> _cctvSlots = new();
    private readonly Dictionary<int, MediaPlayer> _slotMediaPlayers = new();
    private readonly Dictionary<int, VideoView> _slotVideoViews = new();
    private readonly Dictionary<int, long> _slotStreamGen = new();
    private readonly Dictionary<int, CancellationTokenSource> _slotCts = new();

    // UI Host Elements (Live)
    private Grid _cctvRootGrid = null!;
    private Grid _cctvMainContainer = null!;
    private UIElement _cctvHeaderElement = null!;
    private UIElement? _cctvLiveContent;
    private UIElement? _cctvPlaybackContent;
    private Grid _cctvMainGridContainer = null!;
    private StackPanel _cctvNvrTreePanel = null!;
    private TextBox _cctvSearchBox = null!;
    private TextBlock _cctvTotalNvrsCounter = null!;
    private TextBlock _cctvTotalChannelsCounter = null!;
    private TextBlock _cctvActiveFeedsCounter = null!;
    private Button _btnModeLive = null!;
    private Button _btnModePlayback = null!;
    private Button _btnModeDiag = null!;
    private UIElement? _cctvDiagContent;
    private MediaElement? _fallbackPlaybackMediaElement;
    private ComboBox _cctvEngineCombo = null!;

    // Cell UI Elements cache
    private readonly Dictionary<int, (Border CellBorder, Grid FeedHost, Image VideoImg, VideoView? VlcView, TextBlock OsdTitle, TextBlock OsdStats, TextBlock OsdTime, Border StandbyOverlay, TextBlock StandbyMessage)> _cellUiCache = new();
    private readonly Dictionary<int, Button> _cellResetZoomBtns = new();

    // CCTV Sidebar Search, Pagination & Favorites State
    private bool _cctvShowOnlyFavorites = false;
    private DispatcherTimer? _cctvSearchDebounceTimer;
    private Button _btnFilterAllHubs = null!;
    private Button _btnFilterFavHubs = null!;
    private TextBlock _cctvNoSearchResultsMessage = null!;
    private const int CctvSidebarPageSize = 14;
    private int _cctvSidebarPage = 0;
    private readonly List<NvrDevice> _allSidebarDevices = new();
    private readonly Dictionary<string, NvrSidebarCardItem> _sidebarCardCache = new(StringComparer.OrdinalIgnoreCase);

    private static Brush CctvSurfaceBrush => IsDarkMode ? BgCard : Brushes.White;
    private static Brush CctvAltSurfaceBrush => IsDarkMode ? BgCardAlt : new SolidColorBrush(Color.FromRgb(241, 245, 249));

    private class NvrSidebarCardItem
    {
        public NvrDevice Device { get; set; } = null!;
        public Border Card { get; set; } = null!;
        public Expander Expander { get; set; } = null!;
        public Action EnsureChannelsPopulated { get; set; } = null!;
        public Button FavButton { get; set; } = null!;
    }
    private readonly List<NvrSidebarCardItem> _sidebarCards = new();

    // Digital Zoom Magnification & Selective Panning State (iVMS-4200 Selective Box Zoom Engine)
    public class CameraSlotZoomState
    {
        public float Zoom { get; set; } = 1.0f;
        public double PanX { get; set; } = 0.0;
        public double PanY { get; set; } = 0.0;
    }
    private readonly Dictionary<int, CameraSlotZoomState> _slotZoomStates = new();
    private TextBlock? _lblLiveZoomDisplay;
    private TextBlock? _lblFullscreenZoomDisplay;
    private TextBlock? _lblLiveActiveSlotDisplay;
    private TextBlock? _lblFsActiveSlotDisplay;

    // Grid-Wide Wall Navigation & Auto-Tour State (iVMS-4200 Wall Navigation Engine)
    private int _cctvWallCurrentPage = 0;
    private DispatcherTimer? _cctvAutoTourTimer;
    private bool _isCctvAutoTourActive = false;
    private Button? _btnAutoTourLive;
    private Button? _btnAutoTourFs;
    private TextBlock? _lblWallPageLive;
    private TextBlock? _lblWallPageFs;

    // Playback Studio Zoom State
    private float _playbackZoomLevel = 1.0f;
    private double _playbackPanX = 0.0;
    private double _playbackPanY = 0.0;
    private TextBlock? _lblPlaybackZoomDisplay;
    private Button? _btnPbZoomReset;
    private Grid? _playbackVideoHost;

    // ─── Playback Studio State ───────────────────────────────────────────────
    private MediaPlayer? _playbackMediaPlayer;
    private VideoView? _playbackVideoView;
    private ComboBox _cmbPlaybackNvr = null!;
    private ComboBox _cmbPlaybackCamera = null!;
    private DatePicker _dpPlaybackDate = null!;
    private TextBox _txtPlaybackStartTime = null!;
    private TextBox _txtPlaybackEndTime = null!;
    private Slider _sliderPlaybackTimeline = null!;
    private TextBlock _lblPlaybackTimeDisplay = null!;
    private TextBlock _lblPlaybackStatus = null!;
    private TextBlock _lblPlaybackCamOverlayTitle = null!;
    private TextBlock _lblPlaybackExactTimestamp = null!;
    private TextBlock _lblPlaybackRecordingAvail = null!;
    private TextBlock _lblDateValidationBadge = null!;
    private Button _btnPlaybackPlay = null!;
    private Button _btnPlaybackPause = null!;
    private Button _btnOsdFullscreen = null!;
    private Button _btnTransportFullscreen = null!;
    private Border _playbackFilterBar = null!;
    private Border _playbackTransportBar = null!;
    private Border _playbackPlayerBorder = null!;
    private bool _isPlaybackFullscreen = false;
    private DispatcherTimer? _playbackTimelineTimer;
    private float _currentPlaybackRate = 1.0f;
    private bool _isUserDraggingTimeline = false;
    private long _playbackBaseSeconds = 0; // Current base start second of day (0..86400)
    private readonly List<Button> _playbackDateChips = new();
    private readonly Dictionary<float, Button> _playbackSpeedButtons = new();

    // ─── Entry Point ─────────────────────────────────────────────────────────
    public UIElement BuildCctvNvrMonitorView()
    {
        var rootGrid = new Grid();
        bool isUnlockedViewShown = false;

        void ShowContent()
        {
            if (isUnlockedViewShown && _cctvRootGrid != null && rootGrid.Children.Contains(_cctvRootGrid))
            {
                return;
            }

            isUnlockedViewShown = true;
            ResetCctvContainerVisualState();

            rootGrid.Children.Clear();
            var mainContainer = BuildCctvMainContainer();
            rootGrid.Children.Add(mainContainer);

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                try
                {
                    if (_cctvLiveContent is FrameworkElement liveEl) liveEl.Visibility = _cctvCurrentMode == "LIVE" ? Visibility.Visible : Visibility.Collapsed;
                    rootGrid.InvalidateMeasure();
                    rootGrid.UpdateLayout();
                    // Warm LibVLC off the UI thread so opening the surveillance view never freezes the desktop
                    _ = EnsureLibVlcInitializedAsync();
                    if (_cctvCurrentMode == "LIVE" && IsCctvLiveWallHosted)
                    {
                        StartCctvMonitoring();
                    }
                }
                catch { }
            }));
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("CCTV & NVR Surveillance Center", ShowContent));
        }
        else
        {
            ShowContent();
        }

        if (_cctvAdminModeHandler != null)
        {
            AdminAuthService.Instance.AdminModeChanged -= _cctvAdminModeHandler;
        }
        _cctvAdminModeHandler = (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                isUnlockedViewShown = false;
                if (_isPlaybackFullscreen) TogglePlaybackFullscreen(false);
                if (_isCctvFullscreen) ToggleCctvFullscreen(false);
                StopCctvMonitoring(disposePlayers: true);
                PausePlayback();
                _playbackTimelineTimer?.Stop();
                ResetCctvContainerVisualState();
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("CCTV & NVR Surveillance Center", ShowContent));
            }
            else if (!isUnlockedViewShown)
            {
                ShowContent();
            }
        });
        AdminAuthService.Instance.AdminModeChanged += _cctvAdminModeHandler;

        // Pause background CCTV polling & playback timers whenever user navigates away to another Hub
        rootGrid.IsVisibleChanged += (_, e) =>
        {
            bool visible = e.NewValue is bool b && b;
            if (!visible)
            {
                PauseCctvWhenHidden();
            }
            else if (AdminAuthService.Instance.IsAdminMode && isUnlockedViewShown)
            {
                ResumeCctvWhenVisible();
            }
        };

        // Deduplicated Key hook for Esc / F11 fullscreen toggle
        this.KeyDown -= OnCctvWindowKeyDown;
        this.KeyDown += OnCctvWindowKeyDown;

        return rootGrid;
    }

    private void ResetCctvContainerVisualState()
    {
        foreach (var vv in _slotVideoViews.Values)
        {
            try { vv.MediaPlayer = null; } catch { }
        }
        _slotVideoViews.Clear();

        if (_playbackVideoView != null)
        {
            try { _playbackVideoView.MediaPlayer = null; } catch { }
            _playbackVideoView = null;
        }
        if (_playbackMediaPlayer != null)
        {
            var oldPb = _playbackMediaPlayer;
            _playbackMediaPlayer = null;
            StopPlayerOffThread(oldPb, disposeAfter: true);
        }
        if (_fallbackPlaybackMediaElement != null)
        {
            try { _fallbackPlaybackMediaElement.Stop(); } catch { }
            _fallbackPlaybackMediaElement = null;
        }
        _playbackTimelineTimer?.Stop();
        _playbackTimelineTimer = null;

        _cctvLiveContent = null;
        _cctvPlaybackContent = null;
        _cctvDiagContent = null;
        _gridModeButtons.Clear();
        _sidebarCards.Clear();
        _sidebarCardCache.Clear();
        _allSidebarDevices.Clear();
        _cellUiCache.Clear();
        _cellResetZoomBtns.Clear();
        _playbackDateChips.Clear();
        _playbackSpeedButtons.Clear();
        _btnLiveOpenAll = null;
        _btnFsOpenAll = null;
    }

    private void PauseCctvWhenHidden()
    {
        try
        {
            _cctvAutoTourTimer?.Stop();
            _isCctvAutoTourActive = false;
            UpdateAutoTourButtonUi(false);
            StopCctvMonitoring(disposePlayers: false);
            try { _playbackMediaPlayer?.Pause(); } catch { }
            try { _fallbackPlaybackMediaElement?.Pause(); } catch { }
            _playbackTimelineTimer?.Stop();
        }
        catch { }
    }

    private void ResumeCctvWhenVisible()
    {
        try
        {
            if (_cctvCurrentMode == "LIVE")
            {
                StartCctvMonitoring();
            }
            else if (_cctvCurrentMode == "PLAYBACK" &&
                     _playbackMediaPlayer != null &&
                     _playbackMediaPlayer.NativeReference != IntPtr.Zero &&
                     _playbackMediaPlayer.IsPlaying)
            {
                _playbackTimelineTimer?.Start();
            }
        }
        catch { }
    }

    private void OnCctvWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape || e.Key == Key.Back)
        {
            if (_isPlaybackFullscreen)
            {
                TogglePlaybackFullscreen(false);
                e.Handled = true;
                return;
            }
            if (_isCctvFullscreen)
            {
                ToggleCctvFullscreen(false);
                e.Handled = true;
                return;
            }
            if (_cctvCurrentMode == "PLAYBACK" && _playbackZoomLevel > 1.01f)
            {
                ResetPlaybackZoom();
                e.Handled = true;
                return;
            }
            var slotState = GetSlotZoomState(_cctvSelectedSlot);
            if (slotState.Zoom > 1.01f)
            {
                ResetSlotZoom(_cctvSelectedSlot);
                e.Handled = true;
                return;
            }
        }
        else if (e.Key == Key.F11 && _cctvCurrentMode == "LIVE")
        {
            ToggleCctvFullscreen(true);
            e.Handled = true;
        }
        else if (e.Key == Key.F11 && _cctvCurrentMode == "PLAYBACK")
        {
            TogglePlaybackFullscreen(true);
            e.Handled = true;
        }
    }

    private static readonly object _libVlcLock = new();

    private static void InitializeLibVlcEngine()
    {
        if (_globalLibVLC != null) return;
        lock (_libVlcLock)
        {
            if (_globalLibVLC != null) return;
            try
            {
                if (!_libVlcCoreInitialized)
                {
                    string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                    string[] candidateDirs = new[]
                    {
                        Path.Combine(baseDir, "libvlc", "win-x64"),
                        Path.Combine(baseDir, "libvlc", "win-x86"),
                        Path.Combine(baseDir, "libvlc"),
                        Path.Combine(baseDir, "win-x64"),
                        baseDir,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ShreeVasuLogistics", "ITWorkstationAdmin", "libvlc", "win-x64"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ShreeVasuLogistics", "ITWorkstationAdmin", "libvlc"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ShreeVasuLogistics", "ITWorkstationUser", "libvlc", "win-x64"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ShreeVasuLogistics", "ITWorkstationUser", "libvlc"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ITWorkstationAdmin", "libvlc", "win-x64"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ITWorkstationUser", "libvlc", "win-x64"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "VideoLAN", "VLC")
                    };

                    string? foundDir = null;
                    foreach (var dir in candidateDirs)
                    {
                        if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "libvlc.dll")))
                        {
                            foundDir = dir;
                            break;
                        }
                    }

                    if (!string.IsNullOrEmpty(foundDir))
                    {
                        string pluginsDir = Path.Combine(foundDir, "plugins");
                        if (Directory.Exists(pluginsDir))
                        {
                            Environment.SetEnvironmentVariable("VLC_PLUGIN_PATH", pluginsDir);
                        }
                        Core.Initialize(foundDir);
                    }
                    else
                    {
                        Core.Initialize();
                    }
                    _libVlcCoreInitialized = true;
                }

                _globalLibVLC = new LibVLC(
                    "--rtsp-tcp",                 // Force RTSP over TCP (avoids UDP packet drop artifacts)
                    "--network-caching=250",       // 250ms network jitter buffer
                    "--live-caching=250",          // 250ms live stream buffer
                    "--clock-jitter=0",            // Zero clock jitter for real-time surveillance
                    "--clock-synchro=0",           // Avoid audio/video clock drift stalls
                    "--drop-late-frames",          // Discard delayed frames to eliminate video lag & stucking
                    "--skip-frames",               // Skip non-reference frames under network pressure
                    "--avcodec-hw=any",            // Full GPU hardware acceleration (DXVA2, D3D11VA, NVDEC)
                    "--avcodec-fast",              // Fast motion vector decoding optimizations
                    "--avcodec-skiploopfilter=4",  // Skip non-critical deblocking filters to reduce CPU load by 70%
                    "--avcodec-threads=2",         // Limit decode threads per feed to prevent CPU thread starvation
                    "--no-audio",                  // Multi-channel CCTV surveillance focus
                    "--no-sub-autodetect-file",
                    "--no-stats",
                    "--no-video-title-show",       // Strictly hide any video title OSD overlay or window title
                    "--embedded-video"             // Strictly demand embedded video output inside host HWND
                );
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"LibVLC Initialization fallback: {ex.Message}");
                _globalLibVLC = null;
            }
        }
    }

    private static Task<LibVLC?>? _libVlcInitTask;
    private static readonly object _libVlcTaskLock = new();

    private static Task<LibVLC?> EnsureLibVlcInitializedAsync()
    {
        if (_globalLibVLC != null)
        {
            return Task.FromResult<LibVLC?>(_globalLibVLC);
        }
        lock (_libVlcTaskLock)
        {
            if (_globalLibVLC != null)
            {
                return Task.FromResult<LibVLC?>(_globalLibVLC);
            }
            if (_libVlcInitTask == null || _libVlcInitTask.IsFaulted || (_libVlcInitTask.IsCompleted && _globalLibVLC == null))
            {
                _libVlcInitTask = Task.Run(() =>
                {
                    InitializeLibVlcEngine();
                    return _globalLibVLC;
                });
            }
            return _libVlcInitTask;
        }
    }

    private UIElement BuildCctvMainContainer()
    {
        _cctvRootGrid = new Grid { Margin = new Thickness(10) };
        _cctvRootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Executive Header / Fullscreen Bar
        _cctvRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 1: Content Host

        // 1. Executive Header (Normal Mode)
        _cctvHeaderElement = BuildCctvHeader();
        Grid.SetRow(_cctvHeaderElement as FrameworkElement, 0);
        _cctvRootGrid.Children.Add(_cctvHeaderElement);

        // 2. Dedicated Fullscreen Top Bar (Row 0 - Never overlaps video views, solves WPF airspace bug)
        _fullscreenTopBar = BuildFullscreenTopBar();
        Grid.SetRow(_fullscreenTopBar, 0);
        _cctvRootGrid.Children.Add(_fullscreenTopBar);

        // 3. View Host (Swaps between Live, Playback, and Diagnostic)
        _cctvMainContainer = new Grid();

        // Lazy initialize views: only build the active view on demand
        SwitchCctvMode(_cctvCurrentMode);

        Grid.SetRow(_cctvMainContainer, 1);
        _cctvRootGrid.Children.Add(_cctvMainContainer);

        // Subscribe to storage changes (deduplicated)
        if (_cctvDevicesUpdatedHandler != null)
        {
            NvrDeviceStorage.Instance.DevicesUpdated -= _cctvDevicesUpdatedHandler;
        }
        _cctvDevicesUpdatedHandler = () => Dispatcher.Invoke(() =>
        {
            RefreshCctvTree();
            PopulatePlaybackNvrDropdown();
            RefreshDiagnosticViewIfVisible();
        });
        NvrDeviceStorage.Instance.DevicesUpdated += _cctvDevicesUpdatedHandler;

        return _cctvRootGrid;
    }

    private void EnsureHostedInMainContainer(UIElement view)
    {
        if (_cctvMainContainer == null || view == null) return;
        if (_cctvMainContainer.Children.Contains(view)) return;
        if (VisualTreeHelper.GetParent(view) is Panel oldParent)
        {
            oldParent.Children.Remove(view);
        }
        _cctvMainContainer.Children.Add(view);
    }

    private void SwitchCctvMode(string mode)
    {
        if (_isPlaybackFullscreen) TogglePlaybackFullscreen(false);
        if (_isCctvFullscreen) ToggleCctvFullscreen(false);
        _cctvCurrentMode = mode;

        if (mode == "LIVE")
        {
            if (_cctvLiveContent == null)
            {
                _cctvLiveContent = BuildCctvLiveView();
            }
            EnsureHostedInMainContainer(_cctvLiveContent);

            _cctvLiveContent.Visibility = Visibility.Visible;
            if (_cctvPlaybackContent != null) _cctvPlaybackContent.Visibility = Visibility.Collapsed;
            if (_cctvDiagContent != null) _cctvDiagContent.Visibility = Visibility.Collapsed;

            if (_btnModeLive != null) { _btnModeLive.Background = SvllBlue; _btnModeLive.Foreground = Brushes.White; }
            if (_btnModePlayback != null) { _btnModePlayback.Background = CctvSurfaceBrush; _btnModePlayback.Foreground = TextDark; }
            if (_btnModeDiag != null) { _btnModeDiag.Background = CctvSurfaceBrush; _btnModeDiag.Foreground = TextDark; }

            // Pause playback players & timer while on Live Wall
            try { _playbackMediaPlayer?.Pause(); } catch { }
            try { _fallbackPlaybackMediaElement?.Pause(); } catch { }
            _playbackTimelineTimer?.Stop();

            // Start monitoring only for user-selected slots (zero auto-open on default load)
            StartCctvMonitoring();
        }
        else if (mode == "PLAYBACK")
        {
            if (_cctvPlaybackContent == null)
            {
                _cctvPlaybackContent = BuildCctvPlaybackView();
                EnsureHostedInMainContainer(_cctvPlaybackContent);
                PopulatePlaybackNvrDropdown();
            }
            else
            {
                EnsureHostedInMainContainer(_cctvPlaybackContent);
            }

            if (_cctvLiveContent != null) _cctvLiveContent.Visibility = Visibility.Collapsed;
            _cctvPlaybackContent.Visibility = Visibility.Visible;
            if (_cctvDiagContent != null) _cctvDiagContent.Visibility = Visibility.Collapsed;

            if (_btnModeLive != null) { _btnModeLive.Background = CctvSurfaceBrush; _btnModeLive.Foreground = TextDark; }
            if (_btnModePlayback != null) { _btnModePlayback.Background = SvllBlue; _btnModePlayback.Foreground = Brushes.White; }
            if (_btnModeDiag != null) { _btnModeDiag.Background = CctvSurfaceBrush; _btnModeDiag.Foreground = TextDark; }

            StopCctvMonitoring(disposePlayers: false);
        }
        else if (mode == "DIAGNOSTIC")
        {
            bool newlyCreated = false;
            if (_cctvDiagContent == null)
            {
                _cctvDiagContent = BuildCctvDiagnosticView();
                newlyCreated = true;
            }
            EnsureHostedInMainContainer(_cctvDiagContent);

            if (_cctvLiveContent != null) _cctvLiveContent.Visibility = Visibility.Collapsed;
            if (_cctvPlaybackContent != null) _cctvPlaybackContent.Visibility = Visibility.Collapsed;
            _cctvDiagContent.Visibility = Visibility.Visible;

            if (_btnModeLive != null) { _btnModeLive.Background = CctvSurfaceBrush; _btnModeLive.Foreground = TextDark; }
            if (_btnModePlayback != null) { _btnModePlayback.Background = CctvSurfaceBrush; _btnModePlayback.Foreground = TextDark; }
            if (_btnModeDiag != null) { _btnModeDiag.Background = SvllBlue; _btnModeDiag.Foreground = Brushes.White; }

            StopCctvMonitoring(disposePlayers: false);
            try { _playbackMediaPlayer?.Pause(); } catch { }
            try { _fallbackPlaybackMediaElement?.Pause(); } catch { }
            _playbackTimelineTimer?.Stop();

            if (!newlyCreated)
            {
                RefreshDiagnosticViewIfVisible();
            }
        }
    }

    // ─── 1. Executive Header with Clean Non-Overlapping 2-Tier Controls ─────
    private UIElement BuildCctvHeader()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 10, 16, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var mainLayout = new Grid();
        mainLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Row 0: Title, Badges & Action Buttons
        mainLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Row 1: Dedicated Studio Mode Switcher Bar

        // ─── Row 0: Title Header & Action Buttons ────────────────────────────
        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var titleRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2), VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock
        {
            Text = "📹 CCTV & NVR Surveillance Center",
            FontSize = 16,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });
        titleRow.Children.Add(CctvBadge("🟢 30 FPS HARDWARE ACCEL", Color.FromRgb(5, 150, 105), Color.FromRgb(209, 250, 229)));
        titleRow.Children.Add(CctvBadge("46 FLEET HUBS", Color.FromRgb(26, 75, 178), Color.FromRgb(219, 234, 254)));
        left.Children.Add(titleRow);

        left.Children.Add(new TextBlock
        {
            Text = "Shree Vasu Logistics Fleet Surveillance • 46 Enterprise Hubs • 24h Playback Studio • SLA Health Diagnostics",
            FontSize = 11,
            Foreground = TextSubtle,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(left, 0);
        topRow.Children.Add(left);

        // Right Action Tools: Fullscreen, Add NVR, Snap All
        var rightTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnFullscreen = CctvHeaderButton("⛶ FULLSCREEN WALL (F11)", new SolidColorBrush(Color.FromRgb(2, 132, 199)), Brushes.White, () =>
        {
            ToggleCctvFullscreen();
        }, "Enter immersive edge-to-edge fullscreen surveillance video wall mode (Press Esc or F11 to exit)");
        btnFullscreen.FontWeight = FontWeights.Bold;
        rightTools.Children.Add(btnFullscreen);

        var btnAddNvr = CctvHeaderButton("➕ Add NVR / DVR", SvllBlue, Brushes.White, () =>
        {
            var dlg = new NvrEditorDialog(null, this);
            if (dlg.ShowDialog() == true)
            {
                RefreshCctvTree();
                PopulatePlaybackNvrDropdown();
                Log($"[CCTV] Added new NVR device: {dlg.DeviceResult.Name} ({dlg.DeviceResult.Host})");
            }
        }, "Register a new NVR/DVR device with encrypted credentials");
        rightTools.Children.Add(btnAddNvr);

        var btnSnapAll = CctvHeaderButton("📸 Snap All", CctvSurfaceBrush, TextDark, () =>
        {
            CaptureAllActiveSnapshots();
        }, "Capture instantaneous snapshots of all currently active camera feeds");
        rightTools.Children.Add(btnSnapAll);

        Grid.SetColumn(rightTools, 1);
        topRow.Children.Add(rightTools);

        Grid.SetRow(topRow, 0);
        mainLayout.Children.Add(topRow);

        // ─── Row 1: Dedicated Studio Mode Switcher (Permanently immune to overlapping) ─
        var modeRow = new Border
        {
            Background = CctvAltSurfaceBrush,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(3),
            Margin = new Thickness(0, 8, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var modeStack = new StackPanel { Orientation = Orientation.Horizontal };

        _btnModeLive = new Button
        {
            Content = "🔴 Live Video Wall",
            Height = 28,
            Padding = new Thickness(16, 0, 16, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnModeLive.Click += (s, e) => SwitchCctvMode("LIVE");
        modeStack.Children.Add(_btnModeLive);

        _btnModePlayback = new Button
        {
            Content = "⏪ NVR Playback Studio",
            Height = 28,
            Padding = new Thickness(16, 0, 16, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnModePlayback.Click += (s, e) => SwitchCctvMode("PLAYBACK");
        modeStack.Children.Add(_btnModePlayback);

        _btnModeDiag = new Button
        {
            Content = "🩺 Diagnostic & Health Studio",
            Height = 28,
            Padding = new Thickness(16, 0, 16, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "Enterprise CCTV SLA audit, network latency diagnostics, subnet discovery & executive health reporting"
        };
        _btnModeDiag.Click += (s, e) => SwitchCctvMode("DIAGNOSTIC");
        modeStack.Children.Add(_btnModeDiag);

        modeRow.Child = modeStack;
        Grid.SetRow(modeRow, 1);
        mainLayout.Children.Add(modeRow);

        card.Child = mainLayout;
        return card;
    }

    // ─── Dedicated Fullscreen Top Bar (Row 0 - Never Hidden by Cameras) ──────
    private Border BuildFullscreenTopBar()
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Dark Slate NOC theme
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Height = 44,
            Padding = new Thickness(16, 0, 16, 0),
            Margin = new Thickness(0, 0, 0, 4),
            Visibility = Visibility.Collapsed
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Left Info
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = "📹 SVLL FULLSCREEN SURVEILLANCE WALL",
            FontSize = 13,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });
        left.Children.Add(CctvBadge("🟢 30 FPS HARDWARE ACCEL", Color.FromRgb(34, 197, 94), Color.FromArgb(40, 34, 197, 94)));
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        // Center: Quick Layout Buttons, Wall Navigation & Zoom Controls in Fullscreen
        var center = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        center.Children.Add(CreateGridModeButton("1x1 Focus", 1));
        center.Children.Add(CreateGridModeButton("2x2 Quad", 4));
        center.Children.Add(CreateGridModeButton("3x3 Multi", 9));
        center.Children.Add(CreateGridModeButton("4x4 Wall", 16));
        center.Children.Add(CreateGridModeButton("5x5 Wall", 25));
        center.Children.Add(CreateGridModeButton("6x6 Wall", 36));

        _btnFsBackToMultiGrid = new Button
        {
            Content = "◀ Back to Multi-Grid",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(6, 0, 0, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Visibility = (_cctvGridSize == 1) ? Visibility.Visible : Visibility.Collapsed,
            ToolTip = "Exit 1x1 Focus view and return to Multi-Grid"
        };
        _btnFsBackToMultiGrid.Click += (s, e) =>
        {
            SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
        };
        center.Children.Add(_btnFsBackToMultiGrid);

        var fsSep1 = new Border { Width = 1, Height = 20, Background = new SolidColorBrush(Color.FromRgb(71, 85, 105)), Margin = new Thickness(10, 0, 10, 0) };
        center.Children.Add(fsSep1);

        // Master Feeds Controls
        _btnFsOpenAll = CreateSmallHeaderButton("▶ Open Selected NVR", "Open ALL cameras of the selected NVR / DVR in the sidebar", OpenAllCameras);
        _btnFsOpenAll.Background = new SolidColorBrush(Color.FromRgb(22, 101, 52)); // Emerald
        _btnFsOpenAll.Foreground = Brushes.White;
        var btnFsStopAll = CreateSmallHeaderButton("⏹ Stop All", "Stop all active video streams", StopAllCameraFeeds);
        var btnFsSnapAll = CreateSmallHeaderButton("📸 Snap All", "Capture high-res snapshots from all active cameras", CaptureAllSnapshots);
        center.Children.Add(_btnFsOpenAll);
        center.Children.Add(btnFsStopAll);
        center.Children.Add(btnFsSnapAll);

        var fsSep2 = new Border { Width = 1, Height = 20, Background = new SolidColorBrush(Color.FromRgb(71, 85, 105)), Margin = new Thickness(10, 0, 10, 0) };
        center.Children.Add(fsSep2);

        // Wall Page Navigation (iVMS-4200 Wall Navigation Engine)
        var btnFsPrev = CreateSmallHeaderButton("◀", "Previous set of cameras", () => NavigateWallPage(-1));
        _lblWallPageFs = new TextBlock
        {
            Text = "Page 1/1",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0)
        };
        var btnFsNext = CreateSmallHeaderButton("▶", "Next set of cameras", () => NavigateWallPage(1));
        _btnAutoTourFs = CreateSmallHeaderButton("🔄 Auto Tour", "Automatically cycle camera pages every 15 seconds", ToggleAutoTour);

        center.Children.Add(btnFsPrev);
        center.Children.Add(_lblWallPageFs);
        center.Children.Add(btnFsNext);
        center.Children.Add(_btnAutoTourFs);

        var fsZoomSep = new Border { Width = 1, Height = 20, Background = new SolidColorBrush(Color.FromRgb(71, 85, 105)), Margin = new Thickness(10, 0, 10, 0) };
        center.Children.Add(fsZoomSep);

        _lblFsActiveSlotDisplay = new TextBlock
        {
            Text = "Slot 1: ",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 2, 0)
        };
        center.Children.Add(_lblFsActiveSlotDisplay);

        var btnFsZoomOut = CreateSmallHeaderButton("➖", "Zoom Out (or Ctrl + Scroll Down)", ZoomOutActiveSlot);
        _lblFullscreenZoomDisplay = new TextBlock
        {
            Text = "1.0x",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 32,
            TextAlignment = TextAlignment.Center
        };
        var btnFsZoomIn = CreateSmallHeaderButton("➕", "Zoom In (or Ctrl + Scroll Up)", ZoomInActiveSlot);
        var btnFsBoxZoom = CreateSmallHeaderButton("📐 Box Zoom", "Selective Box Zoom: Draw rectangle to zoom into exact spot", () => StartSelectiveZoomForSlot(_cctvSelectedSlot));
        btnFsBoxZoom.Background = new SolidColorBrush(Color.FromRgb(30, 58, 138)); // Deep blue
        btnFsBoxZoom.Foreground = Brushes.White;
        var btnFsZoomReset = CreateSmallHeaderButton("🔄 Fit", "Reset Zoom to Fit", ResetZoomActiveSlot);

        center.Children.Add(btnFsZoomOut);
        center.Children.Add(_lblFullscreenZoomDisplay);
        center.Children.Add(btnFsZoomIn);
        center.Children.Add(btnFsBoxZoom);
        center.Children.Add(btnFsZoomReset);
        Grid.SetColumn(center, 1);
        grid.Children.Add(center);

        // Right: Prominent, Un-hidden Exit Fullscreen Button
        var btnExit = new Button
        {
            Content = "✕ Exit Fullscreen (Esc)",
            Height = 30,
            Padding = new Thickness(16, 0, 16, 0),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Background = SvllRed,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Exit fullscreen and return to workstation (Press Esc)"
        };
        btnExit.Click += (s, e) => ToggleCctvFullscreen(false);
        Grid.SetColumn(btnExit, 2);
        grid.Children.Add(btnExit);

        bar.Child = grid;
        return bar;
    }

    // ─── 2. LIVE VIDEO WALL VIEW (WIDER VIEW, RESIZABLE & COLLAPSIBLE SIDEBAR) ──
    private UIElement BuildCctvLiveView()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Control bar
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Split Body

        // Control bar
        var controlBar = BuildCctvLiveControlBar();
        Grid.SetRow(controlBar, 0);
        root.Children.Add(controlBar);

        // Body: Left Sidebar (Collapsible & Resizable) + Right Grid
        var bodyGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        _cctvSidebarCol = new ColumnDefinition { Width = new GridLength(380), MinWidth = 280, MaxWidth = 750 };
        bodyGrid.ColumnDefinitions.Add(_cctvSidebarCol); // Col 0: Sidebar
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) }); // Col 1: Splitter
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Col 2: Video Wall Grid

        _cctvSidebarBorder = BuildCctvSidebar() as Border ?? new Border();
        Grid.SetColumn(_cctvSidebarBorder, 0);
        bodyGrid.Children.Add(_cctvSidebarBorder);

        var splitter = new GridSplitter
        {
            Width = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromRgb(203, 213, 225)), // Slate-300
            Cursor = Cursors.SizeWE,
            ToolTip = "Drag to resize NVR and camera sidebar"
        };
        splitter.MouseEnter += (s, e) => splitter.Background = new SolidColorBrush(Color.FromRgb(56, 189, 248)); // Sky-400
        splitter.MouseLeave += (s, e) => splitter.Background = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        Grid.SetColumn(splitter, 1);
        bodyGrid.Children.Add(splitter);

        var rightGridArea = BuildCctvGridArea();
        Grid.SetColumn(rightGridArea, 2);
        bodyGrid.Children.Add(rightGridArea);

        Grid.SetRow(bodyGrid, 1);
        root.Children.Add(bodyGrid);

        return root;
    }

    private UIElement BuildCctvLiveControlBar()
    {
        var bar = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 6, 12, 6)
        };

        var barWrap = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 12, 2) };

        // 1. Sidebar Toggle Button: [ ◀ Hide Sidebar ] / [ ▶ Show Cameras ]
        _btnToggleSidebar = new Button
        {
            Content = "◀ Hide Sidebar",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Collapse or expand camera list sidebar for ultra-wide camera grid view"
        };
        _btnToggleSidebar.Click += (s, e) => ToggleCctvSidebar();
        leftStack.Children.Add(_btnToggleSidebar);

        // 2. Grid Layout Buttons
        leftStack.Children.Add(new TextBlock
        {
            Text = "Layout: ",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0)
        });

        leftStack.Children.Add(CreateGridModeButton("1x1", 1));
        leftStack.Children.Add(CreateGridModeButton("2x2 (4)", 4));
        leftStack.Children.Add(CreateGridModeButton("3x3 (9)", 9));
        leftStack.Children.Add(CreateGridModeButton("4x4 (16)", 16));
        leftStack.Children.Add(CreateGridModeButton("5x5 (25)", 25));
        leftStack.Children.Add(CreateGridModeButton("6x6 (36)", 36));

        _btnBackToMultiGridTop = new Button
        {
            Content = "◀ Back to Multi-Grid",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(6, 0, 0, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Visibility = (_cctvGridSize == 1) ? Visibility.Visible : Visibility.Collapsed,
            ToolTip = "Exit 1x1 Focus view and return to Multi-Grid (Double-click or scroll down also exits)"
        };
        _btnBackToMultiGridTop.Click += (s, e) =>
        {
            SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
        };
        leftStack.Children.Add(_btnBackToMultiGridTop);
        barWrap.Children.Add(leftStack);

        // 3. Master Feeds Controls (Open All Selected NVR / Stop All / Snap All)
        var masterStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 12, 2) };
        _btnLiveOpenAll = new Button
        {
            Content = "▶ Open Selected NVR",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(22, 101, 52)), // Emerald green
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Select an NVR/DVR in the left sidebar and click here to open ALL cameras of that device"
        };
        _btnLiveOpenAll.Click += (s, e) => OpenAllCameras();
        masterStack.Children.Add(_btnLiveOpenAll);

        var btnStopAllFeeds = new Button
        {
            Content = "⏹ Stop All",
            Height = 28,
            Padding = new Thickness(8, 0, 8, 0),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Stop all active video streams to save network bandwidth"
        };
        btnStopAllFeeds.Click += (s, e) => StopAllCameraFeeds();
        masterStack.Children.Add(btnStopAllFeeds);

        var btnSnapAllFeeds = new Button
        {
            Content = "📸 Snap All",
            Height = 28,
            Padding = new Thickness(8, 0, 8, 0),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Capture high-resolution snapshots from all active cameras at once"
        };
        btnSnapAllFeeds.Click += (s, e) => CaptureAllSnapshots();
        masterStack.Children.Add(btnSnapAllFeeds);
        barWrap.Children.Add(masterStack);

        // 4. Wall Page Navigation & Auto-Tour (iVMS-4200 Wall Navigation Engine)
        var wallPageStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 12, 2) };
        var btnPrevWallPage = CreateSmallHeaderButton("◀", "Previous camera page", () => NavigateWallPage(-1));
        _lblWallPageLive = new TextBlock
        {
            Text = "Page 1/1",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0)
        };
        var btnNextWallPage = CreateSmallHeaderButton("▶", "Next camera page", () => NavigateWallPage(1));
        _btnAutoTourLive = CreateSmallHeaderButton("🔄 Auto Tour (15s)", "Automatically cycle camera sets every 15 seconds", ToggleAutoTour);

        wallPageStack.Children.Add(btnPrevWallPage);
        wallPageStack.Children.Add(_lblWallPageLive);
        wallPageStack.Children.Add(btnNextWallPage);
        wallPageStack.Children.Add(_btnAutoTourLive);
        barWrap.Children.Add(wallPageStack);

        // 5. Zoom & Selective Magnification Controls Group
        var zoomStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 12, 2) };
        _lblLiveActiveSlotDisplay = new TextBlock
        {
            Text = "Slot 1: ",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 2, 0)
        };
        zoomStack.Children.Add(_lblLiveActiveSlotDisplay);

        var btnZoomOut = CreateSmallHeaderButton("➖", "Zoom Out (or Ctrl + Scroll Down)", ZoomOutActiveSlot);
        _lblLiveZoomDisplay = new TextBlock
        {
            Text = "1.0x",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 32,
            TextAlignment = TextAlignment.Center
        };
        var btnZoomIn = CreateSmallHeaderButton("➕", "Zoom In (or Ctrl + Scroll Up)", ZoomInActiveSlot);
        var btnBoxZoom = CreateSmallHeaderButton("📐 Box Zoom", "Selective Box Zoom: Click and drag a marquee box to zoom into that exact area", () => StartSelectiveZoomForSlot(_cctvSelectedSlot));
        btnBoxZoom.Background = new SolidColorBrush(Color.FromRgb(239, 246, 255));
        btnBoxZoom.Foreground = SvllBlue;
        var btnResetZoom = CreateSmallHeaderButton("🔄 Fit", "Reset Zoom to Fit", ResetZoomActiveSlot);

        zoomStack.Children.Add(btnZoomOut);
        zoomStack.Children.Add(_lblLiveZoomDisplay);
        zoomStack.Children.Add(btnZoomIn);
        zoomStack.Children.Add(btnBoxZoom);
        zoomStack.Children.Add(btnResetZoom);
        barWrap.Children.Add(zoomStack);

        // 6. Mid Stack: Stream Engine & Fullscreen
        var midStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 12, 2), VerticalAlignment = VerticalAlignment.Center };
        midStack.Children.Add(new TextBlock
        {
            Text = "Engine: ",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0)
        });

        _cctvEngineCombo = new ComboBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 26, 4), VerticalContentAlignment = VerticalAlignment.Center };
        _cctvEngineCombo.Items.Add("⚡ Smooth Hardware Stream (RTSP 30 FPS)");
        _cctvEngineCombo.Items.Add("📷 Low-Bandwidth Snapshot Mode");
        _cctvEngineCombo.SelectedIndex = 0;
        _cctvEngineCombo.SelectionChanged += (s, e) =>
        {
            _cctvUseSmoothStreaming = (_cctvEngineCombo.SelectedIndex == 0);
            RebuildCctvGrid();
            TriggerImmediateStreamStart();
        };
        midStack.Children.Add(_cctvEngineCombo);

        var btnFsTool = new Button
        {
            Content = "⛶ Fullscreen Wall",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(8, 0, 0, 0),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Enter borderless multi-camera video wall (Press Esc to go back)"
        };
        btnFsTool.Click += (s, e) => ToggleCctvFullscreen();
        midStack.Children.Add(btnFsTool);

        barWrap.Children.Add(midStack);

        // 7. Right Counters
        var countersStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };
        _cctvTotalNvrsCounter = CreateMetricLabel("NVRs", "0");
        _cctvTotalChannelsCounter = CreateMetricLabel("Channels", "0");
        _cctvActiveFeedsCounter = CreateMetricLabel("Active Feeds", "0");
        countersStack.Children.Add(_cctvTotalNvrsCounter);
        countersStack.Children.Add(_cctvTotalChannelsCounter);
        countersStack.Children.Add(_cctvActiveFeedsCounter);
        barWrap.Children.Add(countersStack);

        bar.Child = barWrap;
        return bar;
    }

    private void ToggleCctvSidebar()
    {
        _isSidebarCollapsed = !_isSidebarCollapsed;

        if (_isSidebarCollapsed)
        {
            _cctvSidebarCol.Width = new GridLength(0);
            _cctvSidebarBorder.Visibility = Visibility.Collapsed;
            _btnToggleSidebar.Content = "▶ Show Cameras";
            _btnToggleSidebar.Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 58, 138)) : new SolidColorBrush(Color.FromRgb(239, 246, 255));
            _btnToggleSidebar.Foreground = IsDarkMode ? Brushes.White : SvllBlue;
        }
        else
        {
            _cctvSidebarCol.Width = new GridLength(320);
            _cctvSidebarBorder.Visibility = Visibility.Visible;
            _btnToggleSidebar.Content = "◀ Hide Sidebar";
            _btnToggleSidebar.Background = CctvSurfaceBrush;
            _btnToggleSidebar.Foreground = TextDark;
        }
    }

    // ─── FULLSCREEN SURVEILLANCE & NON-OVERLAPPING EXIT CONTROLS ─────────────
    private void ToggleCctvFullscreen(bool? forceState = null)
    {
        bool targetState = forceState ?? !_isCctvFullscreen;
        if (targetState == _isCctvFullscreen) return;

        _isCctvFullscreen = targetState;

        if (_isCctvFullscreen)
        {
            _savedWindowState = this.WindowState;
            _savedWindowStyle = this.WindowStyle;
            _savedResizeMode = this.ResizeMode;
            _savedNavVisibility = _navPanel?.Visibility ?? Visibility.Visible;

            // Hide main app navigation panel and normal header
            if (_navPanel != null) _navPanel.Visibility = Visibility.Collapsed;
            if (_cctvHeaderElement != null) _cctvHeaderElement.Visibility = Visibility.Collapsed;

            // Show dedicated Fullscreen top bar in Row 0 (never overlaps or hides behind VideoView HWND)
            if (_fullscreenTopBar != null) _fullscreenTopBar.Visibility = Visibility.Visible;

            _cctvRootGrid.Margin = new Thickness(0);

            this.WindowStyle = WindowStyle.None;
            this.WindowState = WindowState.Maximized;

            // Automatically collapse sidebar for full ultra-wide video wall
            if (!_isSidebarCollapsed)
            {
                _cctvSidebarCol.Width = new GridLength(0);
                _cctvSidebarBorder.Visibility = Visibility.Collapsed;
                _btnToggleSidebar.Content = "▶ Show Cameras";
            }
        }
        else
        {
            this.WindowStyle = _savedWindowStyle;
            this.WindowState = _savedWindowState;
            this.ResizeMode = _savedResizeMode;

            if (_navPanel != null) _navPanel.Visibility = _savedNavVisibility;
            if (_cctvHeaderElement != null) _cctvHeaderElement.Visibility = Visibility.Visible;
            if (_fullscreenTopBar != null) _fullscreenTopBar.Visibility = Visibility.Collapsed;

            _cctvRootGrid.Margin = new Thickness(10);

            if (!_isSidebarCollapsed)
            {
                _cctvSidebarCol.Width = new GridLength(320);
                _cctvSidebarBorder.Visibility = Visibility.Visible;
                _btnToggleSidebar.Content = "◀ Hide Sidebar";
            }
        }
    }

    private readonly List<(Button Btn, int Cells)> _gridModeButtons = new();

    private Button CreateGridModeButton(string label, int totalCells)
    {
        var btn = new Button
        {
            Content = label,
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 4, 0),
            FontSize = 11,
            FontWeight = (_cctvGridSize == totalCells) ? FontWeights.Bold : FontWeights.Normal,
            Background = (_cctvGridSize == totalCells) ? SvllBlue : (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : Brushes.White),
            Foreground = (_cctvGridSize == totalCells) ? Brushes.White : TextDark,
            BorderBrush = (_cctvGridSize == totalCells) ? SvllBlue : BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };

        _gridModeButtons.Add((btn, totalCells));

        btn.Click += (s, e) =>
        {
            if (totalCells > 1) _previousMultiGridSize = totalCells;
            SetCctvGridLayout(totalCells);
        };
        return btn;
    }

    private TextBlock CreateMetricLabel(string title, string value)
    {
        return new TextBlock
        {
            Text = $"{title}: {value}  •  ",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle
        };
    }

    // ─── 3. Left Sidebar: NVR & Camera Tree ──────────────────────────────────
    private UIElement BuildCctvSidebar()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12)
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Fav / All Filter Tabs
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Search Box
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Quick actions (Backup / Import)
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 3: Scrollable tree

        // 0. Fav / All Filter Tabs
        var tabRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _btnFilterAllHubs = new Button
        {
            Content = "🌐 All Hubs",
            Height = 26,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnFilterAllHubs.Click += (s, e) => SetSidebarFavoriteFilter(false);
        Grid.SetColumn(_btnFilterAllHubs, 0);
        tabRow.Children.Add(_btnFilterAllHubs);

        _btnFilterFavHubs = new Button
        {
            Content = "⭐ Favorites (0)",
            Height = 26,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        _btnFilterFavHubs.Click += (s, e) => SetSidebarFavoriteFilter(true);
        Grid.SetColumn(_btnFilterFavHubs, 2);
        tabRow.Children.Add(_btnFilterFavHubs);

        Grid.SetRow(tabRow, 0);
        grid.Children.Add(tabRow);

        // 1. Search Input Container with Watermark and Clear Button
        var searchHost = new Grid { Margin = new Thickness(0, 0, 0, 8), Height = 32 };

        _cctvSearchBox = new TextBox
        {
            Height = 32,
            FontSize = 11.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(28, 0, 26, 0),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Background = CctvSurfaceBrush,
            Foreground = TextDark
        };
        searchHost.Children.Add(_cctvSearchBox);

        var icoSearch = new TextBlock
        {
            Text = "🔍",
            FontSize = 11,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(8, 0, 0, 0),
            IsHitTestVisible = false
        };
        searchHost.Children.Add(icoSearch);

        var placeholderSearch = new TextBlock
        {
            Text = "Search NVR name, campus, IP or channel...",
            FontSize = 11,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(28, 0, 0, 0),
            IsHitTestVisible = false
        };
        searchHost.Children.Add(placeholderSearch);

        var btnClearSearch = new Button
        {
            Content = "✕",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 24,
            Height = 24,
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            ToolTip = "Clear search filter"
        };
        btnClearSearch.Click += (s, e) =>
        {
            _cctvSearchBox.Text = "";
            _cctvSearchBox.Focus();
        };
        searchHost.Children.Add(btnClearSearch);

        _cctvSearchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _cctvSearchDebounceTimer.Tick += (s, e) =>
        {
            _cctvSearchDebounceTimer.Stop();
            ApplyCctvSidebarFilter();
        };
        _cctvSearchBox.TextChanged += (s, e) =>
        {
            bool hasText = !string.IsNullOrEmpty(_cctvSearchBox.Text);
            placeholderSearch.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            btnClearSearch.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
            _cctvSearchDebounceTimer.Stop();
            _cctvSearchDebounceTimer.Start();
        };
        Grid.SetRow(searchHost, 1);
        grid.Children.Add(searchHost);

        // 2. Export / Import Row
        var expImpRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        expImpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        expImpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        expImpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var btnExport = new Button
        {
            Content = "📤 Backup NVRs",
            Height = 26,
            FontSize = 11,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        btnExport.Click += (s, e) => ExportNvrList();
        Grid.SetColumn(btnExport, 0);
        expImpRow.Children.Add(btnExport);

        var btnImport = new Button
        {
            Content = "📥 Import NVRs",
            Height = 26,
            FontSize = 11,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        btnImport.Click += (s, e) => ImportNvrList();
        Grid.SetColumn(btnImport, 2);
        expImpRow.Children.Add(btnImport);

        Grid.SetRow(expImpRow, 2);
        grid.Children.Add(expImpRow);

        // 3. Scrollable NVR Tree
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _cctvNvrTreePanel = new StackPanel();
        scroll.Content = _cctvNvrTreePanel;
        Grid.SetRow(scroll, 3);
        grid.Children.Add(scroll);

        card.Child = grid;
        RefreshCctvTree();

        return card;
    }

    private void SetSidebarFavoriteFilter(bool showFavs)
    {
        _cctvShowOnlyFavorites = showFavs;
        if (_btnFilterAllHubs != null && _btnFilterFavHubs != null)
        {
            if (_cctvShowOnlyFavorites)
            {
                _btnFilterFavHubs.Background = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // Gold
                _btnFilterFavHubs.Foreground = Brushes.White;
                _btnFilterFavHubs.BorderThickness = new Thickness(0);

                _btnFilterAllHubs.Background = CctvSurfaceBrush;
                _btnFilterAllHubs.Foreground = TextDark;
                _btnFilterAllHubs.BorderBrush = BorderMuted;
                _btnFilterAllHubs.BorderThickness = new Thickness(1);
            }
            else
            {
                _btnFilterAllHubs.Background = SvllBlue;
                _btnFilterAllHubs.Foreground = Brushes.White;
                _btnFilterAllHubs.BorderThickness = new Thickness(0);

                _btnFilterFavHubs.Background = CctvSurfaceBrush;
                _btnFilterFavHubs.Foreground = TextDark;
                _btnFilterFavHubs.BorderBrush = BorderMuted;
                _btnFilterFavHubs.BorderThickness = new Thickness(1);
            }
        }
        _cctvSidebarPage = 0;
        ApplyCctvSidebarFilter();
        int totalCams = GetAllAvailableCameras(_cctvShowOnlyFavorites).Count;
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCams / (double)_cctvGridSize));
        UpdateWallPageLabel(totalPages, totalCams);
    }

    private void RefreshCctvTree()
    {
        if (_cctvNvrTreePanel == null) return;
        _cctvNvrTreePanel.Children.Clear();
        _sidebarCards.Clear();
        _sidebarCardCache.Clear();
        _allSidebarDevices.Clear();

        var devices = NvrDeviceStorage.Instance.GetDevices();
        _allSidebarDevices.AddRange(devices);

        int totalCh = 0;
        int favCount = 0;
        foreach (var d in devices)
        {
            totalCh += d.ChannelCount;
            if (d.IsFavorite) favCount++;
        }

        if (_cctvTotalNvrsCounter != null) _cctvTotalNvrsCounter.Text = $"NVRs: {devices.Count}  •  ";
        if (_cctvTotalChannelsCounter != null) _cctvTotalChannelsCounter.Text = $"Channels: {totalCh}  •  ";
        if (_cctvActiveFeedsCounter != null) _cctvActiveFeedsCounter.Text = $"Active Feeds: {_cctvSlots.Count}  •  ";
        if (_btnFilterFavHubs != null) _btnFilterFavHubs.Content = $"⭐ Favorites ({favCount})";

        if (devices.Count == 0)
        {
            _cctvNvrTreePanel.Children.Add(new TextBlock
            {
                Text = "No NVR/DVR devices registered.\nClick '+ Add NVR / DVR' above to add your first camera hub.",
                FontSize = 11.5,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8, 12, 8, 12)
            });
            return;
        }

        _cctvNoSearchResultsMessage = new TextBlock
        {
            Text = "🔍 No matching NVRs or cameras found.\nTry a different search term or switch to 'All Hubs'.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 16, 8, 16),
            Visibility = Visibility.Collapsed
        };

        ApplyCctvSidebarFilter();
    }

    private NvrSidebarCardItem GetOrCreateSidebarCard(NvrDevice device)
    {
        if (!_sidebarCardCache.TryGetValue(device.Id, out var cardItem))
        {
            cardItem = BuildNvrSidebarCard(device);
            _sidebarCardCache[device.Id] = cardItem;
            _sidebarCards.Add(cardItem);
        }
        return cardItem;
    }

    private void ApplyCctvSidebarFilter()
    {
        if (_cctvNvrTreePanel == null) return;
        string filter = _cctvSearchBox?.Text?.Trim().ToLower() ?? "";
        bool hasFilter = !string.IsNullOrWhiteSpace(filter);

        int favCount = 0;
        var matchedDevices = new List<(NvrDevice Device, bool AutoExpandChannels)>(_allSidebarDevices.Count);

        foreach (var dev in _allSidebarDevices)
        {
            if (dev.IsFavorite) favCount++;
            if (_cctvShowOnlyFavorites && !dev.IsFavorite) continue;

            if (!hasFilter)
            {
                matchedDevices.Add((dev, false));
                continue;
            }

            bool nvrMatch = dev.Name.ToLower().Contains(filter) ||
                            dev.Location.ToLower().Contains(filter) ||
                            dev.SubLocation.ToLower().Contains(filter) ||
                            dev.Host.ToLower().Contains(filter) ||
                            dev.OwnerName.ToLower().Contains(filter);

            bool chMatch = dev.Channels.Any(c => c.CustomName.ToLower().Contains(filter) ||
                                                 $"ch {c.ChannelNumber}".Contains(filter) ||
                                                 $"channel {c.ChannelNumber}".Contains(filter));

            if (nvrMatch || chMatch)
            {
                matchedDevices.Add((dev, chMatch));
            }
        }

        int totalPages = Math.Max(1, (int)Math.Ceiling(matchedDevices.Count / (double)CctvSidebarPageSize));
        if (_cctvSidebarPage >= totalPages) _cctvSidebarPage = totalPages - 1;
        if (_cctvSidebarPage < 0) _cctvSidebarPage = 0;

        int startIdx = hasFilter ? 0 : (_cctvSidebarPage * CctvSidebarPageSize);
        int sliceLen = hasFilter ? Math.Min(24, matchedDevices.Count) : Math.Min(CctvSidebarPageSize, Math.Max(0, matchedDevices.Count - startIdx));
        int endIdx = startIdx + sliceLen;

        _cctvNvrTreePanel.Children.Clear();

        if (!hasFilter && matchedDevices.Count > CctvSidebarPageSize)
        {
            var pagerBorder = new Border
            {
                Tag = "CCTV_PAGER",
                Background = CctvAltSurfaceBrush,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var pagerGrid = new Grid();
            pagerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pagerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pagerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnPrev = new Button
            {
                Content = "◀ Prev",
                Height = 22,
                Padding = new Thickness(8, 0, 8, 0),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Background = CctvSurfaceBrush,
                Foreground = TextDark,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                IsEnabled = _cctvSidebarPage > 0,
                Cursor = Cursors.Hand
            };
            btnPrev.Click += (_, _) => { _cctvSidebarPage = Math.Max(0, _cctvSidebarPage - 1); ApplyCctvSidebarFilter(); };
            Grid.SetColumn(btnPrev, 0);
            pagerGrid.Children.Add(btnPrev);

            var lblInfo = new TextBlock
            {
                Text = $"Hubs {startIdx + 1}-{endIdx} of {matchedDevices.Count} (Pg {_cctvSidebarPage + 1}/{totalPages})",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = TextSubtle,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lblInfo, 1);
            pagerGrid.Children.Add(lblInfo);

            var btnNext = new Button
            {
                Content = "Next ▶",
                Height = 22,
                Padding = new Thickness(8, 0, 8, 0),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Background = CctvSurfaceBrush,
                Foreground = TextDark,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                IsEnabled = _cctvSidebarPage < totalPages - 1,
                Cursor = Cursors.Hand
            };
            btnNext.Click += (_, _) => { _cctvSidebarPage = Math.Min(totalPages - 1, _cctvSidebarPage + 1); ApplyCctvSidebarFilter(); };
            Grid.SetColumn(btnNext, 2);
            pagerGrid.Children.Add(btnNext);

            pagerBorder.Child = pagerGrid;
            _cctvNvrTreePanel.Children.Add(pagerBorder);
        }

        // Lazy-instantiate and render ONLY the current page's NVR cards (14 max instead of 46 synchronous cards)
        for (int i = startIdx; i < endIdx; i++)
        {
            var (dev, autoExpand) = matchedDevices[i];
            var cardItem = GetOrCreateSidebarCard(dev);
            cardItem.Card.Visibility = Visibility.Visible;
            if (autoExpand)
            {
                cardItem.Expander.IsExpanded = true;
                cardItem.EnsureChannelsPopulated();
            }
            _cctvNvrTreePanel.Children.Add(cardItem.Card);
        }

        if (_btnFilterFavHubs != null) _btnFilterFavHubs.Content = $"⭐ Favorites ({favCount})";

        if (_cctvNoSearchResultsMessage != null)
        {
            if (matchedDevices.Count == 0)
            {
                _cctvNoSearchResultsMessage.Text = _cctvShowOnlyFavorites
                    ? "⭐ No favorite NVRs selected yet.\nClick the ☆ star on any NVR card to mark it as favorite."
                    : $"🔍 No NVRs or cameras matching '{_cctvSearchBox?.Text}'.\nTry searching by campus, IP, or channel name.";
                _cctvNoSearchResultsMessage.Visibility = Visibility.Visible;
                _cctvNvrTreePanel.Children.Add(_cctvNoSearchResultsMessage);
            }
            else
            {
                _cctvNoSearchResultsMessage.Visibility = Visibility.Collapsed;
            }
        }
    }

    private static Button CreateCardActionButton(string text, string tooltip, Action action, bool isPrimary = false, bool isDanger = false)
    {
        var btn = new Button
        {
            Content = text,
            Height = 22,
            Padding = new Thickness(7, 0, 7, 0),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 4, 4),
            ToolTip = tooltip
        };

        if (isPrimary)
        {
            btn.Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(49, 46, 129)) : new SolidColorBrush(Color.FromRgb(238, 242, 255));
            btn.Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(199, 210, 254)) : new SolidColorBrush(Color.FromRgb(67, 56, 202));
            btn.BorderBrush = IsDarkMode ? new SolidColorBrush(Color.FromRgb(99, 102, 241)) : new SolidColorBrush(Color.FromRgb(199, 210, 254));
        }
        else if (isDanger)
        {
            btn.Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(127, 29, 29)) : new SolidColorBrush(Color.FromRgb(254, 242, 242));
            btn.Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(254, 202, 202)) : new SolidColorBrush(Color.FromRgb(185, 28, 28));
            btn.BorderBrush = IsDarkMode ? new SolidColorBrush(Color.FromRgb(220, 38, 38)) : new SolidColorBrush(Color.FromRgb(254, 202, 202));
        }
        else
        {
            btn.Background = CctvSurfaceBrush;
            btn.Foreground = IsDarkMode ? TextDark : new SolidColorBrush(Color.FromRgb(51, 65, 85));
            btn.BorderBrush = BorderMuted;
        }

        btn.Click += (s, e) =>
        {
            e.Handled = true;
            action();
        };
        return btn;
    }

    private static Border CreateMiniChannelAction(string text, Brush bg, Brush fg, string tooltip, Action action)
    {
        var border = new Border
        {
            Background = bg,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = fg
            }
        };
        border.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            action();
        };
        return border;
    }

    private void SelectSidebarNvr(NvrDevice? device)
    {
        _selectedCctvNvr = device;
        _selectedCctvNvrId = device?.Id;

        foreach (var item in _sidebarCards)
        {
            bool isSel = device != null && string.Equals(item.Device.Id, device.Id, StringComparison.OrdinalIgnoreCase);
            item.Card.BorderBrush = isSel
                ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(56, 189, 248)) : SvllBlue)
                : BorderMuted;
            item.Card.BorderThickness = new Thickness(isSel ? 2 : 1);
            item.Card.Background = isSel
                ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 58, 138)) : new SolidColorBrush(Color.FromRgb(239, 246, 255)))
                : (IsDarkMode ? BgCardAlt : new SolidColorBrush(Color.FromRgb(248, 250, 252)));
        }

        string shortLabel = device != null
            ? $"▶ Open All ({device.ChannelCount} Ch)"
            : "▶ Open Selected NVR";
        string fullTip = device != null
            ? $"Open ALL {device.ChannelCount} cameras from selected NVR: {device.Name} ({device.CleanHost})"
            : "Select an NVR/DVR in the left sidebar and click here to open ALL cameras of that device";

        if (_btnLiveOpenAll != null)
        {
            _btnLiveOpenAll.Content = shortLabel;
            _btnLiveOpenAll.ToolTip = fullTip;
        }
        if (_btnFsOpenAll != null)
        {
            _btnFsOpenAll.Content = shortLabel;
            _btnFsOpenAll.ToolTip = fullTip;
        }
    }

    private NvrSidebarCardItem BuildNvrSidebarCard(NvrDevice device)
    {
        bool isSelected = !string.IsNullOrEmpty(_selectedCctvNvrId) && string.Equals(_selectedCctvNvrId, device.Id, StringComparison.OrdinalIgnoreCase);
        if (isSelected)
        {
            _selectedCctvNvr = device;
        }

        var container = new Border
        {
            Background = isSelected
                ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 58, 138)) : new SolidColorBrush(Color.FromRgb(239, 246, 255)))
                : (IsDarkMode ? BgCardAlt : new SolidColorBrush(Color.FromRgb(248, 250, 252))),
            BorderBrush = isSelected
                ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(56, 189, 248)) : SvllBlue)
                : BorderMuted,
            BorderThickness = new Thickness(isSelected ? 2 : 1),
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 0, 0, 8),
            Padding = new Thickness(10, 8, 10, 8),
            Cursor = Cursors.Hand
        };
        container.PreviewMouseLeftButtonDown += (s, e) =>
        {
            SelectSidebarNvr(device);
        };

        var rootStack = new StackPanel();

        // ── 1. Full-Width Title Row: Star Fav + Wrapped Name + Channel Pill Badge ──
        var titleRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Star
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name (Wraps)
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Pill Badge

        var btnFav = new Button
        {
            Content = device.IsFavorite ? "⭐" : "☆",
            FontSize = 13,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Foreground = device.IsFavorite ? new SolidColorBrush(Color.FromRgb(245, 158, 11)) : TextSubtle,
            ToolTip = device.IsFavorite ? "Favorited NVR (Click to remove from favorites)" : "Click to mark as Favorite NVR"
        };
        Grid.SetColumn(btnFav, 0);
        titleRow.Children.Add(btnFav);

        var txtNvrName = new TextBlock
        {
            Text = "🏢 " + device.Name,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap, // FULL NAME NEVER CLIPPED!
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = $"🏢 {device.Name}\n📍 {device.Location} • {device.SubLocation}\nIP: {device.CleanHost}:{device.HttpPort} ({device.GetBrandDisplayName()})\nOwner: {device.OwnerName}\nChannels: {device.ChannelCount}"
        };
        Grid.SetColumn(txtNvrName, 1);
        titleRow.Children.Add(txtNvrName);

        var chBadge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(224, 242, 254)), // Sky-100
            BorderBrush = new SolidColorBrush(Color.FromRgb(186, 230, 253)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            ToolTip = $"{device.ChannelCount} video channels available",
            Child = new TextBlock
            {
                Text = $"{device.ChannelCount} Ch",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = SvllBlue
            }
        };
        Grid.SetColumn(chBadge, 2);
        titleRow.Children.Add(chBadge);
        rootStack.Children.Add(titleRow);

        // ── 2. Metadata: Location & Connection Info (Wrapped, Full Width) ──
        if (!string.IsNullOrWhiteSpace(device.Location) || !string.IsNullOrWhiteSpace(device.SubLocation))
        {
            rootStack.Children.Add(new TextBlock
            {
                Text = $"📍 {device.Location}" + (!string.IsNullOrWhiteSpace(device.SubLocation) ? $" • {device.SubLocation}" : ""),
                FontSize = 10,
                Foreground = SvllBlue,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(20, 0, 0, 2),
                TextWrapping = TextWrapping.Wrap
            });
        }

        string ownerInfo = !string.IsNullOrWhiteSpace(device.OwnerName) ? $"  •  👤 {device.OwnerName}" : "";
        rootStack.Children.Add(new TextBlock
        {
            Text = $"🌐 {device.CleanHost}:{device.HttpPort}  •  {device.GetBrandDisplayName()}{ownerInfo}",
            FontSize = 9.5,
            Foreground = TextSubtle,
            Margin = new Thickness(20, 0, 0, 6),
            TextWrapping = TextWrapping.Wrap
        });

        // ── 3. Dedicated Action Toolbar Row (Full Width, No Squeezing!) ──
        var actToolbar = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(20, 0, 0, 4)
        };

        var btnOpenAll = CreateCardActionButton("▶ Open All", $"Open all {device.ChannelCount} camera feeds into the surveillance wall", () => OpenAllChannelsFromNvr(device), isPrimary: true);
        actToolbar.Children.Add(btnOpenAll);

        var btnTest = CreateCardActionButton("⚡ Ping", "Test connectivity & RTSP stream ports", async () =>
        {
            var res = await NvrStreamHelper.TestConnectivityAsync(device);
            MessageBox.Show(res.Message, $"NVR Diagnostic: {device.Name}", MessageBoxButton.OK,
                res.OverallSuccess ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
        actToolbar.Children.Add(btnTest);

        var btnWeb = CreateCardActionButton("🌐 Web", "Open NVR web console in browser", () =>
        {
            string url = NvrStreamHelper.BuildWebPortalUrl(device);
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
        });
        actToolbar.Children.Add(btnWeb);

        var btnEdit = CreateCardActionButton("✏️ Edit", "Edit configuration, IP, ports or credentials", () =>
        {
            var dlg = new NvrEditorDialog(device, this);
            if (dlg.ShowDialog() == true)
            {
                RefreshCctvTree();
                RebuildCctvGrid();
            }
        });
        actToolbar.Children.Add(btnEdit);

        var btnDel = CreateCardActionButton("🗑️ Del", "Remove NVR from workstation", () =>
        {
            if (MessageBox.Show($"Are you sure you want to remove '{device.Name}'?\nSaved credentials for this NVR will be erased.",
                "Confirm Removal", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                NvrDeviceStorage.Instance.DeleteDevice(device.Id);
                var keysToRemove = _cctvSlots.Where(kvp => kvp.Value.Device.Id == device.Id).Select(kvp => kvp.Key).ToList();
                foreach (var k in keysToRemove) ClearSlot(k);
                RefreshCctvTree();
                RebuildCctvGrid();
            }
        }, isDanger: true);
        actToolbar.Children.Add(btnDel);

        rootStack.Children.Add(actToolbar);

        // ── 4. Expandable Camera Channels List ──
        var expander = new Expander
        {
            Header = $"Cameras ({device.ChannelCount} Channels)",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            IsExpanded = false,
            Margin = new Thickness(0, 2, 0, 0)
        };

        var chListStack = new StackPanel { Margin = new Thickness(4, 4, 0, 0) };

        void PopulateChannelItems()
        {
            if (chListStack.Children.Count > 0) return;
            for (int i = 1; i <= device.ChannelCount; i++)
            {
                int chNum = i;
                string chName = device.GetChannelName(chNum);

                var chRow = new Border
                {
                    Background = Brushes.Transparent,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 4, 6, 4),
                    Margin = new Thickness(0, 1, 0, 1),
                    Cursor = Cursors.Hand
                };

                var chGrid = new Grid();
                chGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                chGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var lblCh = new TextBlock
                {
                    Text = $"📹 Ch {chNum:D2}: {chName}",
                    FontSize = 11,
                    Foreground = TextDark,
                    TextWrapping = TextWrapping.Wrap, // FULL CHANNEL NAME, NO CUT OFF!
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = $"📹 Ch {chNum:D2}: {chName} ({device.Name})\n• Double-click to stream to slot #{_cctvSelectedSlot + 1}\n• Click [▶ Live] to stream\n• Click [⏪ Play] to view recordings"
                };
                Grid.SetColumn(lblCh, 0);
                chGrid.Children.Add(lblCh);

                var actionRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                var btnView = CreateMiniChannelAction("▶ Live",
                    new SolidColorBrush(Color.FromRgb(238, 242, 255)),
                    new SolidColorBrush(Color.FromRgb(67, 56, 202)),
                    $"Stream Ch {chNum:D2} to slot #{_cctvSelectedSlot + 1}",
                    () => AssignChannelToSlot(_cctvSelectedSlot, device, chNum));
                actionRow.Children.Add(btnView);

                var btnPlay = CreateMiniChannelAction("⏪ Play",
                    new SolidColorBrush(Color.FromRgb(245, 243, 255)),
                    new SolidColorBrush(Color.FromRgb(124, 58, 237)),
                    $"Open Playback Studio for Ch {chNum:D2}",
                    () => LaunchPlaybackForCamera(device, chNum));
                actionRow.Children.Add(btnPlay);

                Grid.SetColumn(actionRow, 1);
                chGrid.Children.Add(actionRow);

                chRow.Child = chGrid;
                chRow.MouseEnter += (s, e) => chRow.Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
                chRow.MouseLeave += (s, e) => chRow.Background = Brushes.Transparent;
                chRow.MouseLeftButtonDown += (s, e) =>
                {
                    AssignChannelToSlot(_cctvSelectedSlot, device, chNum);
                    e.Handled = true;
                };

                chListStack.Children.Add(chRow);
            }
        }

        expander.Expanded += (s, e) => PopulateChannelItems();
        expander.Content = chListStack;
        rootStack.Children.Add(expander);

        container.Child = rootStack;

        // Wire Favorite Click
        btnFav.Click += (s, e) =>
        {
            bool isFav = NvrDeviceStorage.Instance.ToggleFavorite(device.Id);
            device.IsFavorite = isFav;
            btnFav.Content = isFav ? "⭐" : "☆";
            btnFav.Foreground = isFav ? new SolidColorBrush(Color.FromRgb(245, 158, 11)) : TextSubtle;
            btnFav.ToolTip = isFav ? "Favorited NVR (Click to remove from favorites)" : "Click to mark as Favorite NVR";
            ApplyCctvSidebarFilter();
        };

        return new NvrSidebarCardItem
        {
            Device = device,
            Card = container,
            Expander = expander,
            EnsureChannelsPopulated = PopulateChannelItems,
            FavButton = btnFav
        };
    }

    private UIElement BuildNvrTreeItem(NvrDevice device)
    {
        return BuildNvrSidebarCard(device).Card;
    }

    private Button CreateSmallIconButton(string glyph, string tooltip, Action action)
    {
        var btn = new Button
        {
            Content = glyph,
            Width = 24,
            Height = 24,
            FontSize = 10.5,
            Margin = new Thickness(2, 0, 0, 0),
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            ToolTip = tooltip,
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => action();
        return btn;
    }

    private static Button CreateSmallHeaderButton(string content, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Content = content,
            Height = 24,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(2, 0, 2, 0),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = tooltip
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    // ─── Digital Zoom, Selective Marquee & Pan Engine (iVMS-4200 Standard) ────
    private CameraSlotZoomState GetSlotZoomState(int slotIndex)
    {
        if (!_slotZoomStates.TryGetValue(slotIndex, out var state))
        {
            state = new CameraSlotZoomState();
            _slotZoomStates[slotIndex] = state;
        }
        return state;
    }

    private void ApplySlotZoomAndPan(int slotIndex)
    {
        var state = GetSlotZoomState(slotIndex);
        state.Zoom = Math.Clamp(state.Zoom, 1.0f, 8.0f);

        if (!_cellUiCache.TryGetValue(slotIndex, out var cell)) return;

        double viewW = cell.FeedHost.ActualWidth > 10 ? cell.FeedHost.ActualWidth : 320;
        double viewH = cell.FeedHost.ActualHeight > 10 ? cell.FeedHost.ActualHeight : 240;

        if (state.Zoom <= 1.01f)
        {
            state.Zoom = 1.0f;
            state.PanX = 0;
            state.PanY = 0;

            if (cell.VlcView != null)
            {
                cell.VlcView.HorizontalAlignment = HorizontalAlignment.Stretch;
                cell.VlcView.VerticalAlignment = VerticalAlignment.Stretch;
                cell.VlcView.Width = double.NaN;
                cell.VlcView.Height = double.NaN;
                cell.VlcView.Margin = new Thickness(0);
            }

            cell.VideoImg.HorizontalAlignment = HorizontalAlignment.Center;
            cell.VideoImg.VerticalAlignment = VerticalAlignment.Center;
            cell.VideoImg.Width = double.NaN;
            cell.VideoImg.Height = double.NaN;
            cell.VideoImg.Margin = new Thickness(0);
            cell.VideoImg.RenderTransform = Transform.Identity;

            if (_slotMediaPlayers.TryGetValue(slotIndex, out var mp) && mp != null && mp.NativeReference != IntPtr.Zero)
            {
                try { mp.Scale = 0.0f; } catch { }
            }
        }
        else
        {
            double scaledW = viewW * state.Zoom;
            double scaledH = viewH * state.Zoom;
            double maxPanX = Math.Max(0, scaledW - viewW);
            double maxPanY = Math.Max(0, scaledH - viewH);

            state.PanX = Math.Clamp(state.PanX, 0, maxPanX);
            state.PanY = Math.Clamp(state.PanY, 0, maxPanY);

            if (cell.VlcView != null)
            {
                cell.VlcView.HorizontalAlignment = HorizontalAlignment.Left;
                cell.VlcView.VerticalAlignment = VerticalAlignment.Top;
                cell.VlcView.Width = scaledW;
                cell.VlcView.Height = scaledH;
                cell.VlcView.Margin = new Thickness(-state.PanX, -state.PanY, 0, 0);
            }

            cell.VideoImg.HorizontalAlignment = HorizontalAlignment.Left;
            cell.VideoImg.VerticalAlignment = VerticalAlignment.Top;
            cell.VideoImg.Width = scaledW;
            cell.VideoImg.Height = scaledH;
            cell.VideoImg.Margin = new Thickness(-state.PanX, -state.PanY, 0, 0);
            cell.VideoImg.RenderTransform = Transform.Identity;

            if (_slotMediaPlayers.TryGetValue(slotIndex, out var mp) && mp != null && mp.NativeReference != IntPtr.Zero)
            {
                try { mp.Scale = 0.0f; } catch { }
            }
        }

        // Update OSD title
        if (_cctvSlots.TryGetValue(slotIndex, out var assigned))
        {
            string zoomBadge = (state.Zoom > 1.01f) ? $"  [🔍 {state.Zoom:0.0}x - Drag to Pan]" : "";
            cell.OsdTitle.Text = $"SLOT {slotIndex + 1}: {assigned.Device.Name} (Ch {assigned.Channel}){zoomBadge}";
        }

        if (_cellResetZoomBtns.TryGetValue(slotIndex, out var btnResetZoom))
        {
            if (state.Zoom > 1.01f)
            {
                btnResetZoom.Content = $"✕ Reset Zoom ({state.Zoom:0.0}x)";
                btnResetZoom.Visibility = Visibility.Visible;
            }
            else
            {
                btnResetZoom.Visibility = Visibility.Collapsed;
            }
        }

        if (slotIndex == _cctvSelectedSlot)
        {
            UpdateZoomUiControls(state.Zoom);
        }
    }

    private void StartSelectiveZoomForSlot(int slotIndex)
    {
        SelectCctvSlot(slotIndex);
        if (!_cellUiCache.TryGetValue(slotIndex, out var cell)) return;

        var feedHost = cell.FeedHost;
        if (feedHost.ActualWidth < 40 || feedHost.ActualHeight < 40) return;

        var state = GetSlotZoomState(slotIndex);

        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = feedHost,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Relative,
            HorizontalOffset = 0,
            VerticalOffset = 0,
            Width = feedHost.ActualWidth,
            Height = feedHost.ActualHeight,
            AllowsTransparency = true,
            StaysOpen = true
        };

        var canvas = new Canvas
        {
            Width = feedHost.ActualWidth,
            Height = feedHost.ActualHeight,
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
            Cursor = Cursors.Cross,
            ClipToBounds = true
        };

        var hintBadge = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(235, 15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 4, 10, 4)
        };
        hintBadge.Child = new TextBlock
        {
            Text = "📐 Click and drag a box to magnify that area  •  Right-click or Esc to cancel",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        };
        Canvas.SetLeft(hintBadge, Math.Max(10, (feedHost.ActualWidth - 420) / 2));
        Canvas.SetTop(hintBadge, 8);
        canvas.Children.Add(hintBadge);

        var selRect = new System.Windows.Shapes.Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection { 4, 2 },
            Fill = new SolidColorBrush(Color.FromArgb(50, 56, 189, 248)),
            Visibility = Visibility.Collapsed
        };
        canvas.Children.Add(selRect);

        Point startPt = new Point(0, 0);
        bool isDrawing = false;

        canvas.PreviewMouseLeftButtonDown += (s, e) =>
        {
            startPt = e.GetPosition(canvas);
            isDrawing = true;
            selRect.Visibility = Visibility.Visible;
            Canvas.SetLeft(selRect, startPt.X);
            Canvas.SetTop(selRect, startPt.Y);
            selRect.Width = 0;
            selRect.Height = 0;
            canvas.CaptureMouse();
            e.Handled = true;
        };

        canvas.PreviewMouseMove += (s, e) =>
        {
            if (isDrawing)
            {
                var cur = e.GetPosition(canvas);
                double x = Math.Min(startPt.X, cur.X);
                double y = Math.Min(startPt.Y, cur.Y);
                double w = Math.Abs(cur.X - startPt.X);
                double h = Math.Abs(cur.Y - startPt.Y);
                Canvas.SetLeft(selRect, x);
                Canvas.SetTop(selRect, y);
                selRect.Width = w;
                selRect.Height = h;
                e.Handled = true;
            }
        };

        Action closePopup = () =>
        {
            if (canvas.IsMouseCaptured) canvas.ReleaseMouseCapture();
            popup.IsOpen = false;
        };

        canvas.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (isDrawing)
            {
                isDrawing = false;
                var endPt = e.GetPosition(canvas);
                closePopup();

                double boxW = Math.Abs(endPt.X - startPt.X);
                double boxH = Math.Abs(endPt.Y - startPt.Y);
                if (boxW >= 20 && boxH >= 20)
                {
                    double boxX = Math.Min(startPt.X, endPt.X);
                    double boxY = Math.Min(startPt.Y, endPt.Y);

                    double viewW = feedHost.ActualWidth;
                    double viewH = feedHost.ActualHeight;

                    double curScaledW = viewW * state.Zoom;
                    double curScaledH = viewH * state.Zoom;

                    double unscaledLeft = (state.PanX + boxX) / curScaledW;
                    double unscaledTop = (state.PanY + boxY) / curScaledH;
                    double unscaledRight = (state.PanX + boxX + boxW) / curScaledW;
                    double unscaledBottom = (state.PanY + boxY + boxH) / curScaledH;

                    double unscaledW = unscaledRight - unscaledLeft;
                    double unscaledH = unscaledBottom - unscaledTop;

                    float newZoom = (float)Math.Min(1.0 / unscaledW, 1.0 / unscaledH);
                    newZoom = Math.Clamp(newZoom, 1.2f, 8.0f);

                    state.Zoom = newZoom;
                    state.PanX = unscaledLeft * (viewW * newZoom);
                    state.PanY = unscaledTop * (viewH * newZoom);

                    ApplySlotZoomAndPan(slotIndex);
                }
                e.Handled = true;
            }
        };

        canvas.PreviewMouseRightButtonDown += (s, e) =>
        {
            closePopup();
            e.Handled = true;
        };

        canvas.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                closePopup();
                e.Handled = true;
            }
        };

        popup.Child = canvas;
        popup.IsOpen = true;
        canvas.Focus();
    }

    private void ResetSlotZoom(int slotIndex)
    {
        var state = GetSlotZoomState(slotIndex);
        state.Zoom = 1.0f;
        state.PanX = 0;
        state.PanY = 0;
        ApplySlotZoomAndPan(slotIndex);
    }

    private void UpdateZoomUiControls(float zoom)
    {
        string text = (zoom <= 1.01f) ? "1.0x" : $"{zoom:0.0}x";
        if (_lblLiveZoomDisplay != null) _lblLiveZoomDisplay.Text = text;
        if (_lblFullscreenZoomDisplay != null) _lblFullscreenZoomDisplay.Text = text;
    }

    private void ZoomInActiveSlot()
    {
        var state = GetSlotZoomState(_cctvSelectedSlot);
        float next = state.Zoom switch
        {
            < 1.25f => 1.25f,
            < 1.5f => 1.5f,
            < 2.0f => 2.0f,
            < 3.0f => 3.0f,
            < 4.0f => 4.0f,
            _ => 6.0f
        };
        state.Zoom = next;
        ApplySlotZoomAndPan(_cctvSelectedSlot);
    }

    private void ZoomOutActiveSlot()
    {
        var state = GetSlotZoomState(_cctvSelectedSlot);
        float prev = state.Zoom switch
        {
            > 4.0f => 4.0f,
            > 3.0f => 3.0f,
            > 2.0f => 2.0f,
            > 1.5f => 1.5f,
            > 1.25f => 1.25f,
            _ => 1.0f
        };
        state.Zoom = prev;
        ApplySlotZoomAndPan(_cctvSelectedSlot);
    }

    private void ResetZoomActiveSlot()
    {
        ResetSlotZoom(_cctvSelectedSlot);
    }

    private void ToggleQuickZoomActiveSlot()
    {
        var state = GetSlotZoomState(_cctvSelectedSlot);
        state.Zoom = (state.Zoom > 1.01f) ? 1.0f : 2.0f;
        state.PanX = 0;
        state.PanY = 0;
        ApplySlotZoomAndPan(_cctvSelectedSlot);
    }

    private void SetPlaybackZoom(float zoomLevel)
    {
        zoomLevel = Math.Clamp(zoomLevel, 1.0f, 8.0f);
        _playbackZoomLevel = zoomLevel;

        if (_playbackVideoHost == null) return;
        double viewW = _playbackVideoHost.ActualWidth > 10 ? _playbackVideoHost.ActualWidth : 640;
        double viewH = _playbackVideoHost.ActualHeight > 10 ? _playbackVideoHost.ActualHeight : 360;

        if (zoomLevel <= 1.01f)
        {
            _playbackZoomLevel = 1.0f;
            _playbackPanX = 0;
            _playbackPanY = 0;

            if (_playbackVideoView != null)
            {
                _playbackVideoView.HorizontalAlignment = HorizontalAlignment.Stretch;
                _playbackVideoView.VerticalAlignment = VerticalAlignment.Stretch;
                _playbackVideoView.Width = double.NaN;
                _playbackVideoView.Height = double.NaN;
                _playbackVideoView.Margin = new Thickness(0);
            }

            if (_fallbackPlaybackMediaElement != null)
            {
                _fallbackPlaybackMediaElement.HorizontalAlignment = HorizontalAlignment.Stretch;
                _fallbackPlaybackMediaElement.VerticalAlignment = VerticalAlignment.Stretch;
                _fallbackPlaybackMediaElement.Width = double.NaN;
                _fallbackPlaybackMediaElement.Height = double.NaN;
                _fallbackPlaybackMediaElement.Margin = new Thickness(0);
                _fallbackPlaybackMediaElement.RenderTransform = Transform.Identity;
            }

            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero)
            {
                try { _playbackMediaPlayer.Scale = 0.0f; } catch { }
            }
        }
        else
        {
            double scaledW = viewW * zoomLevel;
            double scaledH = viewH * zoomLevel;
            double maxPanX = Math.Max(0, scaledW - viewW);
            double maxPanY = Math.Max(0, scaledH - viewH);

            _playbackPanX = Math.Clamp(_playbackPanX, 0, maxPanX);
            _playbackPanY = Math.Clamp(_playbackPanY, 0, maxPanY);

            if (_playbackVideoView != null)
            {
                _playbackVideoView.HorizontalAlignment = HorizontalAlignment.Left;
                _playbackVideoView.VerticalAlignment = VerticalAlignment.Top;
                _playbackVideoView.Width = scaledW;
                _playbackVideoView.Height = scaledH;
                _playbackVideoView.Margin = new Thickness(-_playbackPanX, -_playbackPanY, 0, 0);
            }

            if (_fallbackPlaybackMediaElement != null)
            {
                _fallbackPlaybackMediaElement.HorizontalAlignment = HorizontalAlignment.Left;
                _fallbackPlaybackMediaElement.VerticalAlignment = VerticalAlignment.Top;
                _fallbackPlaybackMediaElement.Width = scaledW;
                _fallbackPlaybackMediaElement.Height = scaledH;
                _fallbackPlaybackMediaElement.Margin = new Thickness(-_playbackPanX, -_playbackPanY, 0, 0);
                _fallbackPlaybackMediaElement.RenderTransform = Transform.Identity;
            }

            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero)
            {
                try { _playbackMediaPlayer.Scale = 0.0f; } catch { }
            }
        }

        if (_lblPlaybackZoomDisplay != null)
        {
            _lblPlaybackZoomDisplay.Text = (zoomLevel <= 1.01f) ? "1.0x" : $"{zoomLevel:0.0}x";
        }
        if (_btnPbZoomReset != null)
        {
            if (zoomLevel > 1.01f)
            {
                _btnPbZoomReset.Background = new SolidColorBrush(Color.FromRgb(220, 38, 38));
                _btnPbZoomReset.Foreground = Brushes.White;
                _btnPbZoomReset.Content = $"✕ Reset Fit ({zoomLevel:0.0}x)";
            }
            else
            {
                _btnPbZoomReset.Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
                _btnPbZoomReset.Foreground = Brushes.White;
                _btnPbZoomReset.Content = "🔄 Fit";
            }
        }
    }

    private void StartPlaybackSelectiveZoom()
    {
        if (_playbackVideoHost == null) return;
        var host = _playbackVideoHost;
        if (host.ActualWidth < 40 || host.ActualHeight < 40) return;

        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = host,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Relative,
            HorizontalOffset = 0,
            VerticalOffset = 0,
            Width = host.ActualWidth,
            Height = host.ActualHeight,
            AllowsTransparency = true,
            StaysOpen = true
        };

        var canvas = new Canvas
        {
            Width = host.ActualWidth,
            Height = host.ActualHeight,
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
            Cursor = Cursors.Cross,
            ClipToBounds = true
        };

        var hintBadge = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(235, 15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 4, 10, 4)
        };
        hintBadge.Child = new TextBlock
        {
            Text = "📐 Click and drag a box to magnify footage  •  Right-click or Esc to cancel",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        };
        Canvas.SetLeft(hintBadge, Math.Max(10, (host.ActualWidth - 420) / 2));
        Canvas.SetTop(hintBadge, 8);
        canvas.Children.Add(hintBadge);

        var selRect = new System.Windows.Shapes.Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection { 4, 2 },
            Fill = new SolidColorBrush(Color.FromArgb(50, 56, 189, 248)),
            Visibility = Visibility.Collapsed
        };
        canvas.Children.Add(selRect);

        Point startPt = new Point(0, 0);
        bool isDrawing = false;

        canvas.PreviewMouseLeftButtonDown += (s, e) =>
        {
            startPt = e.GetPosition(canvas);
            isDrawing = true;
            selRect.Visibility = Visibility.Visible;
            Canvas.SetLeft(selRect, startPt.X);
            Canvas.SetTop(selRect, startPt.Y);
            selRect.Width = 0;
            selRect.Height = 0;
            canvas.CaptureMouse();
            e.Handled = true;
        };

        canvas.PreviewMouseMove += (s, e) =>
        {
            if (isDrawing)
            {
                var cur = e.GetPosition(canvas);
                double x = Math.Min(startPt.X, cur.X);
                double y = Math.Min(startPt.Y, cur.Y);
                double w = Math.Abs(cur.X - startPt.X);
                double h = Math.Abs(cur.Y - startPt.Y);
                Canvas.SetLeft(selRect, x);
                Canvas.SetTop(selRect, y);
                selRect.Width = w;
                selRect.Height = h;
                e.Handled = true;
            }
        };

        Action closePopup = () =>
        {
            if (canvas.IsMouseCaptured) canvas.ReleaseMouseCapture();
            popup.IsOpen = false;
        };

        canvas.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (isDrawing)
            {
                isDrawing = false;
                var endPt = e.GetPosition(canvas);
                closePopup();

                double boxW = Math.Abs(endPt.X - startPt.X);
                double boxH = Math.Abs(endPt.Y - startPt.Y);
                if (boxW >= 20 && boxH >= 20)
                {
                    double boxX = Math.Min(startPt.X, endPt.X);
                    double boxY = Math.Min(startPt.Y, endPt.Y);

                    double viewW = host.ActualWidth;
                    double viewH = host.ActualHeight;

                    double curScaledW = viewW * _playbackZoomLevel;
                    double curScaledH = viewH * _playbackZoomLevel;

                    double unscaledLeft = (_playbackPanX + boxX) / curScaledW;
                    double unscaledTop = (_playbackPanY + boxY) / curScaledH;
                    double unscaledRight = (_playbackPanX + boxX + boxW) / curScaledW;
                    double unscaledBottom = (_playbackPanY + boxY + boxH) / curScaledH;

                    double unscaledW = unscaledRight - unscaledLeft;
                    double unscaledH = unscaledBottom - unscaledTop;

                    float newZoom = (float)Math.Min(1.0 / unscaledW, 1.0 / unscaledH);
                    newZoom = Math.Clamp(newZoom, 1.2f, 8.0f);

                    _playbackZoomLevel = newZoom;
                    _playbackPanX = unscaledLeft * (viewW * newZoom);
                    _playbackPanY = unscaledTop * (viewH * newZoom);

                    SetPlaybackZoom(newZoom);
                }
                e.Handled = true;
            }
        };

        canvas.PreviewMouseRightButtonDown += (s, e) =>
        {
            closePopup();
            e.Handled = true;
        };

        canvas.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                closePopup();
                e.Handled = true;
            }
        };

        popup.Child = canvas;
        popup.IsOpen = true;
        canvas.Focus();
    }

    private void ResetPlaybackZoom()
    {
        SetPlaybackZoom(1.0f);
    }

    // ─── Camera Wall Navigation, Auto-Tour & Multi-Feed Controls (iVMS Engine) ─
    private List<(NvrDevice Device, int Channel)> GetAllAvailableCameras(bool favoritesOnly = false)
    {
        var list = new List<(NvrDevice, int)>();
        var devices = NvrDeviceStorage.Instance.GetDevices();
        foreach (var dev in devices)
        {
            if (favoritesOnly && !dev.IsFavorite) continue;
            int chCount = Math.Max(1, dev.ChannelCount);
            for (int ch = 1; ch <= chCount; ch++)
            {
                list.Add((dev, ch));
            }
        }
        return list;
    }

    private void SwitchSlotCamera(int slotIndex, int direction)
    {
        var allCameras = GetAllAvailableCameras(_cctvShowOnlyFavorites);
        if (allCameras.Count == 0) return;

        int currentIdx = -1;
        if (_cctvSlots.TryGetValue(slotIndex, out var current))
        {
            currentIdx = allCameras.FindIndex(c => c.Device.Id == current.Device.Id && c.Channel == current.Channel);
        }

        int nextIdx = (currentIdx >= 0)
            ? (currentIdx + direction + allCameras.Count) % allCameras.Count
            : (slotIndex + direction + allCameras.Count) % allCameras.Count;

        var nextCam = allCameras[nextIdx];
        AssignChannelToSlot(slotIndex, nextCam.Device, nextCam.Channel);
    }

    private void ShowWallPage(int targetPage)
    {
        var allCameras = GetAllAvailableCameras(_cctvShowOnlyFavorites);
        if (allCameras.Count == 0) return;

        int pageSize = _cctvGridSize;
        int totalPages = Math.Max(1, (int)Math.Ceiling(allCameras.Count / (double)pageSize));

        if (targetPage < 0) targetPage = totalPages - 1;
        if (targetPage >= totalPages) targetPage = 0;

        _cctvWallCurrentPage = targetPage;
        int startIdx = _cctvWallCurrentPage * pageSize;

        for (int i = 0; i < pageSize; i++)
        {
            int camIdx = startIdx + i;
            if (camIdx < allCameras.Count)
            {
                var cam = allCameras[camIdx];
                AssignChannelToSlot(i, cam.Device, cam.Channel);
            }
            else
            {
                ClearSlot(i);
            }
        }

        UpdateWallPageLabel(totalPages, allCameras.Count);
    }

    private void NavigateWallPage(int offset)
    {
        ShowWallPage(_cctvWallCurrentPage + offset);
    }

    private void UpdateWallPageLabel(int totalPages, int totalCameras)
    {
        int startCam = _cctvWallCurrentPage * _cctvGridSize + 1;
        int endCam = Math.Min((_cctvWallCurrentPage + 1) * _cctvGridSize, totalCameras);
        string text = totalCameras > 0
            ? $"Page {_cctvWallCurrentPage + 1}/{totalPages} ({startCam}-{endCam} of {totalCameras})"
            : "No Cameras";

        if (_lblWallPageLive != null) _lblWallPageLive.Text = text;
        if (_lblWallPageFs != null) _lblWallPageFs.Text = text;
    }

    private void ToggleAutoTour()
    {
        _isCctvAutoTourActive = !_isCctvAutoTourActive;
        if (_isCctvAutoTourActive)
        {
            if (_cctvAutoTourTimer == null)
            {
                _cctvAutoTourTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
                _cctvAutoTourTimer.Tick += (s, e) => ShowWallPage(_cctvWallCurrentPage + 1);
            }
            _cctvAutoTourTimer.Start();
            UpdateAutoTourButtonUi(true);
        }
        else
        {
            _cctvAutoTourTimer?.Stop();
            UpdateAutoTourButtonUi(false);
        }
    }

    private void UpdateAutoTourButtonUi(bool active)
    {
        string label = active ? "🔄 Tour Active (15s)" : "🔄 Auto Tour (15s)";
        Brush bg = active ? new SolidColorBrush(Color.FromRgb(34, 197, 94)) : Brushes.White;
        Brush fg = active ? Brushes.White : TextDark;

        if (_btnAutoTourLive != null)
        {
            _btnAutoTourLive.Content = label;
            _btnAutoTourLive.Background = bg;
            _btnAutoTourLive.Foreground = fg;
        }
        if (_btnAutoTourFs != null)
        {
            _btnAutoTourFs.Content = label;
            _btnAutoTourFs.Background = bg;
            _btnAutoTourFs.Foreground = fg;
        }
    }

    private void OpenAllCameras()
    {
        if (_selectedCctvNvr == null)
        {
            if (_isSidebarCollapsed)
            {
                ToggleCctvSidebar();
            }
            MessageBox.Show(
                "Please select an NVR / DVR from the left sidebar first.\n\nClick any NVR card in the sidebar, then click '▶ Open Selected NVR' (or click '▶ Open All' directly on the NVR card) to open all cameras for that NVR/DVR.",
                "Select NVR / DVR First",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        OpenAllChannelsFromNvr(_selectedCctvNvr);
    }

    private void OpenAllChannelsFromNvr(NvrDevice device)
    {
        if (device == null) return;

        SelectSidebarNvr(device);

        // Clear any streams from previously selected NVRs so only the selected NVR/DVR channels remain active
        StopCctvMonitoring(disposePlayers: true);
        lock (_cctvSlots)
        {
            _cctvSlots.Clear();
        }

        int chCount = Math.Max(1, device.ChannelCount);
        var (targetLayout, _, _) = NvrStreamHelper.CalculateOptimalGridDimensions(chCount);

        for (int ch = 1; ch <= chCount; ch++)
        {
            _cctvSlots[ch - 1] = (device, ch);
        }

        _cctvSelectedSlot = 0;
        if (_cctvActiveFeedsCounter != null)
        {
            _cctvActiveFeedsCounter.Text = $"Active Feeds: {_cctvSlots.Count}  •  ";
        }

        SetCctvGridLayout(targetLayout);
        StartCctvMonitoring();
    }

    private void StopAllCameraFeeds()
    {
        StopCctvMonitoring(disposePlayers: true);
        var activeKeys = _cctvSlots.Keys.ToList();
        foreach (int k in activeKeys)
        {
            ClearSlot(k);
        }
        for (int i = 0; i < _cctvGridSize; i++)
        {
            ClearSlot(i);
        }
        TrimProcessMemoryLightly();
    }

    private void CaptureAllSnapshots()
    {
        int captured = 0;
        for (int i = 0; i < _cctvGridSize; i++)
        {
            if (_cctvSlots.ContainsKey(i))
            {
                CaptureSingleSnapshot(i);
                captured++;
            }
        }
        if (captured == 0)
        {
            MessageBox.Show("No active camera feeds found to capture snapshots.", "Snapshot All", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ─── 4. Dynamic Live Camera Grid & Hardware Video Players ────────────────
    private UIElement BuildCctvGridArea()
    {
        var hostGrid = new Grid();

        var outerBorder = new Border
        {
            Background = TerminalBg,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4)
        };

        _cctvMainGridContainer = new Grid();
        outerBorder.Child = _cctvMainGridContainer;
        hostGrid.Children.Add(outerBorder);

        // Floating Overlay 1: [ ◀ Back to Multi-Grid ] (Appears when zoomed in 1x1 Focus)
        _btnBackToMultiGrid = new Button
        {
            Content = "◀ Back to Multi-Grid",
            Height = 32,
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(16, 16, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed
        };
        _btnBackToMultiGrid.Click += (s, e) =>
        {
            SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
        };
        hostGrid.Children.Add(_btnBackToMultiGrid);

        RebuildCctvGrid();
        return hostGrid;
    }

    private void SetCctvGridLayout(int size)
    {
        if (_cctvGridSize > 1 && size == 1)
        {
            _previousMultiGridSize = _cctvGridSize;
        }

        _cctvGridSize = size;

        if (_btnBackToMultiGrid != null)
        {
            _btnBackToMultiGrid.Visibility = (_cctvGridSize == 1) ? Visibility.Visible : Visibility.Collapsed;
            _btnBackToMultiGrid.Content = $"◀ Back to {_previousMultiGridSize}x Multi-Grid";
        }

        if (_btnBackToMultiGridTop != null)
        {
            _btnBackToMultiGridTop.Visibility = (_cctvGridSize == 1) ? Visibility.Visible : Visibility.Collapsed;
            _btnBackToMultiGridTop.Content = $"◀ Back to {_previousMultiGridSize}x Multi-Grid";
        }

        if (_btnFsBackToMultiGrid != null)
        {
            _btnFsBackToMultiGrid.Visibility = (_cctvGridSize == 1) ? Visibility.Visible : Visibility.Collapsed;
            _btnFsBackToMultiGrid.Content = $"◀ Back to {_previousMultiGridSize}x Multi-Grid";
        }

        foreach (var (b, c) in _gridModeButtons)
        {
            bool isActive = (_cctvGridSize == c);
            b.FontWeight = isActive ? FontWeights.Bold : FontWeights.Normal;
            b.Background = isActive ? SvllBlue : (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : Brushes.White);
            b.Foreground = isActive ? Brushes.White : TextDark;
            b.BorderBrush = isActive ? SvllBlue : BorderMuted;
        }

        RebuildCctvGrid();
        if (_cctvSlots.Count > 0)
        {
            TriggerImmediateStreamStart();
        }
    }

    private void RebuildCctvGrid()
    {
        if (_cctvMainGridContainer == null) return;

        // Disconnect VideoView from MediaPlayer on UI thread first to prevent WinForms Host crash
        foreach (var vv in _slotVideoViews.Values)
        {
            try { vv.MediaPlayer = null; } catch { }
        }
        _slotVideoViews.Clear();

        // Cancel running connection tasks for all slots
        lock (_slotCts)
        {
            foreach (var cts in _slotCts.Values)
            {
                try { cts.Cancel(); cts.Dispose(); } catch { }
            }
            _slotCts.Clear();
        }

        _cctvMainGridContainer.Children.Clear();
        _cctvMainGridContainer.RowDefinitions.Clear();
        _cctvMainGridContainer.ColumnDefinitions.Clear();
        _cellUiCache.Clear();
        _cellResetZoomBtns.Clear();

        var (_, rows, cols) = NvrStreamHelper.CalculateOptimalGridDimensions(_cctvGridSize);
        if (_cctvGridSize == 1) { rows = 1; cols = 1; }

        for (int r = 0; r < rows; r++)
            _cctvMainGridContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        for (int c = 0; c < cols; c++)
            _cctvMainGridContainer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        int totalCells = rows * cols;

        if (_cctvGridSize == 1)
        {
            // In 1x1 Focus mode, only keep the selected slot's stream active (stop others off UI thread)
            var toStop = _slotMediaPlayers
                .Where(kvp => kvp.Key != _cctvSelectedSlot && kvp.Value != null)
                .Select(kvp => kvp.Value)
                .ToList();
            StopPlayersOffThread(toStop, disposeAfter: false);

            int slotIdx = _cctvSelectedSlot;
            var cellUi = BuildCameraCellUi(slotIdx);
            Grid.SetRow(cellUi, 0);
            Grid.SetColumn(cellUi, 0);
            _cctvMainGridContainer.Children.Add(cellUi);
        }
        else
        {
            // Stop and dispose excess media players outside current multi-grid cell count off UI thread
            var excessKeys = _slotMediaPlayers.Keys.Where(k => k >= totalCells).ToList();
            var toDispose = new List<MediaPlayer>();
            foreach (int k in excessKeys)
            {
                if (_slotMediaPlayers.TryGetValue(k, out var mp))
                {
                    toDispose.Add(mp);
                    _slotMediaPlayers.Remove(k);
                }
            }
            StopPlayersOffThread(toDispose, disposeAfter: true);

            for (int i = 0; i < totalCells; i++)
            {
                int slotIdx = i;
                int r = i / cols;
                int c = i % cols;

                var cellUi = BuildCameraCellUi(slotIdx);
                Grid.SetRow(cellUi, r);
                Grid.SetColumn(cellUi, c);
                _cctvMainGridContainer.Children.Add(cellUi);
            }
        }

        int totalCams = (_selectedCctvNvr != null) ? Math.Max(1, _selectedCctvNvr.ChannelCount) : GetAllAvailableCameras(_cctvShowOnlyFavorites).Count;
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCams / (double)Math.Max(1, _cctvGridSize)));
        UpdateWallPageLabel(totalPages, totalCams);
    }

    private void ToggleSlotMaximize(int slotIndex)
    {
        var state = GetSlotZoomState(slotIndex);
        if (state.Zoom > 1.01f)
        {
            ResetSlotZoom(slotIndex);
            return;
        }

        if (_cctvGridSize > 1)
        {
            _previousMultiGridSize = _cctvGridSize;
            _cctvSelectedSlot = slotIndex;
            SetCctvGridLayout(1);
        }
        else
        {
            int targetGrid = (_previousMultiGridSize > 1) ? _previousMultiGridSize : 4;
            SetCctvGridLayout(targetGrid);
        }
    }

    private UIElement BuildCameraCellUi(int slotIndex)
    {
        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            BorderBrush = (slotIndex == _cctvSelectedSlot) ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(56, 189, 248)) : SvllLightBlue) : new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(slotIndex == _cctvSelectedSlot ? 3 : 1),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(3),
            ClipToBounds = true
        };

        border.PreviewMouseLeftButtonDown += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            if (e.ClickCount == 2)
            {
                ToggleSlotMaximize(slotIndex);
                e.Handled = true;
            }
        };

        var cellGrid = new Grid();
        cellGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header OSD
        cellGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Video Host
        cellGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer actions

        // Header OSD
        var headerBar = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(190, 15, 23, 42)),
            Padding = new Thickness(8, 4, 8, 4)
        };
        var headGrid = new Grid();
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // 0: Title
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 1: Stats
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 2: Reset Zoom
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 3: Snap
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 4: Focus Toggle

        var lblTitle = new TextBlock
        {
            Text = $"SLOT {slotIndex + 1}: [EMPTY]",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(lblTitle, 0);
        headGrid.Children.Add(lblTitle);

        var lblStats = new TextBlock
        {
            Text = "STANDBY",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(lblStats, 1);
        headGrid.Children.Add(lblStats);

        var btnCellResetZoom = new Button
        {
            Content = "✕ Reset Zoom",
            Height = 20,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(7, 0, 7, 0),
            Margin = new Thickness(6, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(220, 38, 38)), // High visibility crimson
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            ToolTip = "Click to restore camera feed to 1.0x Fit (Esc or Backspace also works)"
        };
        btnCellResetZoom.Click += (s, e) =>
        {
            ResetSlotZoom(slotIndex);
            e.Handled = true;
        };
        Grid.SetColumn(btnCellResetZoom, 2);
        headGrid.Children.Add(btnCellResetZoom);
        _cellResetZoomBtns[slotIndex] = btnCellResetZoom;

        var btnCellSnap = new Button
        {
            Content = "📷",
            Height = 20,
            Width = 26,
            FontSize = 9.5,
            Margin = new Thickness(5, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromArgb(180, 30, 41, 59)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "Capture instant high-resolution snapshot from this camera"
        };
        btnCellSnap.Click += (s, e) =>
        {
            CaptureSingleSnapshot(slotIndex);
            e.Handled = true;
        };
        Grid.SetColumn(btnCellSnap, 3);
        headGrid.Children.Add(btnCellSnap);

        var btnCellFocus = new Button
        {
            Content = (_cctvGridSize == 1) ? "◀ Restore" : "⛶ Focus",
            Height = 20,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(5, 0, 0, 0),
            Background = (_cctvGridSize == 1) ? new SolidColorBrush(Color.FromRgb(14, 165, 233)) : new SolidColorBrush(Color.FromArgb(180, 51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = (_cctvGridSize == 1) ? "Return to multi-camera grid layout" : "Focus this camera in 1x1 full screen (Double-click or double-tap also works)"
        };
        btnCellFocus.Click += (s, e) =>
        {
            ToggleSlotMaximize(slotIndex);
            e.Handled = true;
        };
        Grid.SetColumn(btnCellFocus, 4);
        headGrid.Children.Add(btnCellFocus);

        headerBar.Child = headGrid;
        headerBar.Cursor = Cursors.Hand;
        headerBar.ToolTip = "Double-click / double-tap to toggle 1x1 Focus & Multi-Grid  •  Right-click to zoom out / reset";
        headerBar.PreviewMouseLeftButtonDown += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            if (e.ClickCount == 2)
            {
                ToggleSlotMaximize(slotIndex);
                e.Handled = true;
            }
        };
        headerBar.PreviewMouseRightButtonDown += (s, e) =>
        {
            var state = GetSlotZoomState(slotIndex);
            if (state.Zoom > 1.01f)
            {
                ResetSlotZoom(slotIndex);
                e.Handled = true;
            }
            else if (_cctvGridSize == 1)
            {
                SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
                e.Handled = true;
            }
        };
        Grid.SetRow(headerBar, 0);
        cellGrid.Children.Add(headerBar);

        // Center Feed Host (VideoView & MediaPlayer are lazy-created only when a stream starts!)
        var feedHost = new Grid { Background = Brushes.Black, ClipToBounds = true };

        // Image control (fallback / snapshot mode)
        var videoImg = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = _cctvUseSmoothStreaming ? Visibility.Collapsed : Visibility.Visible
        };
        videoImg.PreviewMouseLeftButtonDown += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            if (e.ClickCount == 2)
            {
                ToggleSlotMaximize(slotIndex);
                e.Handled = true;
            }
        };
        feedHost.Children.Add(videoImg);

        // Standby Overlay
        var standbyOverlay = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 15, 23, 42)),
            Visibility = Visibility.Visible
        };
        standbyOverlay.PreviewMouseLeftButtonDown += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            if (e.ClickCount == 2)
            {
                ToggleSlotMaximize(slotIndex);
                e.Handled = true;
            }
        };
        var standbyStack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        standbyStack.Children.Add(new TextBlock
        {
            Text = "📹",
            FontSize = 32,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        var lblStandbyMsg = new TextBlock
        {
            Text = "Select an NVR/DVR or camera from\nthe sidebar to stream this cell",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        };
        standbyStack.Children.Add(lblStandbyMsg);
        standbyOverlay.Child = standbyStack;
        feedHost.Children.Add(standbyOverlay);

        // OSD Live Timestamp
        var lblOsdTime = new TextBlock
        {
            Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            FontSize = 10,
            FontFamily = new FontFamily("Consolas, Segoe UI"),
            Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(8, 0, 0, 6)
        };
        feedHost.Children.Add(lblOsdTime);

        DateTime lastTouchTime = DateTime.MinValue;
        feedHost.PreviewTouchDown += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            var now = DateTime.Now;
            if ((now - lastTouchTime).TotalMilliseconds < 350)
            {
                ToggleSlotMaximize(slotIndex);
                lastTouchTime = DateTime.MinValue;
            }
            else
            {
                lastTouchTime = now;
            }
        };

        AttachFeedMouseHandlers(feedHost, feedHost, slotIndex);

        Grid.SetRow(feedHost, 1);
        cellGrid.Children.Add(feedHost);

        // Footer Actions Bar (iVMS-4200 Floating Cell Controls)
        var footerBar = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(220, 30, 41, 59)),
            Padding = new Thickness(6, 3, 6, 3)
        };
        var footGrid = new Grid();
        footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var actLeft = new StackPanel { Orientation = Orientation.Horizontal };

        // 1. Camera Switch Buttons (Previous / Next Camera)
        var btnPrevCam = CreateCellActionButton("◀", () => SwitchSlotCamera(slotIndex, -1));
        btnPrevCam.ToolTip = "Switch to previous camera feed";
        actLeft.Children.Add(btnPrevCam);

        var btnNextCam = CreateCellActionButton("▶", () => SwitchSlotCamera(slotIndex, 1));
        btnNextCam.ToolTip = "Switch to next camera feed";
        actLeft.Children.Add(btnNextCam);

        // 2. Selective Box Zoom & Quick Zoom Controls
        var btnBoxZoom = CreateCellActionButton("📐 Zoom", () => StartSelectiveZoomForSlot(slotIndex));
        btnBoxZoom.ToolTip = "Selective Box Zoom: Click and drag a marquee box over any area of this camera to magnify it (iVMS-4200 style)";
        actLeft.Children.Add(btnBoxZoom);

        var btnCellZoom = CreateCellActionButton("🔍 2x", () =>
        {
            SelectCctvSlot(slotIndex);
            ToggleQuickZoomActiveSlot();
        });
        btnCellZoom.ToolTip = "Toggle 2.0x digital magnification for this camera";
        actLeft.Children.Add(btnCellZoom);

        var btnResetZoom = CreateCellActionButton("🔄 Fit / Out", () =>
        {
            var state = GetSlotZoomState(slotIndex);
            if (state.Zoom > 1.01f)
            {
                ResetSlotZoom(slotIndex);
            }
            else if (_cctvGridSize == 1)
            {
                SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
            }
            else
            {
                ResetSlotZoom(slotIndex);
            }
        });
        btnResetZoom.ToolTip = "Zoom Out / Reset: Returns feed to 1.0x Fit, or exits 1x1 Focus back to Multi-Grid";
        actLeft.Children.Add(btnResetZoom);

        string focusLabel = (_cctvGridSize == 1) ? "◀ Multi-Grid" : "⛶ Focus";
        var btnZoom = CreateCellActionButton(focusLabel, () =>
        {
            if (_cctvGridSize > 1)
            {
                _previousMultiGridSize = _cctvGridSize;
                _cctvSelectedSlot = slotIndex;
                SetCctvGridLayout(1);
            }
            else
            {
                SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
            }
        });
        btnZoom.ToolTip = (_cctvGridSize == 1)
            ? $"Return to {_previousMultiGridSize}x Multi-Grid layout"
            : "Maximize camera to full screen or restore grid (Double-click also works)";
        actLeft.Children.Add(btnZoom);

        var btnSnap = CreateCellActionButton("📸 Snap", () => CaptureSingleSnapshot(slotIndex));
        btnSnap.ToolTip = "Capture high-resolution snapshot";
        actLeft.Children.Add(btnSnap);

        var btnPlay = CreateCellActionButton("⏪ Playback", () =>
        {
            if (_cctvSlots.TryGetValue(slotIndex, out var assigned))
            {
                LaunchPlaybackForCamera(assigned.Device, assigned.Channel);
            }
        });
        btnPlay.ToolTip = "Open Playback Studio for this camera";
        actLeft.Children.Add(btnPlay);

        var btnRtsp = CreateCellActionButton("▶ RTSP", () => LaunchRtspStream(slotIndex));
        btnRtsp.ToolTip = "Open in external VLC Media Player";
        actLeft.Children.Add(btnRtsp);

        var btnWeb = CreateCellActionButton("🌐 Web", () => OpenNvrWebConsole(slotIndex));
        btnWeb.ToolTip = "Open NVR web console in browser";
        actLeft.Children.Add(btnWeb);

        Grid.SetColumn(actLeft, 0);
        footGrid.Children.Add(actLeft);

        var actRight = new StackPanel { Orientation = Orientation.Horizontal };
        var btnClear = CreateCellActionButton("✕", () => ClearSlot(slotIndex));
        btnClear.ToolTip = "Clear camera from this slot";
        actRight.Children.Add(btnClear);
        Grid.SetColumn(actRight, 1);
        footGrid.Children.Add(actRight);

        footerBar.Child = footGrid;
        Grid.SetRow(footerBar, 2);
        cellGrid.Children.Add(footerBar);

        border.Child = cellGrid;
        border.MouseLeftButtonDown += (s, e) => SelectCctvSlot(slotIndex);

        _cellUiCache[slotIndex] = (border, feedHost, videoImg, null, lblTitle, lblStats, lblOsdTime, standbyOverlay, lblStandbyMsg);

        if (_cctvSlots.TryGetValue(slotIndex, out var assignedSlot))
        {
            UpdateSlotMetadataUi(slotIndex, assignedSlot.Device, assignedSlot.Channel);
        }

        return border;
    }

    private void AttachFeedMouseHandlers(UIElement element, Grid feedHost, int slotIndex)
    {
        Point dragStart = new Point(0, 0);
        bool isPanning = false;

        element.PreviewMouseLeftButtonDown += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            if (e.ClickCount == 2)
            {
                ToggleSlotMaximize(slotIndex);
                e.Handled = true;
                return;
            }

            var state = GetSlotZoomState(slotIndex);
            if (state.Zoom > 1.01f)
            {
                dragStart = e.GetPosition(feedHost);
                isPanning = true;
                feedHost.CaptureMouse();
                feedHost.Cursor = Cursors.SizeAll;
                e.Handled = true;
            }
        };

        element.PreviewMouseMove += (s, e) =>
        {
            if (isPanning && e.LeftButton == MouseButtonState.Pressed)
            {
                var cur = e.GetPosition(feedHost);
                double dx = cur.X - dragStart.X;
                double dy = cur.Y - dragStart.Y;
                dragStart = cur;

                var state = GetSlotZoomState(slotIndex);
                state.PanX -= dx;
                state.PanY -= dy;
                ApplySlotZoomAndPan(slotIndex);
                e.Handled = true;
            }
        };

        element.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (isPanning)
            {
                isPanning = false;
                if (feedHost.IsMouseCaptured) feedHost.ReleaseMouseCapture();
                feedHost.Cursor = Cursors.Arrow;
                e.Handled = true;
            }
        };

        element.PreviewMouseRightButtonDown += (s, e) =>
        {
            var state = GetSlotZoomState(slotIndex);
            if (state.Zoom > 1.01f)
            {
                ResetSlotZoom(slotIndex);
                e.Handled = true;
            }
            else if (_cctvGridSize == 1)
            {
                SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
                e.Handled = true;
            }
        };

        element.PreviewMouseWheel += (s, e) =>
        {
            SelectCctvSlot(slotIndex);
            var state = GetSlotZoomState(slotIndex);

            if (e.Delta < 0)
            {
                if (state.Zoom > 1.05f)
                {
                    float newZoom = Math.Clamp(state.Zoom - 0.25f, 1.0f, 8.0f);
                    if (newZoom <= 1.01f)
                    {
                        ResetSlotZoom(slotIndex);
                    }
                    else
                    {
                        var mousePos = e.GetPosition(feedHost);
                        double viewW = feedHost.ActualWidth > 10 ? feedHost.ActualWidth : 320;
                        double viewH = feedHost.ActualHeight > 10 ? feedHost.ActualHeight : 240;

                        double normX = (state.PanX + mousePos.X) / (viewW * state.Zoom);
                        double normY = (state.PanY + mousePos.Y) / (viewH * state.Zoom);

                        state.Zoom = newZoom;
                        state.PanX = normX * (viewW * newZoom) - mousePos.X;
                        state.PanY = normY * (viewH * newZoom) - mousePos.Y;
                        ApplySlotZoomAndPan(slotIndex);
                    }
                    e.Handled = true;
                }
                else if (_cctvGridSize == 1)
                {
                    SetCctvGridLayout(_previousMultiGridSize > 1 ? _previousMultiGridSize : 4);
                    e.Handled = true;
                }
            }
            else
            {
                float newZoom = Math.Clamp(state.Zoom + 0.25f, 1.0f, 8.0f);
                var mousePos = e.GetPosition(feedHost);
                double viewW = feedHost.ActualWidth > 10 ? feedHost.ActualWidth : 320;
                double viewH = feedHost.ActualHeight > 10 ? feedHost.ActualHeight : 240;

                double normX = (state.PanX + mousePos.X) / (viewW * state.Zoom);
                double normY = (state.PanY + mousePos.Y) / (viewH * state.Zoom);

                state.Zoom = newZoom;
                state.PanX = normX * (viewW * newZoom) - mousePos.X;
                state.PanY = normY * (viewH * newZoom) - mousePos.Y;
                ApplySlotZoomAndPan(slotIndex);
                e.Handled = true;
            }
        };
    }

    /// <summary>
    /// Guards LibVLC playback against starting before VideoView's Win32 child HWND exists or while hidden/cancelled,
    /// which otherwise spawns detached "VLC (Direct3D11 output)" popup windows that open and close automatically.
    /// </summary>
    internal static bool CanStartEmbeddedVlcPlayback(
        bool isCancelled,
        bool isLiveWallHosted,
        string currentMode,
        bool slotHasView,
        bool slotHasUi,
        bool isViewLoaded,
        bool isViewVisible,
        bool hasPresentationSource,
        IntPtr? playerHwnd = null)
    {
        if (isCancelled || !isLiveWallHosted)
            return false;
        if (!string.Equals(currentMode, "LIVE", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!slotHasView || !slotHasUi)
            return false;
        if (!isViewLoaded || !isViewVisible || !hasPresentationSource)
            return false;
        if (playerHwnd.HasValue && playerHwnd.Value == IntPtr.Zero)
            return false;
        return true;
    }

    private (MediaPlayer? Player, VideoView? View) EnsureSlotVideoViewAndPlayer(int slotIndex)
    {
        if (_globalLibVLC == null || !_cellUiCache.TryGetValue(slotIndex, out var ui))
        {
            return (null, null);
        }

        if (!_slotMediaPlayers.TryGetValue(slotIndex, out var mp) || mp == null || mp.NativeReference == IntPtr.Zero)
        {
            mp = new MediaPlayer(_globalLibVLC);
            try { mp.EnableMouseInput = false; } catch { }
            try { mp.EnableKeyInput = false; } catch { }
            _slotMediaPlayers[slotIndex] = mp;
        }
        else
        {
            try { mp.EnableMouseInput = false; } catch { }
            try { mp.EnableKeyInput = false; } catch { }
        }

        if (!_slotVideoViews.TryGetValue(slotIndex, out var vv) || vv == null || !ui.FeedHost.Children.Contains(vv))
        {
            vv = new VideoView
            {
                MediaPlayer = mp,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            vv.Loaded += (_, _) =>
            {
                try { vv.MediaPlayer = mp; } catch { }
            };
            AttachFeedMouseHandlers(vv, ui.FeedHost, slotIndex);
            ui.FeedHost.Children.Insert(0, vv);
            ui.VideoImg.Visibility = Visibility.Collapsed;
            _slotVideoViews[slotIndex] = vv;
            _cellUiCache[slotIndex] = ui with { VlcView = vv };
        }
        else
        {
            vv.MediaPlayer = mp;
            ui.VideoImg.Visibility = Visibility.Collapsed;
        }

        return (mp, vv);
    }

    private Button CreateCellActionButton(string text, Action action)
    {
        var btn = new Button
        {
            Content = text,
            Height = 20,
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => action();
        return btn;
    }

    private void SelectCctvSlot(int slotIndex)
    {
        _cctvSelectedSlot = slotIndex;
        foreach (var kvp in _cellUiCache)
        {
            bool isSelected = (kvp.Key == slotIndex);
            kvp.Value.CellBorder.BorderBrush = isSelected ? SvllLightBlue : new SolidColorBrush(Color.FromRgb(51, 65, 85));
            kvp.Value.CellBorder.BorderThickness = new Thickness(isSelected ? 2 : 1);
        }
        var state = GetSlotZoomState(slotIndex);
        UpdateZoomUiControls(state.Zoom);

        string slotCamName = _cctvSlots.TryGetValue(slotIndex, out var assigned)
            ? $"[{assigned.Device.Name} Ch {assigned.Channel}]"
            : "[Empty]";

        if (_lblLiveActiveSlotDisplay != null) _lblLiveActiveSlotDisplay.Text = $"Slot {slotIndex + 1} {slotCamName}: ";
        if (_lblFsActiveSlotDisplay != null) _lblFsActiveSlotDisplay.Text = $"Slot {slotIndex + 1} {slotCamName}: ";
    }

    private void AssignChannelToSlot(int slotIndex, NvrDevice device, int channel)
    {
        SelectSidebarNvr(device);

        if (_cctvGridSize == 1)
        {
            slotIndex = _cctvSelectedSlot;
        }
        else if (slotIndex >= _cctvGridSize)
        {
            slotIndex = 0;
            _cctvSelectedSlot = 0;
        }

        _cctvSlots[slotIndex] = (device, channel);
        UpdateSlotMetadataUi(slotIndex, device, channel);

        if (_cctvActiveFeedsCounter != null)
        {
            _cctvActiveFeedsCounter.Text = $"Active Feeds: {_cctvSlots.Count}  •  ";
        }

        // Start hardware smooth stream or fast snapshot
        StartStreamForSlot(slotIndex, device, channel);

        if (!_cctvIsMonitoring)
        {
            StartCctvTimerOnly();
        }

        // Advance to next slot only in multi-grid mode
        if (_cctvGridSize > 1)
        {
            SelectCctvSlot((slotIndex + 1) % _cctvGridSize);
        }
    }

    private static Task<bool> FastProbeHostAsync(string host, int port, int timeoutMs, CancellationToken token)
        => NvrStreamHelper.FastProbeEndpointCachedAsync(host, port, timeoutMs, token);

    private void StartStreamForSlot(int slotIndex, NvrDevice device, int channel)
    {
        // 100% Popup Prevention: Never start streaming if this slot is not currently visible in the active layout
        if (_cctvGridSize == 1 && slotIndex != _cctvSelectedSlot)
        {
            return;
        }
        if (_cctvGridSize > 1 && slotIndex >= _cctvGridSize)
        {
            return;
        }

        CancellationToken token;
        lock (_slotCts)
        {
            if (_slotCts.TryGetValue(slotIndex, out var oldCts))
            {
                try { oldCts.Cancel(); oldCts.Dispose(); } catch { }
            }
            var cts = new CancellationTokenSource();
            _slotCts[slotIndex] = cts;
            token = cts.Token;
        }

        // 1. Immediately update UI to show informative connecting state
        Dispatcher.InvokeAsync(() =>
        {
            if (_cellUiCache.TryGetValue(slotIndex, out var ui))
            {
                string chName = device.GetChannelName(channel);
                ui.OsdTitle.Text = $"CH {channel:D2}: {chName} ({device.CleanHost})";
                ui.OsdStats.Text = "🟡 CONNECTING...";
                ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(250, 204, 21));
                ui.StandbyOverlay.Visibility = Visibility.Visible;
                ui.StandbyMessage.Text = $"Connecting to {device.Name}...\nChannel {channel:D2} • RTSP :{device.RtspPort}";
            }
        });

        Task.Run(async () =>
        {
            bool gateAcquired = false;
            try
            {
                if (token.IsCancellationRequested) return;

                // 2. Coalesced fast TCP reachability probe (1 probe per NVR host even on 32-ch Open All)
                bool isReachable = await FastProbeHostAsync(device.CleanHost, device.RtspPort > 0 ? device.RtspPort : 554, 650, token);
                if (token.IsCancellationRequested) return;

                if (!isReachable)
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (token.IsCancellationRequested) return;
                        if (_cellUiCache.TryGetValue(slotIndex, out var ui))
                        {
                            ui.StandbyOverlay.Visibility = Visibility.Visible;
                            ui.OsdStats.Text = "🔴 OFFLINE";
                            ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                            ui.StandbyMessage.Text = $"⚠️ Device Offline / Unreachable\n{device.Name} (Ch {channel:D2})\nHost: {device.CleanHost}:{device.RtspPort}\nCheck branch network connection.";
                        }
                    });
                    return;
                }

                // Pace concurrent stream launches gently to avoid CPU/RTSP spikes on 25-36ch walls
                await _streamStartGate.WaitAsync(token);
                gateAcquired = true;
                if (slotIndex > 0)
                {
                    await Task.Delay(15, token);
                }
                if (token.IsCancellationRequested) return;

                // Stop any previously active player for this slot OFF the UI thread before dispatching Play
                MediaPlayer? existingMp = null;
                await Dispatcher.InvokeAsync(() =>
                {
                    _slotMediaPlayers.TryGetValue(slotIndex, out existingMp);
                });
                if (existingMp != null)
                {
                    try
                    {
                        if (existingMp.NativeReference != IntPtr.Zero && existingMp.IsPlaying)
                        {
                            existingMp.Stop();
                        }
                    }
                    catch { }
                }
                if (token.IsCancellationRequested) return;

                // 3. Host is online! Lazy-initialize LibVLC off the UI thread before creating VideoView + MediaPlayer
                if (_cctvUseSmoothStreaming)
                {
                    var readyLibVlc = _globalLibVLC ?? await EnsureLibVlcInitializedAsync();
                    if (readyLibVlc == null || token.IsCancellationRequested) return;
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (token.IsCancellationRequested || !IsCctvLiveWallHosted || _cctvCurrentMode != "LIVE") return;
                        var (mp, vv) = EnsureSlotVideoViewAndPlayer(slotIndex);
                        if (mp == null || vv == null) return;

                        int attachAttempts = 0;
                        void TryStartEmbeddedPlay()
                        {
                            if (!CanStartEmbeddedVlcPlayback(
                                isCancelled: token.IsCancellationRequested,
                                isLiveWallHosted: IsCctvLiveWallHosted,
                                currentMode: _cctvCurrentMode,
                                slotHasView: _slotVideoViews.TryGetValue(slotIndex, out var currentVv) && ReferenceEquals(currentVv, vv),
                                slotHasUi: _cellUiCache.TryGetValue(slotIndex, out var liveUi) && liveUi.FeedHost.IsVisible && liveUi.FeedHost.Children.Contains(vv),
                                isViewLoaded: vv.IsLoaded,
                                isViewVisible: vv.IsVisible,
                                hasPresentationSource: PresentationSource.FromVisual(vv) != null))
                            {
                                return;
                            }

                            try
                            {
                                vv.ApplyTemplate();
                                vv.UpdateLayout();
                                if (!ReferenceEquals(vv.MediaPlayer, mp))
                                {
                                    vv.MediaPlayer = mp;
                                }

                                // CRITICAL: Never call mp.Play() until VideoView's embedded Win32 child HWND exists;
                                // calling Play() with mp.Hwnd == IntPtr.Zero spawns a detached "VLC (Direct3D11 output)" popup window.
                                if (mp.Hwnd == IntPtr.Zero)
                                {
                                    if (attachAttempts++ < 25)
                                    {
                                        _ = Task.Delay(60, token).ContinueWith(_ =>
                                        {
                                            if (!token.IsCancellationRequested)
                                            {
                                                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(TryStartEmbeddedPlay));
                                            }
                                        }, CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
                                    }
                                    return;
                                }

                                var streamQuality = (_cctvGridSize == 1) ? StreamQuality.MainStream : StreamQuality.SubStream;
                                string rtspUrl = NvrStreamHelper.BuildRtspUrl(device, channel, streamQuality);
                                int cachingMs = NvrStreamHelper.GetAdaptiveRtspCachingMs(device.CleanHost);

                                var libVlc = _globalLibVLC;
                                if (libVlc == null) return;
                                using var media = new Media(libVlc, rtspUrl, FromType.FromLocation);
                                media.AddOption(":rtsp-tcp");
                                media.AddOption($":network-caching={cachingMs}");
                                media.AddOption($":live-caching={cachingMs}");
                                media.AddOption(":clock-jitter=0");
                                media.AddOption(":clock-synchro=0");
                                media.AddOption(":drop-late-frames");
                                media.AddOption(":skip-frames");
                                media.AddOption(":avcodec-hw=any");
                                media.AddOption(":avcodec-fast");
                                media.AddOption(":avcodec-skiploopfilter=4");
                                media.AddOption(":avcodec-threads=2");
                                media.AddOption(":no-video-title-show");
                                media.AddOption(":embedded-video");

                                bool streamPlaying = false;
                                EventHandler<EventArgs>? onPlaying = null;
                                EventHandler<EventArgs>? onError = null;

                                onPlaying = (s, e) =>
                                {
                                    streamPlaying = true;
                                    try { mp.Playing -= onPlaying; } catch { }
                                    try { mp.EncounteredError -= onError; } catch { }

                                    Dispatcher.InvokeAsync(() =>
                                    {
                                        if (token.IsCancellationRequested) return;
                                        if (_cellUiCache.TryGetValue(slotIndex, out var ui))
                                        {
                                            ui.StandbyOverlay.Visibility = Visibility.Collapsed;
                                            string qLabel = (streamQuality == StreamQuality.SubStream) ? "SUB (30 FPS)" : "MAIN (1080P HD)";
                                            ui.OsdStats.Text = $"🟢 {qLabel}";
                                            ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                                        }
                                    });
                                };

                                onError = (s, e) =>
                                {
                                    streamPlaying = false;
                                    try { mp.Playing -= onPlaying; } catch { }
                                    try { mp.EncounteredError -= onError; } catch { }

                                    Dispatcher.InvokeAsync(() =>
                                    {
                                        if (token.IsCancellationRequested) return;
                                        if (_cellUiCache.TryGetValue(slotIndex, out var ui))
                                        {
                                            ui.StandbyOverlay.Visibility = Visibility.Visible;
                                            ui.OsdStats.Text = "🔴 RTSP ERROR";
                                            ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                                            ui.StandbyMessage.Text = $"⚠️ Stream Offline / Unreachable\n{device.Name} (Ch {channel:D2})\nHost: {device.CleanHost}:{device.RtspPort}\nCheck branch network connection.";
                                        }
                                    });
                                };

                                mp.Playing += onPlaying;
                                mp.EncounteredError += onError;

                                mp.Play(media);

                                // 5-second connection watchdog
                                _ = Task.Run(async () =>
                                {
                                    try
                                    {
                                        await Task.Delay(5000, token);
                                    }
                                    catch { return; }

                                    if (token.IsCancellationRequested) return;

                                    if (!streamPlaying)
                                    {
                                        try { mp.Playing -= onPlaying; } catch { }
                                        try { mp.EncounteredError -= onError; } catch { }

                                        await Dispatcher.InvokeAsync(() =>
                                        {
                                            if (token.IsCancellationRequested) return;
                                            if (_cellUiCache.TryGetValue(slotIndex, out var ui))
                                            {
                                                ui.StandbyOverlay.Visibility = Visibility.Visible;
                                                ui.OsdStats.Text = "⚠️ TIMEOUT";
                                                ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                                                ui.StandbyMessage.Text = $"⚠️ Connection Timeout\n{device.Name} (Ch {channel:D2})\nNo RTSP response from {device.CleanHost}:{device.RtspPort}.";
                                            }
                                        });
                                    }
                                }, token);
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine($"Error playing RTSP stream for slot {slotIndex}: {ex.Message}");
                            }
                        }

                        if (!vv.IsLoaded || PresentationSource.FromVisual(vv) == null)
                        {
                            RoutedEventHandler? onLoaded = null;
                            onLoaded = (s, e) =>
                            {
                                vv.Loaded -= onLoaded;
                                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(TryStartEmbeddedPlay));
                            };
                            vv.Loaded += onLoaded;
                        }
                        else
                        {
                            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(TryStartEmbeddedPlay));
                        }
                    }, DispatcherPriority.Loaded);
                }
                else
                {
                    await PollSingleSlotFrameAsync(slotIndex, device, channel);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to start RTSP stream: {ex.Message}");
            }
            finally
            {
                if (gateAcquired)
                {
                    try { _streamStartGate.Release(); } catch { }
                }
            }
        });
    }

    private void TriggerImmediateStreamStart()
    {
        if (_cctvGridSize == 1)
        {
            // In 1x1 Focus mode, ONLY stream the selected slot inside the embedded host!
            int targetSlot = _cctvSelectedSlot;

            // Stop all other slots off UI thread to prevent LibVLC from opening detached Direct3D11 popup windows
            var otherPlayers = _slotMediaPlayers
                .Where(kvp => kvp.Key != targetSlot && kvp.Value != null)
                .Select(kvp => kvp.Value)
                .ToList();
            StopPlayersOffThread(otherPlayers, disposeAfter: false);

            if (_cctvSlots.TryGetValue(targetSlot, out var selSlot))
            {
                StartStreamForSlot(targetSlot, selSlot.Device, selSlot.Channel);
            }
            else if (_cctvSlots.TryGetValue(0, out var slot0))
            {
                _cctvSelectedSlot = 0;
                StartStreamForSlot(0, slot0.Device, slot0.Channel);
            }
            return;
        }

        var extraPlayersToStop = new List<MediaPlayer>();
        foreach (var kvp in _cctvSlots)
        {
            if (kvp.Key < _cctvGridSize)
            {
                StartStreamForSlot(kvp.Key, kvp.Value.Device, kvp.Value.Channel);
            }
            else if (_slotMediaPlayers.TryGetValue(kvp.Key, out var mp))
            {
                extraPlayersToStop.Add(mp);
            }
        }
        StopPlayersOffThread(extraPlayersToStop, disposeAfter: false);
    }

    private void UpdateSlotMetadataUi(int slotIndex, NvrDevice device, int channel)
    {
        if (!_cellUiCache.TryGetValue(slotIndex, out var ui)) return;

        string chName = device.GetChannelName(channel);
        ui.OsdTitle.Text = $"CH {channel:D2}: {chName} ({device.Host})";
        ui.OsdStats.Text = "CONNECTING...";
        ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(250, 204, 21));
        ui.StandbyMessage.Text = $"Connecting to {device.Name}...\n{device.Host} (Ch {channel})";
    }

    private void ClearSlot(int slotIndex)
    {
        lock (_slotCts)
        {
            if (_slotCts.TryGetValue(slotIndex, out var cts))
            {
                try { cts.Cancel(); cts.Dispose(); } catch { }
                _slotCts.Remove(slotIndex);
            }
        }

        _cctvSlots.Remove(slotIndex);

        if (_slotVideoViews.TryGetValue(slotIndex, out var vv))
        {
            try { vv.MediaPlayer = null; } catch { }
            if (_cellUiCache.TryGetValue(slotIndex, out var cellUi) && cellUi.FeedHost.Children.Contains(vv))
            {
                cellUi.FeedHost.Children.Remove(vv);
                _cellUiCache[slotIndex] = cellUi with { VlcView = null };
            }
            _slotVideoViews.Remove(slotIndex);
        }

        if (_slotMediaPlayers.TryGetValue(slotIndex, out var mp))
        {
            _slotMediaPlayers.Remove(slotIndex);
            StopPlayerOffThread(mp, disposeAfter: true);
        }

        if (_cellUiCache.TryGetValue(slotIndex, out var ui))
        {
            ui.OsdTitle.Text = $"SLOT {slotIndex + 1}: [EMPTY]";
            ui.OsdStats.Text = "STANDBY";
            ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            ui.VideoImg.Source = null;
            ui.StandbyOverlay.Visibility = Visibility.Visible;
            ui.StandbyMessage.Text = "Select an NVR/DVR or camera from\nthe sidebar to stream this cell";
        }
        if (_cctvActiveFeedsCounter != null)
        {
            _cctvActiveFeedsCounter.Text = $"Active Feeds: {_cctvSlots.Count}  •  ";
        }
    }

    private void StartCctvTimerOnly()
    {
        if (_cctvIsMonitoring) return;
        _cctvIsMonitoring = true;

        _cctvRefreshTimer?.Stop();
        _cctvRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _cctvRefreshTimer.Tick += async (s, e) =>
        {
            if (!_cctvIsMonitoring || _cctvSlots.Count == 0) return;

            if (!_cctvUseSmoothStreaming)
            {
                await TriggerImmediateFramePollAsync();
            }
            else
            {
                string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                foreach (var kvp in _cellUiCache)
                {
                    if (_cctvSlots.ContainsKey(kvp.Key))
                    {
                        kvp.Value.OsdTime.Text = nowStr;
                    }
                }
            }
        };
        _cctvRefreshTimer.Start();
    }

    private void StartCctvMonitoring()
    {
        if (_cctvIsMonitoring) return;
        StartCctvTimerOnly();

        if (_cctvSlots.Count > 0)
        {
            TriggerImmediateStreamStart();
        }
    }

    private void StopCctvMonitoring(bool disposePlayers = false)
    {
        _cctvIsMonitoring = false;
        _cctvRefreshTimer?.Stop();
        _cctvRefreshTimer = null;

        lock (_slotCts)
        {
            foreach (var cts in _slotCts.Values)
            {
                try { cts.Cancel(); cts.Dispose(); } catch { }
            }
            _slotCts.Clear();
        }

        if (disposePlayers)
        {
            foreach (var vv in _slotVideoViews.Values)
            {
                try { vv.MediaPlayer = null; } catch { }
            }
            foreach (var slotIdx in _cellUiCache.Keys.ToList())
            {
                var cellUi = _cellUiCache[slotIdx];
                if (cellUi.VlcView != null && cellUi.FeedHost.Children.Contains(cellUi.VlcView))
                {
                    cellUi.FeedHost.Children.Remove(cellUi.VlcView);
                    _cellUiCache[slotIdx] = cellUi with { VlcView = null };
                }
            }
            _slotVideoViews.Clear();

            var players = _slotMediaPlayers.Values.ToList();
            _slotMediaPlayers.Clear();
            Task.Run(() =>
            {
                foreach (var mp in players)
                {
                    try
                    {
                        if (mp != null && mp.NativeReference != IntPtr.Zero && mp.IsPlaying)
                        {
                            mp.Stop();
                        }
                        mp?.Dispose();
                    }
                    catch { }
                }
            });
        }
        else
        {
            var players = _slotMediaPlayers.Values.ToList();
            Task.Run(() =>
            {
                foreach (var mp in players)
                {
                    try
                    {
                        if (mp != null && mp.NativeReference != IntPtr.Zero && mp.IsPlaying)
                        {
                            mp.Stop();
                        }
                    }
                    catch { }
                }
            });
        }
    }

    public void DisposeCctvResources()
    {
        _cctvAutoTourTimer?.Stop();
        StopCctvMonitoring(disposePlayers: true);

        try { if (_playbackVideoView != null) _playbackVideoView.MediaPlayer = null; } catch { }
        var oldPb = _playbackMediaPlayer;
        _playbackMediaPlayer = null;
        StopPlayerOffThread(oldPb, disposeAfter: true);
        _playbackTimelineTimer?.Stop();
        _playbackTimelineTimer = null;
    }

    private async Task TriggerImmediateFramePollAsync()
    {
        if (!_cctvIsMonitoring) return;

        var tasks = new List<Task>();
        lock (_cctvSlots)
        {
            foreach (var kvp in _cctvSlots)
            {
                if (kvp.Key < _cctvGridSize)
                {
                    tasks.Add(PollSingleSlotFrameAsync(kvp.Key, kvp.Value.Device, kvp.Value.Channel));
                }
            }
        }
        await Task.WhenAll(tasks);
    }

    private async Task PollSingleSlotFrameAsync(int slotIndex, NvrDevice device, int channel)
    {
        var sw = Stopwatch.StartNew();
        byte[]? imgBytes = null;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            imgBytes = await NvrStreamHelper.FetchSnapshotBytesAsync(device, channel, cts.Token);
        }
        catch { }
        sw.Stop();

        await Dispatcher.InvokeAsync(() =>
        {
            if (!_cellUiCache.TryGetValue(slotIndex, out var ui)) return;
            ui.OsdTime.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            if (imgBytes != null && imgBytes.Length > 200)
            {
                try
                {
                    var bmp = new BitmapImage();
                    using (var ms = new MemoryStream(imgBytes))
                    {
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = ms;
                        bmp.EndInit();
                    }
                    bmp.Freeze();

                    ui.VideoImg.Source = bmp;
                    ui.StandbyOverlay.Visibility = Visibility.Collapsed;
                    ui.OsdStats.Text = $"🟢 LIVE • {sw.ElapsedMilliseconds}ms";
                    ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                }
                catch
                {
                    ui.OsdStats.Text = "🔴 DECODE ERROR";
                }
            }
            else
            {
                ui.StandbyOverlay.Visibility = Visibility.Visible;
                ui.OsdStats.Text = "🔴 OFFLINE";
                ui.OsdStats.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                ui.StandbyMessage.Text = $"[CAMERA OFFLINE]\n{device.Name} (Ch {channel:D2})\nVerify NVR IP on branch LAN.";
            }
        });
    }

    // ─── 5. NVR RECORDING PLAYBACK STUDIO (OVERHAULED & SLEEK) ───────────────
    private UIElement BuildCctvPlaybackView()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Query & filter bar + Available days
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Player Canvas (With Separate Header)
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Timeline & Transport bar

        // 1. Query / Filter Bar & Available Recording Days Strip
        var filterBar = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var filterMainStack = new StackPanel();

        // Row A: Main Form Controls (NVR, Camera Channel with Switchers, Date, Time, Action Buttons)
        var fGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) }); // NVR
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); // Camera + Prev/Next
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) }); // Date Picker
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); // Time Range + Jump
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Space
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Action Buttons

        // NVR Combo
        var spNvr = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        spNvr.Children.Add(CreateFieldHeader("Surveillance NVR / DVR:"));
        _cmbPlaybackNvr = new ComboBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 26, 4), VerticalContentAlignment = VerticalAlignment.Center };
        _cmbPlaybackNvr.SelectionChanged += (s, e) =>
        {
            PopulatePlaybackCameraDropdown();
            UpdateDateChipsHighlight();
        };
        spNvr.Children.Add(_cmbPlaybackNvr);
        Grid.SetColumn(spNvr, 0);
        fGrid.Children.Add(spNvr);

        // Camera Channel Combo with [ |◀ Prev ] and [ Next ▶| ] Buttons
        var spCam = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        spCam.Children.Add(CreateFieldHeader("Camera Channel:"));
        var camRow = new StackPanel { Orientation = Orientation.Horizontal };

        var btnPrevCamField = new Button
        {
            Content = "◀",
            Width = 26,
            Height = 28,
            FontSize = 10,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            ToolTip = "Switch to previous camera channel (|◀)",
            Cursor = Cursors.Hand
        };
        btnPrevCamField.Click += (s, e) => SelectPreviousCameraPlayback();
        camRow.Children.Add(btnPrevCamField);

        _cmbPlaybackCamera = new ComboBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 26, 4), VerticalContentAlignment = VerticalAlignment.Center, Width = 165, Margin = new Thickness(2, 0, 2, 0) };
        _cmbPlaybackCamera.SelectionChanged += (s, e) =>
        {
            UpdatePlaybackCamOverlayTitle();
        };
        camRow.Children.Add(_cmbPlaybackCamera);

        var btnNextCamField = new Button
        {
            Content = "▶",
            Width = 26,
            Height = 28,
            FontSize = 10,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            ToolTip = "Switch to next camera channel (▶|)",
            Cursor = Cursors.Hand
        };
        btnNextCamField.Click += (s, e) => SelectNextCameraPlayback();
        camRow.Children.Add(btnNextCamField);

        spCam.Children.Add(camRow);
        Grid.SetColumn(spCam, 1);
        fGrid.Children.Add(spCam);

        // Date Picker with NVR Retention Availability Dot Indicator
        var spDate = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        spDate.Children.Add(CreateFieldHeader("Recording Date (● = Available):"));
        _dpPlaybackDate = new DatePicker
        {
            Height = 28,
            FontSize = 11.5,
            SelectedDate = DateTime.Today,
            DisplayDateEnd = DateTime.Today,
            DisplayDateStart = DateTime.Today.AddDays(-45),
            CalendarStyle = BuildPlaybackCalendarStyle(),
            ToolTip = "Dates marked with a green dot (●) have NVR recording playback available up through Today"
        };
        _dpPlaybackDate.SelectedDateChanged += (s, e) => UpdateDateChipsHighlight();
        _dpPlaybackDate.CalendarOpened += (s, e) => RefreshPlaybackCalendarAvailability();
        spDate.Children.Add(_dpPlaybackDate);
        Grid.SetColumn(spDate, 2);
        fGrid.Children.Add(spDate);

        // Time Range
        var spTime = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        spTime.Children.Add(CreateFieldHeader("Exact Time Range (Start - End):"));
        var timeRow = new StackPanel { Orientation = Orientation.Horizontal };
        _txtPlaybackStartTime = new TextBox { Text = "09:00:00", Width = 78, Height = 36, FontSize = 12, Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center };
        var lblDash = new TextBlock { Text = " - ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
        _txtPlaybackEndTime = new TextBox { Text = "18:00:00", Width = 78, Height = 36, FontSize = 12, Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center };
        timeRow.Children.Add(_txtPlaybackStartTime);
        timeRow.Children.Add(lblDash);
        timeRow.Children.Add(_txtPlaybackEndTime);

        var btnJumpExact = new Button
        {
            Content = "🎯 Jump",
            Height = 36,
            Padding = new Thickness(8, 0, 8, 0),
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(6, 0, 0, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Seek playback directly to the exact start time typed"
        };
        btnJumpExact.Click += (s, e) =>
        {
            if (TimeSpan.TryParse(_txtPlaybackStartTime.Text.Trim(), out var ts))
            {
                JumpToExactTime(ts);
            }
        };
        timeRow.Children.Add(btnJumpExact);

        spTime.Children.Add(timeRow);
        Grid.SetColumn(spTime, 3);
        fGrid.Children.Add(spTime);

        // Action Buttons: 1-Click Instant Play, Play Footage, Local, Web
        var actStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };

        var btnOneClick = new Button
        {
            Content = "⚡ 1-Click Play (Last 1h)",
            Height = 28,
            Padding = new Thickness(12, 0, 12, 0),
            FontWeight = FontWeights.ExtraBold,
            Background = new SolidColorBrush(Color.FromRgb(5, 150, 105)), // Emerald
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand,
            ToolTip = "1-Click Instant Playback: immediately starts streaming recorded footage from 1 hour ago up to now"
        };
        btnOneClick.Click += (s, e) => StartOneClickInstantPlay();
        actStack.Children.Add(btnOneClick);

        var btnQuery = new Button
        {
            Content = "▶ Play Footage",
            Height = 28,
            Padding = new Thickness(12, 0, 12, 0),
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Stream footage from selected start time"
        };
        btnQuery.Click += (s, e) => StartNvrPlaybackFromForm();
        actStack.Children.Add(btnQuery);

        var btnOpenLocal = new Button
        {
            Content = "📂 Local Video",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 6, 0),
            ToolTip = "Open and play back recorded surveillance video file (.mp4, .mkv, .avi, .dav)",
            Cursor = Cursors.Hand
        };
        btnOpenLocal.Click += (s, e) => OpenLocalVideoFile();
        actStack.Children.Add(btnOpenLocal);

        var btnWebPlay = new Button
        {
            Content = "🌐 Web Console",
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            ToolTip = "Open NVR's browser playback portal",
            Cursor = Cursors.Hand
        };
        btnWebPlay.Click += (s, e) => OpenNvrWebPlaybackPortal();
        actStack.Children.Add(btnWebPlay);

        Grid.SetColumn(actStack, 5);
        fGrid.Children.Add(actStack);

        filterMainStack.Children.Add(fGrid);

        // Row B: Available Recording Days Strip (Green Tick Marks on Dates with Playback)
        filterMainStack.Children.Add(BuildAvailableRecordingDaysStrip());

        filterBar.Child = filterMainStack;
        _playbackFilterBar = filterBar;
        Grid.SetRow(filterBar, 0);
        root.Children.Add(filterBar);

        // 2. Playback Video Canvas with SEPARATE Non-Overlapping Top Bar (Solves Airspace bug)
        var playerBorder = new Border
        {
            Background = Brushes.Black,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true
        };
        _playbackPlayerBorder = playerBorder;

        var playerLayoutGrid = new Grid();
        playerLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Row 0: Dedicated OSD Header
        playerLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Row 1: Video Surface

        // Dedicated Top OSD Header (Never covered by Win32 HWND)
        var osdTopBar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Height = 36,
            Padding = new Thickness(12, 0, 12, 0)
        };
        var osdGrid = new Grid();
        osdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Col 0: Title
        osdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 1: Exact Camera Clock
        osdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 2: Switchers, Zoom, Fullscreen

        _lblPlaybackCamOverlayTitle = new TextBlock
        {
            Text = "RECORDING PLAYBACK STUDIO",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(_lblPlaybackCamOverlayTitle, 0);
        osdGrid.Children.Add(_lblPlaybackCamOverlayTitle);

        // Col 1: Exact Live Footage Camera Clock
        _lblPlaybackExactTimestamp = new TextBlock
        {
            Text = "⏱️ Camera Clock: --:--:--",
            FontSize = 11.5,
            FontFamily = new FontFamily("Consolas, Segoe UI"),
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)), // Emerald
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 12, 0),
            ToolTip = "Exact synchronized time of the surveillance footage on the NVR"
        };
        Grid.SetColumn(_lblPlaybackExactTimestamp, 1);
        osdGrid.Children.Add(_lblPlaybackExactTimestamp);

        // Col 2: Previous / Next Camera buttons directly in dedicated header
        var osdSwitchStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnOsdPrev = new Button
        {
            Content = "◀ Prev Camera",
            Height = 24,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 0, 8, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btnOsdPrev.Click += (s, e) => SelectPreviousCameraPlayback();
        osdSwitchStack.Children.Add(btnOsdPrev);

        var btnOsdNext = new Button
        {
            Content = "Next Camera ▶",
            Height = 24,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 0, 8, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btnOsdNext.Click += (s, e) => SelectNextCameraPlayback();
        osdSwitchStack.Children.Add(btnOsdNext);

        // Playback Zoom Controls
        var pbZoomSep = new Border { Width = 1, Height = 16, Background = new SolidColorBrush(Color.FromRgb(71, 85, 105)), Margin = new Thickness(6, 0, 6, 0) };
        osdSwitchStack.Children.Add(pbZoomSep);

        var btnPbZoomOut = CreateSmallHeaderButton("➖", "Zoom Out (or Ctrl + Scroll Down)", () => SetPlaybackZoom(_playbackZoomLevel switch
        {
            > 3.0f => 3.0f,
            > 2.0f => 2.0f,
            > 1.5f => 1.5f,
            _ => 1.0f
        }));
        _lblPlaybackZoomDisplay = new TextBlock
        {
            Text = "1.0x",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 28,
            TextAlignment = TextAlignment.Center
        };
        var btnPbZoomIn = CreateSmallHeaderButton("➕", "Zoom In (or Ctrl + Scroll Up)", () => SetPlaybackZoom(_playbackZoomLevel switch
        {
            < 1.5f => 1.5f,
            < 2.0f => 2.0f,
            < 3.0f => 3.0f,
            _ => 4.0f
        }));
        var btnPbBoxZoom = CreateSmallHeaderButton("📐 Zoom Box", "Selective Box Zoom: Draw rectangle over footage to zoom into specific incident area", StartPlaybackSelectiveZoom);
        btnPbBoxZoom.Background = new SolidColorBrush(Color.FromRgb(30, 58, 138));
        btnPbBoxZoom.Foreground = Brushes.White;
        _btnPbZoomReset = CreateSmallHeaderButton("🔄 Fit", "Reset Zoom to Fit", ResetPlaybackZoom);

        osdSwitchStack.Children.Add(btnPbZoomOut);
        osdSwitchStack.Children.Add(_lblPlaybackZoomDisplay);
        osdSwitchStack.Children.Add(btnPbZoomIn);
        osdSwitchStack.Children.Add(btnPbBoxZoom);
        osdSwitchStack.Children.Add(_btnPbZoomReset);

        // Fullscreen Toggle in OSD Header
        var fsSep = new Border { Width = 1, Height = 16, Background = new SolidColorBrush(Color.FromRgb(71, 85, 105)), Margin = new Thickness(6, 0, 6, 0) };
        osdSwitchStack.Children.Add(fsSep);

        _btnOsdFullscreen = new Button
        {
            Content = "⛶ Fullscreen",
            Height = 24,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 10, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Enter immersive full-screen camera playback view (Press Esc to exit)"
        };
        _btnOsdFullscreen.Click += (s, e) => TogglePlaybackFullscreen();
        osdSwitchStack.Children.Add(_btnOsdFullscreen);

        Grid.SetColumn(osdSwitchStack, 2);
        osdGrid.Children.Add(osdSwitchStack);
        osdTopBar.Child = osdGrid;

        Grid.SetRow(osdTopBar, 0);
        playerLayoutGrid.Children.Add(osdTopBar);

        // Video Surface Host (Row 1)
        var videoSurfaceHost = new Grid { Background = Brushes.Black, ClipToBounds = true };
        _playbackVideoHost = videoSurfaceHost;

        Point pbDragStart = new Point(0, 0);
        bool pbIsPanning = false;

        videoSurfaceHost.PreviewMouseLeftButtonDown += (s, e) =>
        {
            if (_playbackZoomLevel > 1.01f)
            {
                pbDragStart = e.GetPosition(videoSurfaceHost);
                pbIsPanning = true;
                videoSurfaceHost.CaptureMouse();
                videoSurfaceHost.Cursor = Cursors.SizeAll;
                e.Handled = true;
            }
        };

        videoSurfaceHost.PreviewMouseMove += (s, e) =>
        {
            if (pbIsPanning && e.LeftButton == MouseButtonState.Pressed)
            {
                var cur = e.GetPosition(videoSurfaceHost);
                double dx = cur.X - pbDragStart.X;
                double dy = cur.Y - pbDragStart.Y;
                pbDragStart = cur;

                _playbackPanX -= dx;
                _playbackPanY -= dy;
                SetPlaybackZoom(_playbackZoomLevel);
                e.Handled = true;
            }
        };

        videoSurfaceHost.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (pbIsPanning)
            {
                pbIsPanning = false;
                if (videoSurfaceHost.IsMouseCaptured) videoSurfaceHost.ReleaseMouseCapture();
                videoSurfaceHost.Cursor = Cursors.Arrow;
                e.Handled = true;
            }
        };

        videoSurfaceHost.PreviewMouseRightButtonDown += (s, e) =>
        {
            if (_playbackZoomLevel > 1.01f)
            {
                ResetPlaybackZoom();
                e.Handled = true;
            }
        };

        videoSurfaceHost.PreviewMouseWheel += (s, e) =>
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || _playbackZoomLevel > 1.01f)
            {
                float delta = e.Delta > 0 ? 0.25f : -0.25f;
                SetPlaybackZoom(_playbackZoomLevel + delta);
                e.Handled = true;
            }
        };

        void AttachPlaybackVlcObjects(LibVLC libVlc)
        {
            if (_playbackVideoView != null && _playbackMediaPlayer != null) return;
            try
            {
                _playbackMediaPlayer = new MediaPlayer(libVlc);
                _playbackVideoView = new VideoView
                {
                    MediaPlayer = _playbackMediaPlayer,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                _playbackVideoView.Loaded += (s, e) =>
                {
                    try { _playbackVideoView.MediaPlayer = _playbackMediaPlayer; } catch { }
                };
                videoSurfaceHost.Children.Insert(0, _playbackVideoView);
            }
            catch { }
        }

        if (_globalLibVLC != null)
        {
            AttachPlaybackVlcObjects(_globalLibVLC);
        }
        else
        {
            _ = EnsureLibVlcInitializedAsync().ContinueWith(t =>
            {
                if (t.Result != null)
                {
                    Dispatcher.InvokeAsync(() =>
                    {
                        if (_cctvPlaybackContent != null) AttachPlaybackVlcObjects(t.Result);
                    });
                }
            }, TaskScheduler.Default);
        }

        // Native WPF MediaElement Fallback
        _fallbackPlaybackMediaElement = new MediaElement
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Manual,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed
        };
        videoSurfaceHost.Children.Add(_fallbackPlaybackMediaElement);

        // Playback Status Message
        _lblPlaybackStatus = new TextBlock
        {
            Text = "Select an NVR, camera channel, and recording day above, then click '⚡ Play Footage'",
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        videoSurfaceHost.Children.Add(_lblPlaybackStatus);

        Grid.SetRow(videoSurfaceHost, 1);
        playerLayoutGrid.Children.Add(videoSurfaceHost);

        playerBorder.Child = playerLayoutGrid;
        Grid.SetRow(playerBorder, 1);
        root.Children.Add(playerBorder);

        // 3. Playback Timeline & Transport Controls
        var transportBar = BuildPlaybackTransportBar();
        _playbackTransportBar = transportBar as Border ?? new Border();
        Grid.SetRow(transportBar, 2);
        root.Children.Add(transportBar);

        // Timer for scrub position updates (runs only while actively playing)
        _playbackTimelineTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _playbackTimelineTimer.Tick += OnPlaybackTimelineTick;

        return root;
    }

    private sealed class PlaybackCalendarDotConverter : IValueConverter
    {
        private readonly Func<int> _getRetentionDays;

        public PlaybackCalendarDotConverter(Func<int> getRetentionDays)
        {
            _getRetentionDays = getRetentionDays;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DateTime dt)
            {
                return NvrStreamHelper.HasPlaybackPreviewOnDate(dt, _getRetentionDays())
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    private int GetCurrentPlaybackRetentionDays()
    {
        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (devIdx >= 0 && devIdx < devices.Count)
        {
            int days = devices[devIdx].PlaybackDays;
            return days > 0 ? days : 30;
        }
        return 30;
    }

    private void RefreshPlaybackCalendarAvailability()
    {
        if (_dpPlaybackDate == null) return;
        int retentionDays = GetCurrentPlaybackRetentionDays();
        _playbackRetentionCutoffDate = DateTime.Today.AddDays(-retentionDays);
        _dpPlaybackDate.DisplayDateEnd = DateTime.Today;
        _dpPlaybackDate.DisplayDateStart = DateTime.Today.AddDays(-Math.Max(retentionDays + 14, 45));
        _dpPlaybackDate.CalendarStyle = BuildPlaybackCalendarStyle();
    }

    private Style BuildPlaybackCalendarStyle()
    {
        bool dark = IsDarkMode;

        var dayStyle = new Style(typeof(CalendarDayButton));
        dayStyle.Setters.Add(new Setter(Control.FontSizeProperty, 11.5));
        dayStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
        dayStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        dayStyle.Setters.Add(new Setter(Control.ForegroundProperty, dark
            ? new SolidColorBrush(Color.FromRgb(241, 245, 249))
            : new SolidColorBrush(Color.FromRgb(15, 23, 42))));

        var template = new ControlTemplate(typeof(CalendarDayButton));

        var cellBorder = new FrameworkElementFactory(typeof(Border), "DayBorder");
        cellBorder.SetValue(FrameworkElement.MinWidthProperty, 30.0);
        cellBorder.SetValue(FrameworkElement.MinHeightProperty, 28.0);
        cellBorder.SetValue(FrameworkElement.MarginProperty, new Thickness(1));
        cellBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        cellBorder.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        cellBorder.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        cellBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));

        var innerGrid = new FrameworkElementFactory(typeof(Grid));

        var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter), "DayText");
        contentPresenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        contentPresenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        contentPresenter.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 6));
        innerGrid.AppendChild(contentPresenter);

        // Small green dot at the bottom of dates where playback / preview recordings are available up through Today
        var availDot = new FrameworkElementFactory(typeof(Ellipse), "AvailDot");
        availDot.SetValue(FrameworkElement.WidthProperty, 5.5);
        availDot.SetValue(FrameworkElement.HeightProperty, 5.5);
        availDot.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        availDot.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Bottom);
        availDot.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 2));
        availDot.SetValue(Shape.FillProperty, new SolidColorBrush(Color.FromRgb(16, 185, 129))); // Emerald #10B981
        availDot.SetBinding(UIElement.VisibilityProperty, new Binding(".")
        {
            Converter = new PlaybackCalendarDotConverter(GetCurrentPlaybackRetentionDays)
        });
        innerGrid.AppendChild(availDot);

        cellBorder.AppendChild(innerGrid);
        template.VisualTree = cellBorder;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, dark
            ? new SolidColorBrush(Color.FromRgb(51, 65, 85))
            : new SolidColorBrush(Color.FromRgb(239, 246, 255)), "DayBorder"));
        template.Triggers.Add(hoverTrigger);

        var todayTrigger = new Trigger { Property = CalendarDayButton.IsTodayProperty, Value = true };
        todayTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(2, 132, 199)), "DayBorder"));
        todayTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        template.Triggers.Add(todayTrigger);

        var selectedTrigger = new Trigger { Property = CalendarDayButton.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(29, 78, 216)), "DayBorder"));
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        selectedTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        selectedTrigger.Setters.Add(new Setter(Shape.FillProperty, new SolidColorBrush(Color.FromRgb(167, 243, 208)), "AvailDot"));
        template.Triggers.Add(selectedTrigger);

        var inactiveTrigger = new Trigger { Property = CalendarDayButton.IsInactiveProperty, Value = true };
        inactiveTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
        template.Triggers.Add(inactiveTrigger);

        var blackoutTrigger = new Trigger { Property = CalendarDayButton.IsBlackedOutProperty, Value = true };
        blackoutTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.25));
        template.Triggers.Add(blackoutTrigger);

        dayStyle.Setters.Add(new Setter(Control.TemplateProperty, template));

        var calStyle = new Style(typeof(System.Windows.Controls.Calendar));
        calStyle.Setters.Add(new Setter(System.Windows.Controls.Calendar.CalendarDayButtonStyleProperty, dayStyle));
        if (dark)
        {
            calStyle.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(30, 41, 59))));
            calStyle.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(248, 250, 252))));
        }
        return calStyle;
    }

    // ─── Available Recording Days Strip (Green Dot / Tick Indicators on Dates with Playback) ─────
    private UIElement BuildAvailableRecordingDaysStrip()
    {
        var border = new Border
        {
            Background = IsDarkMode ? BgCardAlt : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6, 10, 6)
        };

        var stack = new StackPanel();

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Label
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Chips
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Retention badge

        var lbl = new TextBlock
        {
            Text = "📅 NVR RECORDING CALENDAR: ",
            FontSize = 10.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(lbl, 0);
        topRow.Children.Add(lbl);

        var chipsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _playbackDateChips.Clear();

        // 8 quick chips with green dot + tick marks indicating playback recording is present up through Today
        for (int i = 0; i <= 7; i++)
        {
            int daysAgo = i;
            DateTime targetDate = DateTime.Today.AddDays(-daysAgo);
            string label = (daysAgo == 0) ? "● Today" : (daysAgo == 1 ? "● Yesterday" : $"● -{daysAgo}d ({targetDate:MMM dd})");

            var chip = new Button
            {
                Content = label,
                Height = 25,
                FontSize = 10,
                FontWeight = (daysAgo == 0) ? FontWeights.Bold : FontWeights.Normal,
                Background = (daysAgo == 0) ? SvllBlue : CctvSurfaceBrush,
                Foreground = (daysAgo == 0) ? Brushes.White : TextDark,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(0, 0, 4, 0),
                Tag = targetDate,
                Cursor = Cursors.Hand,
                ToolTip = $"● Playback & preview recordings available till {targetDate:dddd, MMMM dd, yyyy}"
            };

            chip.Click += (s, e) =>
            {
                _dpPlaybackDate.SelectedDate = targetDate;
                UpdateDateChipsHighlight();
                StartNvrPlaybackFromForm();
            };

            _playbackDateChips.Add(chip);
            chipsPanel.Children.Add(chip);
        }

        Grid.SetColumn(chipsPanel, 1);
        topRow.Children.Add(chipsPanel);

        // Prominent Green Dot Legend on Right
        _lblPlaybackRecordingAvail = new TextBlock
        {
            Text = "● PLAYBACK AVAILABLE TILL TODAY (PAST 30 DAYS ON NVR HDD)",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(5, 150, 105)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_lblPlaybackRecordingAvail, 2);
        topRow.Children.Add(_lblPlaybackRecordingAvail);

        stack.Children.Add(topRow);

        // Validation status strip
        _lblDateValidationBadge = new TextBlock
        {
            Text = $"● Selected Date ({DateTime.Today:dd-MMM-yyyy}) has verified 24-hour surveillance video stored on branch NVR.",
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            Margin = new Thickness(0, 4, 0, 0)
        };
        stack.Children.Add(_lblDateValidationBadge);

        border.Child = stack;
        return border;
    }

    private void UpdateDateChipsHighlight()
    {
        var sel = _dpPlaybackDate.SelectedDate?.Date ?? DateTime.Today;
        int retentionDays = GetCurrentPlaybackRetentionDays();
        _playbackRetentionCutoffDate = DateTime.Today.AddDays(-retentionDays);

        if (_dpPlaybackDate != null)
        {
            _dpPlaybackDate.DisplayDateEnd = DateTime.Today;
            _dpPlaybackDate.DisplayDateStart = DateTime.Today.AddDays(-Math.Max(retentionDays + 14, 45));
            _dpPlaybackDate.CalendarStyle = BuildPlaybackCalendarStyle();
        }

        if (_lblPlaybackRecordingAvail != null)
        {
            _lblPlaybackRecordingAvail.Text = $"● DOT = PLAYBACK AVAILABLE (PAST {retentionDays} DAYS TILL {DateTime.Today:dd-MMM})";
        }

        foreach (var chip in _playbackDateChips)
        {
            if (chip.Tag is DateTime dt && dt.Date == sel)
            {
                chip.Background = SvllBlue;
                chip.Foreground = Brushes.White;
                chip.FontWeight = FontWeights.Bold;
            }
            else
            {
                chip.Background = IsDarkMode ? BgCard : Brushes.White;
                chip.Foreground = TextDark;
                chip.FontWeight = FontWeights.Normal;
            }
        }

        if (_lblDateValidationBadge != null)
        {
            bool inRange = NvrStreamHelper.HasPlaybackPreviewOnDate(sel, retentionDays);
            if (inRange)
            {
                _lblDateValidationBadge.Text = $"● Verified: Surveillance recordings & preview available on NVR storage ({retentionDays}-day retention till Today) for {sel:dddd, MMMM dd, yyyy}.";
                _lblDateValidationBadge.Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52));
            }
            else
            {
                _lblDateValidationBadge.Text = $"🔴 ✕ Notice: Selected date ({sel:dd-MMM-yyyy}) is outside the NVR's {retentionDays}-day retention buffer (available from {_playbackRetentionCutoffDate:dd-MMM-yyyy} till Today).";
                _lblDateValidationBadge.Foreground = SvllRed;
            }
        }
    }

    // ─── Playback Channel Switching Methods ──────────────────────────────────
    private void SelectPreviousCameraPlayback()
    {
        if (_cmbPlaybackCamera == null || _cmbPlaybackCamera.Items.Count == 0) return;

        int cur = _cmbPlaybackCamera.SelectedIndex;
        int next = (cur - 1 + _cmbPlaybackCamera.Items.Count) % _cmbPlaybackCamera.Items.Count;
        _cmbPlaybackCamera.SelectedIndex = next;

        StartNvrPlaybackFromForm();
    }

    private void SelectNextCameraPlayback()
    {
        if (_cmbPlaybackCamera == null || _cmbPlaybackCamera.Items.Count == 0) return;

        int cur = _cmbPlaybackCamera.SelectedIndex;
        int next = (cur + 1) % _cmbPlaybackCamera.Items.Count;
        _cmbPlaybackCamera.SelectedIndex = next;

        StartNvrPlaybackFromForm();
    }

    private void UpdatePlaybackCamOverlayTitle()
    {
        if (_lblPlaybackCamOverlayTitle == null) return;

        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        int camIdx = _cmbPlaybackCamera?.SelectedIndex ?? 0;

        if (devIdx >= 0 && devIdx < devices.Count)
        {
            var d = devices[devIdx];
            int ch = camIdx + 1;
            _lblPlaybackCamOverlayTitle.Text = $"📹 {d.Name} — CH {ch:D2}: {d.GetChannelName(ch)} ({d.Host})";
        }
    }

    // ─── Overhauled 24-Hour Timeline Bar & Transport Controls ────────────────
    private UIElement BuildPlaybackTransportBar()
    {
        var bar = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 8, 0, 0)
        };

        var stack = new StackPanel();

        // 1. Timeline Header & Live Time Display
        var timeLabelRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        timeLabelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        timeLabelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal };
        titleStack.Children.Add(new TextBlock
        {
            Text = "⏱️ 24-HOUR NVR RECORDING TIMELINE (CLICK OR DRAG SCRUBBER TO JUMP)",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleStack.Children.Add(CctvBadge("🟢 CONTINUOUS 24H RECORDING SAVED", Color.FromRgb(5, 150, 105), Color.FromRgb(209, 250, 229)));
        Grid.SetColumn(titleStack, 0);
        timeLabelRow.Children.Add(titleStack);

        _lblPlaybackTimeDisplay = new TextBlock
        {
            Text = "09:00:00 / 24:00:00",
            FontSize = 12,
            FontFamily = new FontFamily("Consolas, Segoe UI"),
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_lblPlaybackTimeDisplay, 1);
        timeLabelRow.Children.Add(_lblPlaybackTimeDisplay);

        stack.Children.Add(timeLabelRow);

        // 2. Layered Visual Timeline Bar
        var timelineGrid = new Grid { Height = 28, Margin = new Thickness(0, 2, 0, 2) };

        // Layer 1: Background Track
        var bgTrack = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            CornerRadius = new CornerRadius(4),
            Height = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        timelineGrid.Children.Add(bgTrack);

        // Layer 2: Recorded Footage Presence Bar (Continuous Green Strip across 24h)
        var recordedBar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(5, 150, 105)), // Emerald green
            CornerRadius = new CornerRadius(3),
            Height = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 0)
        };
        timelineGrid.Children.Add(recordedBar);

        // Layer 3: Interactive Slider Scrubber
        _sliderPlaybackTimeline = new Slider
        {
            Minimum = 0,
            Maximum = 86400, // 24 hours in seconds
            Value = 32400,   // default 09:00:00
            TickFrequency = 3600,
            IsSnapToTickEnabled = false,
            Height = 28,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Opacity = 0.95
        };
        _sliderPlaybackTimeline.PreviewMouseDown += (s, e) => _isUserDraggingTimeline = true;
        _sliderPlaybackTimeline.PreviewMouseUp += (s, e) =>
        {
            _isUserDraggingTimeline = false;
            SeekPlaybackToSeconds((long)_sliderPlaybackTimeline.Value);
        };
        _sliderPlaybackTimeline.ValueChanged += (s, e) =>
        {
            TimeSpan ts = TimeSpan.FromSeconds(_sliderPlaybackTimeline.Value);
            _lblPlaybackTimeDisplay.Text = $"{ts:hh\\:mm\\:ss} / 24:00:00";
            UpdateExactTimestampDisplay((long)_sliderPlaybackTimeline.Value);
        };
        timelineGrid.Children.Add(_sliderPlaybackTimeline);

        stack.Children.Add(timelineGrid);

        // 3. Hour Ticks Legend (00:00 to 24:00)
        var ticksGrid = new UniformGrid { Rows = 1, Columns = 13, Margin = new Thickness(0, 0, 0, 8) };
        for (int h = 0; h <= 24; h += 2)
        {
            ticksGrid.Children.Add(new TextBlock
            {
                Text = $"{h:D2}:00",
                FontSize = 9.5,
                Foreground = TextSubtle,
                HorizontalAlignment = (h == 0) ? HorizontalAlignment.Left : (h == 24 ? HorizontalAlignment.Right : HorizontalAlignment.Center)
            });
        }
        stack.Children.Add(ticksGrid);

        // 4. Quick-Jump Shift Presets Row
        var shiftRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        shiftRow.Children.Add(new TextBlock { Text = "Quick Shift Jump: ", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        shiftRow.Children.Add(CreateTimePresetButton("🌅 06:00 Morning", 6));
        shiftRow.Children.Add(CreateTimePresetButton("☀️ 09:00 Shift 1", 9));
        shiftRow.Children.Add(CreateTimePresetButton("🕛 12:00 Lunch", 12));
        shiftRow.Children.Add(CreateTimePresetButton("☕ 15:00 Shift 2", 15));
        shiftRow.Children.Add(CreateTimePresetButton("🌙 18:00 Dispatch", 18));
        shiftRow.Children.Add(CreateTimePresetButton("🌌 21:00 Night Shift", 21));
        shiftRow.Children.Add(CreateTimePresetButton("🌑 00:00 Midnight", 0));
        stack.Children.Add(shiftRow);

        // 5. Transport Controls Row (Prev/Next Cam, Seek, Play/Pause, Speeds, Snap)
        var transportWrap = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var playButtonsStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 14, 2) };

        // Previous Camera Button in Transport Bar
        var btnTransPrevCam = CreateTransportButton("|◀ Prev Cam", SelectPreviousCameraPlayback);
        btnTransPrevCam.Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
        btnTransPrevCam.FontWeight = FontWeights.Bold;
        btnTransPrevCam.ToolTip = "Switch to previous camera channel (|◀)";
        playButtonsStack.Children.Add(btnTransPrevCam);

        var btnBack5m = CreateTransportButton("⏪ -5m", () => JumpPlaybackSeconds(-300));
        btnBack5m.ToolTip = "Rewind 5 minutes";
        playButtonsStack.Children.Add(btnBack5m);

        var btnBack1m = CreateTransportButton("⏪ -1m", () => JumpPlaybackSeconds(-60));
        btnBack1m.ToolTip = "Rewind 1 minute";
        playButtonsStack.Children.Add(btnBack1m);

        var btnBack30 = CreateTransportButton("⏪ -30s", () => JumpPlaybackSeconds(-30));
        playButtonsStack.Children.Add(btnBack30);

        var btnBack10 = CreateTransportButton("⏪ -10s", () => JumpPlaybackSeconds(-10));
        playButtonsStack.Children.Add(btnBack10);

        _btnPlaybackPlay = CreateTransportButton("▶ Play", ResumePlayback);
        playButtonsStack.Children.Add(_btnPlaybackPlay);

        _btnPlaybackPause = CreateTransportButton("⏸ Pause", PausePlayback);
        playButtonsStack.Children.Add(_btnPlaybackPause);

        var btnStop = CreateTransportButton("⏹ Stop", StopPlayback);
        playButtonsStack.Children.Add(btnStop);

        var btnFwd10 = CreateTransportButton("⏩ +10s", () => JumpPlaybackSeconds(10));
        playButtonsStack.Children.Add(btnFwd10);

        var btnFwd30 = CreateTransportButton("⏩ +30s", () => JumpPlaybackSeconds(30));
        playButtonsStack.Children.Add(btnFwd30);

        var btnFwd1m = CreateTransportButton("⏩ +1m", () => JumpPlaybackSeconds(60));
        btnFwd1m.ToolTip = "Fast-forward 1 minute";
        playButtonsStack.Children.Add(btnFwd1m);

        var btnFwd5m = CreateTransportButton("⏩ +5m", () => JumpPlaybackSeconds(300));
        btnFwd5m.ToolTip = "Fast-forward 5 minutes";
        playButtonsStack.Children.Add(btnFwd5m);

        // Next Camera Button in Transport Bar
        var btnTransNextCam = CreateTransportButton("Next Cam ▶|", SelectNextCameraPlayback);
        btnTransNextCam.Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
        btnTransNextCam.FontWeight = FontWeights.Bold;
        btnTransNextCam.ToolTip = "Switch to next camera channel (▶|)";
        playButtonsStack.Children.Add(btnTransNextCam);

        transportWrap.Children.Add(playButtonsStack);

        // Speed Fast-Forward buttons with active highlight
        var speedStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 14, 2) };
        speedStack.Children.Add(new TextBlock { Text = "Speed: ", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = TextSubtle, Margin = new Thickness(0, 0, 4, 0) });
        _playbackSpeedButtons.Clear();
        speedStack.Children.Add(RegisterSpeedButton("0.5x", 0.5f));
        speedStack.Children.Add(RegisterSpeedButton("1.0x", 1.0f));
        speedStack.Children.Add(RegisterSpeedButton("2.0x", 2.0f));
        speedStack.Children.Add(RegisterSpeedButton("4.0x", 4.0f));
        speedStack.Children.Add(RegisterSpeedButton("8.0x", 8.0f));
        speedStack.Children.Add(RegisterSpeedButton("16x", 16.0f));
        transportWrap.Children.Add(speedStack);

        // Right tools: Snap Frame & Copy URL & Fullscreen
        var rightTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };

        var btnCaptureClip = CreateTransportButton("🎬 Capture 1-Min Clip", CaptureOneMinutePlaybackClip);
        btnCaptureClip.Background = new SolidColorBrush(Color.FromRgb(16, 149, 193)); // Vibrant Cyan / Blue
        btnCaptureClip.Foreground = Brushes.White;
        btnCaptureClip.FontWeight = FontWeights.Bold;
        btnCaptureClip.ToolTip = "Capture a high-definition 1-minute evidence video clip (.mp4) starting from the current playback timeline position";
        rightTools.Children.Add(btnCaptureClip);

        var btnSnapFrame = CreateTransportButton("📸 Snap Evidence Frame", CapturePlaybackSnapshot);
        btnSnapFrame.Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
        btnSnapFrame.Foreground = SvllBlue;
        btnSnapFrame.FontWeight = FontWeights.Bold;
        rightTools.Children.Add(btnSnapFrame);

        var btnCopyUrl = CreateTransportButton("📋 Copy RTSP Link", CopyPlaybackUrlToClipboard);
        rightTools.Children.Add(btnCopyUrl);

        _btnTransportFullscreen = CreateTransportButton("⛶ Fullscreen", () => TogglePlaybackFullscreen());
        _btnTransportFullscreen.Background = SvllBlue;
        _btnTransportFullscreen.Foreground = Brushes.White;
        _btnTransportFullscreen.FontWeight = FontWeights.Bold;
        _btnTransportFullscreen.ToolTip = "Enter immersive full-screen camera playback view (Press Esc to exit)";
        rightTools.Children.Add(_btnTransportFullscreen);

        transportWrap.Children.Add(rightTools);

        stack.Children.Add(transportWrap);

        bar.Child = stack;
        return bar;
    }

    private Button CreateTimePresetButton(string label, int hour)
    {
        var btn = new Button
        {
            Content = label,
            Height = 24,
            FontSize = 10,
            Padding = new Thickness(8, 0, 8, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = $"Jump timeline to {hour:D2}:00:00"
        };
        btn.Click += (s, e) =>
        {
            long seconds = hour * 3600;
            _sliderPlaybackTimeline.Value = seconds;
            SeekPlaybackToSeconds(seconds);
        };
        return btn;
    }

    private Button CreateTransportButton(string label, Action action)
    {
        var btn = new Button
        {
            Content = label,
            Height = 28,
            FontSize = 11,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => action();
        return btn;
    }

    private Button RegisterSpeedButton(string label, float rate)
    {
        var btn = new Button
        {
            Content = label,
            Height = 26,
            FontSize = 10.5,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(0, 0, 3, 0),
            Background = (Math.Abs(_currentPlaybackRate - rate) < 0.01f) ? SvllBlue : CctvSurfaceBrush,
            Foreground = (Math.Abs(_currentPlaybackRate - rate) < 0.01f) ? Brushes.White : TextDark,
            FontWeight = (Math.Abs(_currentPlaybackRate - rate) < 0.01f) ? FontWeights.Bold : FontWeights.Normal,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => SetPlaybackSpeed(rate);
        _playbackSpeedButtons[rate] = btn;
        return btn;
    }

    private void SetPlaybackSpeed(float rate)
    {
        _currentPlaybackRate = rate;

        foreach (var kvp in _playbackSpeedButtons)
        {
            bool isSel = Math.Abs(kvp.Key - rate) < 0.01f;
            kvp.Value.Background = isSel ? SvllBlue : CctvSurfaceBrush;
            kvp.Value.Foreground = isSel ? Brushes.White : TextDark;
            kvp.Value.FontWeight = isSel ? FontWeights.Bold : FontWeights.Normal;
        }

        if (_playbackMediaPlayer != null)
        {
            _playbackMediaPlayer.SetRate(rate);
        }

        _lblPlaybackStatus.Text = $"⚡ Fast-Forwarding: {rate}x Speed";

        // Restart RTSP stream with the new speed scale parameter from current timeline position
        long curSec = (long)_sliderPlaybackTimeline.Value;
        SeekPlaybackToSeconds(curSec);
    }

    private static TextBlock CreateFieldHeader(string text)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 3)
        };
    }

    private void PopulatePlaybackNvrDropdown()
    {
        if (_cmbPlaybackNvr == null) return;
        _cmbPlaybackNvr.Items.Clear();

        var devices = NvrDeviceStorage.Instance.GetDevices();
        foreach (var d in devices)
        {
            string label = string.IsNullOrWhiteSpace(d.SubLocation)
                ? $"[{d.Location}] {d.Name} ({d.CleanHost})"
                : $"[{d.Location}] {d.Name} — {d.SubLocation} ({d.CleanHost})";
            _cmbPlaybackNvr.Items.Add(label);
        }
        if (_cmbPlaybackNvr.Items.Count > 0)
        {
            _cmbPlaybackNvr.SelectedIndex = 0;
            PopulatePlaybackCameraDropdown();
            UpdateDateChipsHighlight();
        }
    }

    private void PopulatePlaybackCameraDropdown()
    {
        if (_cmbPlaybackCamera == null) return;
        _cmbPlaybackCamera.Items.Clear();

        var devices = NvrDeviceStorage.Instance.GetDevices();
        int idx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (idx >= 0 && idx < devices.Count)
        {
            var dev = devices[idx];
            for (int i = 1; i <= dev.ChannelCount; i++)
            {
                _cmbPlaybackCamera.Items.Add($"Ch {i:D2}: {dev.GetChannelName(i)}");
            }
            if (_cmbPlaybackCamera.Items.Count > 0)
            {
                _cmbPlaybackCamera.SelectedIndex = 0;
            }
        }

        UpdatePlaybackCamOverlayTitle();
    }

    private void LaunchPlaybackForCamera(NvrDevice device, int channel)
    {
        SwitchCctvMode("PLAYBACK");

        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = devices.ToList().FindIndex(d => d.Id == device.Id);
        if (devIdx >= 0 && _cmbPlaybackNvr != null)
        {
            _cmbPlaybackNvr.SelectedIndex = devIdx;
            if (_cmbPlaybackCamera != null && channel - 1 < _cmbPlaybackCamera.Items.Count)
            {
                _cmbPlaybackCamera.SelectedIndex = channel - 1;
            }
        }

        // 1-Click Action: Start playback of recent footage (past 1 hour) immediately
        DateTime now = DateTime.Now;
        _dpPlaybackDate.SelectedDate = now.Date;
        TimeSpan start = now.TimeOfDay.Subtract(TimeSpan.FromHours(1));
        if (start < TimeSpan.Zero) start = TimeSpan.Zero;
        TimeSpan end = now.TimeOfDay;

        _txtPlaybackStartTime.Text = start.ToString(@"hh\:mm\:ss");
        _txtPlaybackEndTime.Text = end.ToString(@"hh\:mm\:ss");
        _playbackBaseSeconds = (long)start.TotalSeconds;

        StartNvrPlaybackFromForm();
    }

    private void StartNvrPlaybackFromForm()
    {
        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (devIdx < 0 || devIdx >= devices.Count)
        {
            MessageBox.Show("Please select an NVR device for playback.", "NVR Playback", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var device = devices[devIdx];
        int channel = (_cmbPlaybackCamera?.SelectedIndex ?? 0) + 1;
        var date = _dpPlaybackDate.SelectedDate ?? DateTime.Today;

        if (!TimeSpan.TryParse(_txtPlaybackStartTime.Text.Trim(), out var startTs))
            startTs = new TimeSpan(9, 0, 0);

        if (!TimeSpan.TryParse(_txtPlaybackEndTime.Text.Trim(), out var endTs))
            endTs = new TimeSpan(18, 0, 0);

        _playbackBaseSeconds = (long)startTs.TotalSeconds;

        var startDateTime = date.Date.Add(startTs);
        var endDateTime = date.Date.Add(endTs);

        string playbackUrl = NvrStreamHelper.BuildRtspPlaybackUrl(device, channel, startDateTime, endDateTime, _currentPlaybackRate);

        PlayStreamInStudio(playbackUrl, $"{device.Name} (Ch {channel:D2} - {date:yyyy-MM-dd} {startTs:hh\\:mm} to {endTs:hh\\:mm})");

        _sliderPlaybackTimeline.Value = _playbackBaseSeconds;
        UpdatePlaybackCamOverlayTitle();
        UpdateExactTimestampDisplay(_playbackBaseSeconds);
    }

    private async void PlayStreamInStudio(string streamUrl, string descriptor)
    {
        if (_globalLibVLC == null)
        {
            if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "Initializing hardware video decoder engine...";
            await EnsureLibVlcInitializedAsync();
        }
        if (_globalLibVLC != null && _playbackMediaPlayer == null && _playbackVideoHost != null)
        {
            try
            {
                var newPlayer = new MediaPlayer(_globalLibVLC);
                var newView = new VideoView
                {
                    MediaPlayer = newPlayer,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                newView.Loaded += (s, e) =>
                {
                    try { newView.MediaPlayer = newPlayer; } catch { }
                };
                _playbackMediaPlayer = newPlayer;
                _playbackVideoView = newView;
                if (_playbackVideoHost.Children.Count > 0 && _playbackVideoHost.Children[0] is Grid surfaceHost)
                {
                    surfaceHost.Children.Insert(0, newView);
                }
            }
            catch { }
        }
        if (_globalLibVLC == null || _playbackMediaPlayer == null)
        {
            if (_fallbackPlaybackMediaElement != null && (streamUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) || streamUrl.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || streamUrl.EndsWith(".avi", StringComparison.OrdinalIgnoreCase) || streamUrl.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    _fallbackPlaybackMediaElement.Visibility = Visibility.Visible;
                    _fallbackPlaybackMediaElement.Source = new Uri(streamUrl);
                    _fallbackPlaybackMediaElement.Play();
                    _lblPlaybackStatus.Text = $"▶ PLAYING (Native Engine): {descriptor}";
                    return;
                }
                catch (Exception ex)
                {
                    _lblPlaybackStatus.Text = $"Playback failed: {ex.Message}";
                    return;
                }
            }

            MessageBox.Show("Surveillance video playback engine is initializing or not available.\nEnsure the complete application setup package was installed.", "Playback Engine Notice", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            if (_fallbackPlaybackMediaElement != null)
            {
                _fallbackPlaybackMediaElement.Stop();
                _fallbackPlaybackMediaElement.Visibility = Visibility.Collapsed;
            }

            try { if (_playbackMediaPlayer.NativeReference != IntPtr.Zero) _playbackMediaPlayer.Stop(); } catch { }

            var localVideoView = _playbackVideoView;
            var localMediaPlayer = _playbackMediaPlayer;
            if (localVideoView != null && localMediaPlayer != null)
            {
                try
                {
                    localVideoView.ApplyTemplate();
                    localVideoView.UpdateLayout();
                    localVideoView.MediaPlayer = localMediaPlayer;
                }
                catch { }
            }

            if (localVideoView == null ||
                localMediaPlayer == null ||
                !localVideoView.IsLoaded ||
                !localVideoView.IsVisible ||
                PresentationSource.FromVisual(localVideoView) == null ||
                localMediaPlayer.Hwnd == IntPtr.Zero)
            {
                _lblPlaybackStatus.Text = "Playback surface not ready — open Playback view first.";
                return;
            }

            _lblPlaybackStatus.Text = $"Connecting to playback stream: {descriptor}...";
            using var media = new Media(_globalLibVLC, streamUrl, FromType.FromLocation);
            media.AddOption(":rtsp-tcp");
            media.AddOption(":network-caching=300");
            media.AddOption(":live-caching=300");
            media.AddOption(":drop-late-frames");
            media.AddOption(":skip-frames");
            media.AddOption(":avcodec-hw=any");
            media.AddOption(":avcodec-fast");
            media.AddOption(":no-video-title-show");
            media.AddOption(":embedded-video");

            _playbackMediaPlayer.EncounteredError -= OnPlaybackStudioError;
            _playbackMediaPlayer.EncounteredError += OnPlaybackStudioError;
            _playbackMediaPlayer.Playing -= OnPlaybackStudioPlaying;
            _playbackMediaPlayer.Playing += OnPlaybackStudioPlaying;

            _playbackMediaPlayer.Play(media);
            _playbackMediaPlayer.SetRate(_currentPlaybackRate);
            _playbackTimelineTimer?.Start();

            Log($"[CCTV] Started NVR playback: {streamUrl}");
        }
        catch (Exception ex)
        {
            if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = $"Playback failed: {ex.Message}";
        }
    }

    private void OnPlaybackStudioPlaying(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "▶ PLAYING (NVR Timeline Stream)";
            _playbackTimelineTimer?.Start();
        });
    }

    private void OnPlaybackStudioError(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "⚠️ Stream Offline / Connection to NVR timed out. Check network or date range.";
            _playbackTimelineTimer?.Stop();
        });
    }

    private void ResumePlayback()
    {
        try
        {
            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero)
            {
                _playbackMediaPlayer.Play();
                if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "▶ PLAYING";
                _playbackTimelineTimer?.Start();
            }
            else if (_fallbackPlaybackMediaElement != null)
            {
                _fallbackPlaybackMediaElement.Play();
                if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "▶ PLAYING (Native)";
                _playbackTimelineTimer?.Start();
            }
        }
        catch { }
    }

    private void PausePlayback()
    {
        try
        {
            _playbackTimelineTimer?.Stop();
            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero)
            {
                _playbackMediaPlayer.Pause();
                if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "⏸ PAUSED";
            }
            else if (_fallbackPlaybackMediaElement != null)
            {
                _fallbackPlaybackMediaElement.Pause();
                if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "⏸ PAUSED";
            }
        }
        catch { }
    }

    private void StopPlayback()
    {
        try
        {
            _playbackTimelineTimer?.Stop();
            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero)
            {
                _playbackMediaPlayer.Stop();
                if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "⏹ STOPPED";
            }
            else if (_fallbackPlaybackMediaElement != null)
            {
                _fallbackPlaybackMediaElement.Stop();
                if (_lblPlaybackStatus != null) _lblPlaybackStatus.Text = "⏹ STOPPED";
            }
        }
        catch { }
    }

    private void JumpPlaybackSeconds(int deltaSeconds)
    {
        long target = Math.Clamp((long)_sliderPlaybackTimeline.Value + deltaSeconds, 0, 86400);
        SeekPlaybackToSeconds(target);
    }

    // ─── Rock-Solid NVR Timeline Scrubbing (Working on Live RTSP streams) ─────
    private void SeekPlaybackToSeconds(long seconds)
    {
        _playbackBaseSeconds = seconds;
        _sliderPlaybackTimeline.Value = seconds;

        TimeSpan targetTs = TimeSpan.FromSeconds(seconds);
        _txtPlaybackStartTime.Text = targetTs.ToString(@"hh\:mm\:ss");
        _lblPlaybackTimeDisplay.Text = $"{targetTs:hh\\:mm\\:ss} / 24:00:00";
        UpdateExactTimestampDisplay(seconds);

        // If local video file is loaded, LibVLC standard seek works:
        try
        {
            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero && _playbackMediaPlayer.Length > 0)
            {
                float pos = (float)seconds / 86400f;
                _playbackMediaPlayer.Position = Math.Clamp(pos, 0.0f, 1.0f);
                return;
            }
        }
        catch { }

        // For NVR RTSP Playback: Restart the RTSP stream at the scrubbed target second!
        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (devIdx < 0 || devIdx >= devices.Count) return;

        var device = devices[devIdx];
        int channel = (_cmbPlaybackCamera?.SelectedIndex ?? 0) + 1;
        var date = _dpPlaybackDate.SelectedDate ?? DateTime.Today;

        var startDateTime = date.Date.Add(targetTs);
        var endDateTime = date.Date.AddDays(1); // Play until end of day

        string playbackUrl = NvrStreamHelper.BuildRtspPlaybackUrl(device, channel, startDateTime, endDateTime, _currentPlaybackRate);
        PlayStreamInStudio(playbackUrl, $"{device.Name} (Ch {channel:D2} - {date:yyyy-MM-dd} {targetTs:hh\\:mm\\:ss})");
    }

    private void OnPlaybackTimelineTick(object? sender, EventArgs e)
    {
        if (_cctvCurrentMode != "PLAYBACK" || _isUserDraggingTimeline) return;

        try
        {
            if (_playbackMediaPlayer != null && _playbackMediaPlayer.NativeReference != IntPtr.Zero && _playbackMediaPlayer.IsPlaying)
            {
                long elapsedMs = _playbackMediaPlayer.Time;
                if (elapsedMs >= 0)
                {
                    long currentSeconds = Math.Clamp(_playbackBaseSeconds + (long)(elapsedMs / 1000 * _currentPlaybackRate), 0, 86400);
                    _sliderPlaybackTimeline.Value = currentSeconds;
                    TimeSpan ts = TimeSpan.FromSeconds(currentSeconds);
                    _lblPlaybackTimeDisplay.Text = $"{ts:hh\\:mm\\:ss} / 24:00:00";
                    UpdateExactTimestampDisplay(currentSeconds);
                }
            }
        }
        catch { }
    }

    private void UpdateExactTimestampDisplay(long currentSeconds)
    {
        if (_lblPlaybackExactTimestamp == null) return;
        var date = _dpPlaybackDate?.SelectedDate ?? DateTime.Today;
        TimeSpan ts = TimeSpan.FromSeconds(currentSeconds);
        DateTime exact = date.Date.Add(ts);
        _lblPlaybackExactTimestamp.Text = $"⏱️ Camera Clock: {exact:yyyy-MM-dd HH:mm:ss}";
    }

    private void JumpToExactTime(TimeSpan time)
    {
        long seconds = Math.Clamp((long)time.TotalSeconds, 0, 86400);
        _sliderPlaybackTimeline.Value = seconds;
        SeekPlaybackToSeconds(seconds);
    }

    private void StartOneClickInstantPlay()
    {
        DateTime now = DateTime.Now;
        _dpPlaybackDate.SelectedDate = now.Date;
        TimeSpan start = now.TimeOfDay.Subtract(TimeSpan.FromHours(1));
        if (start < TimeSpan.Zero) start = TimeSpan.Zero;
        TimeSpan end = now.TimeOfDay;

        _txtPlaybackStartTime.Text = start.ToString(@"hh\:mm\:ss");
        _txtPlaybackEndTime.Text = end.ToString(@"hh\:mm\:ss");
        _playbackBaseSeconds = (long)start.TotalSeconds;
        _sliderPlaybackTimeline.Value = _playbackBaseSeconds;

        StartNvrPlaybackFromForm();
    }

    private void TogglePlaybackFullscreen(bool? forceState = null)
    {
        bool targetState = forceState ?? !_isPlaybackFullscreen;
        if (targetState == _isPlaybackFullscreen) return;

        _isPlaybackFullscreen = targetState;

        if (_isPlaybackFullscreen)
        {
            _savedWindowState = this.WindowState;
            _savedWindowStyle = this.WindowStyle;
            _savedResizeMode = this.ResizeMode;
            _savedNavVisibility = _navPanel?.Visibility ?? Visibility.Visible;

            if (_navPanel != null) _navPanel.Visibility = Visibility.Collapsed;
            if (_cctvHeaderElement != null) _cctvHeaderElement.Visibility = Visibility.Collapsed;
            if (_playbackFilterBar != null) _playbackFilterBar.Visibility = Visibility.Collapsed;

            this.WindowStyle = WindowStyle.None;
            this.WindowState = WindowState.Maximized;

            if (_btnOsdFullscreen != null) _btnOsdFullscreen.Content = "✕ Exit Fullscreen";
            if (_btnTransportFullscreen != null) _btnTransportFullscreen.Content = "✕ Exit Fullscreen";
        }
        else
        {
            this.WindowStyle = _savedWindowStyle;
            this.WindowState = _savedWindowState;
            this.ResizeMode = _savedResizeMode;

            if (_navPanel != null) _navPanel.Visibility = _savedNavVisibility;
            if (_cctvHeaderElement != null) _cctvHeaderElement.Visibility = Visibility.Visible;
            if (_playbackFilterBar != null) _playbackFilterBar.Visibility = Visibility.Visible;

            if (_btnOsdFullscreen != null) _btnOsdFullscreen.Content = "⛶ Fullscreen";
            if (_btnTransportFullscreen != null) _btnTransportFullscreen.Content = "⛶ Fullscreen";
        }
    }

    private void OpenLocalVideoFile()
    {
        var ofd = new OpenFileDialog
        {
            Title = "Select Surveillance Recording Video File",
            Filter = "Surveillance Video Files (*.mp4;*.mkv;*.avi;*.dav;*.ts)|*.mp4;*.mkv;*.avi;*.dav;*.ts|All Files (*.*)|*.*"
        };
        if (ofd.ShowDialog() == true)
        {
            PlayStreamInStudio(ofd.FileName, Path.GetFileName(ofd.FileName));
        }
    }

    private void OpenNvrWebPlaybackPortal()
    {
        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (devIdx >= 0 && devIdx < devices.Count)
        {
            var dev = devices[devIdx];
            int ch = (_cmbPlaybackCamera?.SelectedIndex ?? 0) + 1;
            var date = _dpPlaybackDate.SelectedDate ?? DateTime.Today;
            string url = NvrStreamHelper.BuildWebPlaybackUrl(dev, ch, date);
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
        }
    }

    private void CapturePlaybackSnapshot()
    {
        try
        {
            string snapDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SVLL_CCTV_Snapshots");
            if (!Directory.Exists(snapDir)) Directory.CreateDirectory(snapDir);

            string fileName = $"SVLL_Playback_Evidence_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string filePath = Path.Combine(snapDir, fileName);

            if (_playbackMediaPlayer != null)
            {
                bool ok = _playbackMediaPlayer.TakeSnapshot(0, filePath, 0, 0);
                if (ok)
                {
                    SystemSounds.Asterisk.Play();
                    MessageBox.Show($"Evidence frame successfully captured!\nSaved to: {filePath}", "📸 Evidence Snapshot", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }
            MessageBox.Show("Snapshot could not be captured. Ensure video is actively playing.", "Capture Snapshot", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Snapshot error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CopyPlaybackUrlToClipboard()
    {
        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (devIdx >= 0 && devIdx < devices.Count)
        {
            var device = devices[devIdx];
            int channel = (_cmbPlaybackCamera?.SelectedIndex ?? 0) + 1;
            var date = _dpPlaybackDate.SelectedDate ?? DateTime.Today;
            TimeSpan.TryParse(_txtPlaybackStartTime.Text.Trim(), out var startTs);
            TimeSpan.TryParse(_txtPlaybackEndTime.Text.Trim(), out var endTs);

            string url = NvrStreamHelper.BuildRtspPlaybackUrl(device, channel, date.Add(startTs), date.Add(endTs), _currentPlaybackRate);
            try
            {
                Clipboard.SetText(url);
                MessageBox.Show($"RTSP Playback URL copied to clipboard:\n{url}", "RTSP Playback URL", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch { }
        }
    }

    private void CaptureOneMinutePlaybackClip()
    {
        var devices = NvrDeviceStorage.Instance.GetDevices();
        int devIdx = _cmbPlaybackNvr?.SelectedIndex ?? 0;
        if (devIdx < 0 || devIdx >= devices.Count)
        {
            MessageBox.Show("Please select an active NVR device for playback before capturing a clip.", "Capture Video Clip", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var device = devices[devIdx];
        int channel = (_cmbPlaybackCamera?.SelectedIndex ?? 0) + 1;
        var date = _dpPlaybackDate?.SelectedDate ?? DateTime.Today;

        long currentSeconds = (long)(_sliderPlaybackTimeline?.Value ?? 0);
        DateTime startTime = date.Date.AddSeconds(currentSeconds);

        ShowClipCaptureDialog(device, channel, startTime, 60);
    }

    private void ShowClipCaptureDialog(NvrDevice device, int channel, DateTime startTime, int initialDurationSeconds)
    {
        int durationSec = initialDurationSeconds > 0 ? initialDurationSeconds : 60;
        DateTime endTime = startTime.AddSeconds(durationSec);

        var dlg = new Window
        {
            Title = "🎬 CCTV Evidence Clip Capture Studio",
            Width = 560,
            Height = 440,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = TerminalBg,
            FontFamily = new FontFamily("Segoe UI")
        };

        var mainGrid = new Grid { Margin = new Thickness(20) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Details card
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Duration options
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Progress & status
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Action buttons

        // 1. Header
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        header.Children.Add(new TextBlock
        {
            Text = "🎬 Evidence Video Clip Extraction",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        });
        header.Children.Add(new TextBlock
        {
            Text = "Save a lossless, high-definition evidence clip directly from the NVR recording storage to your PC.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0)
        });
        Grid.SetRow(header, 0);
        mainGrid.Children.Add(header);

        // 2. Details Card
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var cardStack = new StackPanel();
        cardStack.Children.Add(new TextBlock
        {
            Text = $"📹 Camera: {device.Name} — Ch {channel:D2}: {device.GetChannelName(channel)}",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        var lblTimeRange = new TextBlock
        {
            Text = $"⏱️ Range: {startTime:yyyy-MM-dd HH:mm:ss}  →  {endTime:HH:mm:ss} ({durationSec} Seconds)",
            FontSize = 11.5,
            FontFamily = new FontFamily("Consolas, Segoe UI"),
            FontWeight = FontWeights.SemiBold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 4, 0, 0)
        };
        cardStack.Children.Add(lblTimeRange);

        string clipsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "SVLL_CCTV_Clips");
        cardStack.Children.Add(new TextBlock
        {
            Text = $"📁 Destination: {clipsFolder}",
            FontSize = 10,
            Foreground = TextSubtle,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 0)
        });
        card.Child = cardStack;
        Grid.SetRow(card, 1);
        mainGrid.Children.Add(card);

        // 3. Duration Selector Chips
        var durStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        durStack.Children.Add(new TextBlock
        {
            Text = "Clip Length: ",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });

        int[] durations = new[] { 30, 60, 120, 300 };
        string[] labels = new[] { "30s", "1 Min (Standard)", "2 Min", "5 Min" };
        var durButtons = new List<Button>();

        for (int i = 0; i < durations.Length; i++)
        {
            int d = durations[i];
            string lbl = labels[i];
            var btn = new Button
            {
                Content = lbl,
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 0),
                FontSize = 10.5,
                FontWeight = (d == durationSec) ? FontWeights.Bold : FontWeights.Normal,
                Background = (d == durationSec) ? SvllBlue : CctvSurfaceBrush,
                Foreground = (d == durationSec) ? Brushes.White : TextDark,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) =>
            {
                durationSec = d;
                endTime = startTime.AddSeconds(durationSec);
                lblTimeRange.Text = $"⏱️ Range: {startTime:yyyy-MM-dd HH:mm:ss}  →  {endTime:HH:mm:ss} ({durationSec} Seconds)";
                foreach (var b in durButtons)
                {
                    bool isCur = (string)b.Content == lbl;
                    b.FontWeight = isCur ? FontWeights.Bold : FontWeights.Normal;
                    b.Background = isCur ? SvllBlue : CctvSurfaceBrush;
                    b.Foreground = isCur ? Brushes.White : TextDark;
                }
            };
            durButtons.Add(btn);
            durStack.Children.Add(btn);
        }
        Grid.SetRow(durStack, 2);
        mainGrid.Children.Add(durStack);

        // 4. Progress, Status and Timer Area
        var statusCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var statusStack = new StackPanel();

        var lblStatus = new TextBlock
        {
            Text = "Ready to capture evidence clip. Click 'Start Capture' below to begin.",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        statusStack.Children.Add(lblStatus);

        var pbar = new ProgressBar
        {
            Height = 14,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Emerald
            Margin = new Thickness(0, 0, 0, 6)
        };
        statusStack.Children.Add(pbar);

        var timerRow = new Grid();
        timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var lblTimer = new TextBlock
        {
            Text = "Elapsed: 00:00 / 01:00",
            FontSize = 11,
            FontFamily = new FontFamily("Consolas, Segoe UI"),
            Foreground = TextSubtle
        };
        Grid.SetColumn(lblTimer, 0);
        timerRow.Children.Add(lblTimer);

        var lblFileSize = new TextBlock
        {
            Text = "Format: MP4 (Lossless RTSP Stream)",
            FontSize = 10.5,
            Foreground = TextSubtle
        };
        Grid.SetColumn(lblFileSize, 1);
        timerRow.Children.Add(lblFileSize);

        statusStack.Children.Add(timerRow);
        statusCard.Child = statusStack;
        Grid.SetRow(statusCard, 3);
        mainGrid.Children.Add(statusCard);

        // 5. Actions Row
        var actRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

        var btnStart = new Button
        {
            Content = "▶ Start Capture",
            Height = 32,
            Padding = new Thickness(18, 0, 18, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(22, 101, 52)), // Emerald
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        actRow.Children.Add(btnStart);

        var btnStopEarly = new Button
        {
            Content = "⏹ Stop & Save Now",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 8, 0)
        };
        actRow.Children.Add(btnStopEarly);

        var btnPlayClip = new Button
        {
            Content = "▶ Play Clip",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 8, 0)
        };
        actRow.Children.Add(btnPlayClip);

        var btnOpenFolder = new Button
        {
            Content = "📂 Open Folder",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 8, 0)
        };
        actRow.Children.Add(btnOpenFolder);

        var btnCancel = new Button
        {
            Content = "Close",
            Height = 32,
            Padding = new Thickness(16, 0, 16, 0),
            FontSize = 11.5,
            Background = CctvSurfaceBrush,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        actRow.Children.Add(btnCancel);

        Grid.SetRow(actRow, 4);
        mainGrid.Children.Add(actRow);

        dlg.Content = mainGrid;

        MediaPlayer? recordPlayer = null;
        DispatcherTimer? recTimer = null;
        DateTime recStartTime = DateTime.MinValue;
        string savedFilePath = "";
        bool isCapturing = false;

        void CleanupRecording(bool deleteIncomplete = false)
        {
            recTimer?.Stop();
            recTimer = null;
            if (recordPlayer != null)
            {
                try
                {
                    if (recordPlayer.NativeReference != IntPtr.Zero)
                    {
                        recordPlayer.Stop();
                    }
                    recordPlayer.Dispose();
                }
                catch { }
                recordPlayer = null;
            }
            if (deleteIncomplete && !string.IsNullOrEmpty(savedFilePath) && File.Exists(savedFilePath))
            {
                try { File.Delete(savedFilePath); } catch { }
            }
            isCapturing = false;
        }

        void FinishCapture(bool success)
        {
            CleanupRecording(false);

            if (success && File.Exists(savedFilePath))
            {
                try { SystemSounds.Asterisk.Play(); } catch { }

                double mb = 0;
                try
                {
                    var fi = new FileInfo(savedFilePath);
                    mb = fi.Length / (1024.0 * 1024.0);
                }
                catch { }

                pbar.Value = 100;
                lblStatus.Text = $"✅ 1-Minute Evidence Clip successfully captured!\nSaved to: {savedFilePath}\nTotal Size: {mb:0.0} MB";
                lblTimer.Text = $"Completed: {TimeSpan.FromSeconds(durationSec):mm\\:ss}";
                lblFileSize.Text = $"Size: {mb:0.0} MB";

                btnStopEarly.Visibility = Visibility.Collapsed;
                btnPlayClip.Visibility = Visibility.Visible;
                btnOpenFolder.Visibility = Visibility.Visible;
                btnCancel.Content = "Done";
            }
            else
            {
                lblStatus.Text = "Capture stopped or stream was empty. Please check NVR connection.";
                btnStopEarly.Visibility = Visibility.Collapsed;
                btnStart.Visibility = Visibility.Visible;
                btnCancel.Content = "Close";
            }
        }

        btnStart.Click += async (s, e) =>
        {
            var readyVlc = _globalLibVLC ?? await EnsureLibVlcInitializedAsync();
            if (readyVlc == null)
            {
                MessageBox.Show("VLC video engine is not initialized. Please ensure workstation was launched properly.", "Video Engine Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                if (!Directory.Exists(clipsFolder)) Directory.CreateDirectory(clipsFolder);
                string cleanDev = System.Text.RegularExpressions.Regex.Replace(device.Name, @"[^\w\-]", "_");
                string fileName = $"SVLL_Clip_{cleanDev}_Ch{channel:D2}_{startTime:yyyyMMdd_HHmmss}_{durationSec}s.mp4";
                savedFilePath = Path.Combine(clipsFolder, fileName);
                string vlcDst = savedFilePath.Replace('\\', '/');

                string clipUrl = NvrStreamHelper.BuildRtspPlaybackUrl(device, channel, startTime, endTime, 1.0f);

                // Disable duration buttons and start button
                foreach (var b in durButtons) b.IsEnabled = false;
                btnStart.Visibility = Visibility.Collapsed;
                btnStopEarly.Visibility = Visibility.Visible;
                btnCancel.Content = "Cancel";

                lblStatus.Text = $"Connecting to NVR stream buffer ({device.Host})...";
                pbar.IsIndeterminate = true;

                recordPlayer = new MediaPlayer(readyVlc);
                var media = new Media(readyVlc, clipUrl, FromType.FromLocation);
                media.AddOption(":rtsp-tcp");
                media.AddOption(":network-caching=1000");
                media.AddOption($":sout=#std{{access=file,mux=mp4,dst='{vlcDst}'}}");
                media.AddOption(":sout-keep");

                recStartTime = DateTime.Now;
                isCapturing = true;

                recordPlayer.Play(media);

                recTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                recTimer.Tick += (ts, te) =>
                {
                    if (!isCapturing) return;

                    double elapsedSec = (DateTime.Now - recStartTime).TotalSeconds;
                    pbar.IsIndeterminate = false;
                    double pct = Math.Clamp((elapsedSec / durationSec) * 100, 0, 100);
                    pbar.Value = pct;

                    TimeSpan curTs = TimeSpan.FromSeconds(elapsedSec);
                    TimeSpan totalTs = TimeSpan.FromSeconds(durationSec);
                    lblTimer.Text = $"Capturing: {curTs:mm\\:ss} / {totalTs:mm\\:ss} ({pct:0}%)";

                    lblStatus.Text = $"🔴 Recording stream from {device.Name} (Ch {channel:D2})...";

                    if (File.Exists(savedFilePath))
                    {
                        try
                        {
                            var fi = new FileInfo(savedFilePath);
                            double mb = fi.Length / (1024.0 * 1024.0);
                            lblFileSize.Text = $"Size: {mb:0.0} MB  •  MP4";
                        }
                        catch { }
                    }

                    // Check completion condition
                    bool isStreamEnded = false;
                    try
                    {
                        if (recordPlayer != null && recordPlayer.NativeReference != IntPtr.Zero)
                        {
                            var st = recordPlayer.State;
                            if (st == VLCState.Ended || st == VLCState.Stopped) isStreamEnded = true;
                        }
                    }
                    catch { }

                    if (elapsedSec >= durationSec || isStreamEnded)
                    {
                        FinishCapture(true);
                    }
                };
                recTimer.Start();
            }
            catch (Exception ex)
            {
                CleanupRecording(true);
                lblStatus.Text = $"Error starting capture: {ex.Message}";
                btnStart.Visibility = Visibility.Visible;
                btnStopEarly.Visibility = Visibility.Collapsed;
            }
        };

        btnStopEarly.Click += (s, e) =>
        {
            FinishCapture(true);
        };

        btnPlayClip.Click += (s, e) =>
        {
            if (!string.IsNullOrEmpty(savedFilePath) && File.Exists(savedFilePath))
            {
                try { Process.Start(new ProcessStartInfo { FileName = savedFilePath, UseShellExecute = true }); } catch { }
            }
        };

        btnOpenFolder.Click += (s, e) =>
        {
            if (!string.IsNullOrEmpty(savedFilePath) && File.Exists(savedFilePath))
            {
                try { Process.Start("explorer.exe", $"/select,\"{savedFilePath}\""); } catch { }
            }
            else if (Directory.Exists(clipsFolder))
            {
                try { Process.Start("explorer.exe", clipsFolder); } catch { }
            }
        };

        btnCancel.Click += (s, e) =>
        {
            if (isCapturing)
            {
                var res = MessageBox.Show("A video capture is currently in progress. Do you want to cancel and delete the incomplete clip?", "Cancel Capture", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (res == MessageBoxResult.Yes)
                {
                    CleanupRecording(true);
                    dlg.Close();
                }
            }
            else
            {
                CleanupRecording(false);
                dlg.Close();
            }
        };

        dlg.Closing += (s, e) =>
        {
            CleanupRecording(isCapturing);
        };

        dlg.ShowDialog();
    }

    // ─── 6. Action Handlers (Snapshots, RTSP, Web, Backup) ───────────────────
    private void CaptureSingleSnapshot(int slotIndex)
    {
        if (!_cctvSlots.TryGetValue(slotIndex, out var assigned))
        {
            MessageBox.Show("No camera feed active in this slot to capture.", "Capture Snapshot", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            string snapDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SVLL_CCTV_Snapshots");
            if (!Directory.Exists(snapDir)) Directory.CreateDirectory(snapDir);

            string safeNvr = string.Join("_", assigned.Device.Name.Split(Path.GetInvalidFileNameChars()));
            string fileName = $"SVLL_{safeNvr}_Ch{assigned.Channel:D2}_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";
            string filePath = Path.Combine(snapDir, fileName);

            // If smooth streaming player is active, take snapshot via LibVLC
            if (_cctvUseSmoothStreaming && _slotMediaPlayers.TryGetValue(slotIndex, out var mp))
            {
                bool ok = mp.TakeSnapshot(0, filePath, 0, 0);
                if (ok)
                {
                    SystemSounds.Asterisk.Play();
                    Log($"[CCTV] Snapshot captured via LibVLC: {filePath}");
                    if (MessageBox.Show($"Snapshot captured successfully!\nSaved to: {filePath}\n\nDo you want to open the snapshot image?",
                        "📸 Snapshot Saved", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo { FileName = filePath, UseShellExecute = true });
                    }
                    return;
                }
            }

            // Fallback: take from image source if available
            if (_cellUiCache.TryGetValue(slotIndex, out var ui) && ui.VideoImg.Source is BitmapSource bmp)
            {
                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
                    encoder.Frames.Add(BitmapFrame.Create(bmp));
                    encoder.Save(fileStream);
                }
                SystemSounds.Asterisk.Play();
                Log($"[CCTV] Snapshot captured: {filePath}");
                if (MessageBox.Show($"Snapshot captured successfully!\nSaved to: {filePath}\n\nDo you want to open the snapshot image?",
                    "📸 Snapshot Saved", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                {
                    Process.Start(new ProcessStartInfo { FileName = filePath, UseShellExecute = true });
                }
                return;
            }

            MessageBox.Show("No active video frame available to save.", "Capture Snapshot", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save snapshot: {ex.Message}", "Snapshot Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CaptureAllActiveSnapshots()
    {
        int count = 0;
        string snapDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SVLL_CCTV_Snapshots");
        if (!Directory.Exists(snapDir)) Directory.CreateDirectory(snapDir);

        foreach (var kvp in _cellUiCache)
        {
            int slotIdx = kvp.Key;
            string filePath = Path.Combine(snapDir, $"SVLL_CCTV_Multi_Slot{slotIdx + 1}_{DateTime.Now:yyyyMMdd_HHmmss}.jpg");

            if (_cctvUseSmoothStreaming && _slotMediaPlayers.TryGetValue(slotIdx, out var mp))
            {
                if (mp.TakeSnapshot(0, filePath, 0, 0)) count++;
            }
            else if (kvp.Value.VideoImg.Source is BitmapSource bmp)
            {
                try
                {
                    using var fileStream = new FileStream(filePath, FileMode.Create);
                    var encoder = new JpegBitmapEncoder { QualityLevel = 90 };
                    encoder.Frames.Add(BitmapFrame.Create(bmp));
                    encoder.Save(fileStream);
                    count++;
                }
                catch { }
            }
        }

        if (count > 0)
        {
            SystemSounds.Asterisk.Play();
            MessageBox.Show($"Successfully captured and saved {count} active camera frames into:\nPictures\\SVLL_CCTV_Snapshots",
                "📸 Multi-Snapshot Captured", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            MessageBox.Show("No active video frames to capture.", "Capture Snapshots", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void LaunchRtspStream(int slotIndex)
    {
        if (!_cctvSlots.TryGetValue(slotIndex, out var assigned))
        {
            MessageBox.Show("No camera feed active in this slot.", "Launch RTSP", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string rtspUrl = NvrStreamHelper.BuildRtspUrl(assigned.Device, assigned.Channel, StreamQuality.MainStream);
        bool launched = NvrStreamHelper.LaunchInVlc(rtspUrl, out string statusMsg);

        Log($"[CCTV] RTSP requested for {assigned.Device.Name} Ch {assigned.Channel}: {rtspUrl} (Launched: {launched})");
        MessageBox.Show(statusMsg, "RTSP Stream Player", MessageBoxButton.OK, launched ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void OpenNvrWebConsole(int slotIndex)
    {
        if (!_cctvSlots.TryGetValue(slotIndex, out var assigned))
        {
            MessageBox.Show("No camera assigned to this slot.", "NVR Web Portal", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string webUrl = NvrStreamHelper.BuildWebPortalUrl(assigned.Device);
        try { Process.Start(new ProcessStartInfo { FileName = webUrl, UseShellExecute = true }); } catch { }
    }

    private void ExportNvrList()
    {
        var sfd = new SaveFileDialog
        {
            Title = "Backup NVR / DVR Device Registry",
            Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
            FileName = $"SVLL_NVR_Backup_{DateTime.Now:yyyyMMdd}.json"
        };
        if (sfd.ShowDialog() == true)
        {
            try
            {
                NvrDeviceStorage.Instance.ExportDevices(sfd.FileName);
                MessageBox.Show($"NVR configuration and credentials successfully exported to:\n{sfd.FileName}",
                    "Export Successful", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ImportNvrList()
    {
        var ofd = new OpenFileDialog
        {
            Title = "Import NVR / DVR Device Registry",
            Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*"
        };
        if (ofd.ShowDialog() == true)
        {
            try
            {
                bool ok = NvrDeviceStorage.Instance.ImportDevices(ofd.FileName);
                if (ok)
                {
                    RefreshCctvTree();
                    RebuildCctvGrid();
                    PopulatePlaybackNvrDropdown();
                    MessageBox.Show("NVR devices successfully imported!", "Import Successful", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Invalid or empty NVR configuration file.", "Import Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Import failed: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private static Border CctvBadge(string text, Color fg, Color bg)
    {
        Color actualBg = bg;
        Color actualFg = fg;
        if (IsDarkMode)
        {
            actualBg = Color.FromArgb(70, fg.R, fg.G, fg.B);
            if (fg.B > 120 && fg.B > fg.R) actualFg = Color.FromRgb(147, 197, 253); // Radiant Sky Blue
            else if (fg.G > 120 && fg.G > fg.R) actualFg = Color.FromRgb(110, 231, 183); // Emerald
            else if (fg.R > 120 && fg.R > fg.B) actualFg = Color.FromRgb(252, 165, 165); // Red / Amber
            else actualFg = Color.FromRgb(241, 245, 249);
        }
        return new Border
        {
            Background = new SolidColorBrush(actualBg),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(6, 0, 0, 0),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(actualFg)
            }
        };
    }

    private static Button CctvHeaderButton(string label, Brush bg, Brush fg, Action action, string tooltip)
    {
        var btn = new Button
        {
            Content = label,
            Height = 32,
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = bg,
            Foreground = fg,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = tooltip,
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => action();
        return btn;
    }
}
