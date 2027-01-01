using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using ProjectWall.Core;
using ProjectWall.Core.Desktop;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;

namespace ProjectWall.UI;

public partial class MainWindow : Window
{
    private enum SortMode
    {
        NameAsc,
        NameDesc,
        DateNewest,
        SizeLargest,
        Type
    }

    private enum MediaTypeFilter
    {
        All,
        Images,
        Videos,
        Animated,
        Interactive,
        Dynamic,
        Web,
        LiveGroup,
        TurboGroup
    }

    public static readonly DependencyProperty GridColumnsProperty = DependencyProperty.Register(
        nameof(GridColumns),
        typeof(int),
        typeof(MainWindow),
        new PropertyMetadata(3));

    public int GridColumns
    {
        get => (int)GetValue(GridColumnsProperty);
        set => SetValue(GridColumnsProperty, value);
    }

    private readonly AppPaths _paths;
    private readonly LibraryStore _libraryStore;
    private readonly DynamicSceneStore _dynamicSceneStore;
    private readonly WebWallpaperStore _webWallpaperStore;
    private readonly HashSet<string> _selectedIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, BitmapImage?> _thumbCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _dashboardTimer;
    private CancellationTokenSource? _thumbLoadCts;
    private bool _skipInitialStoreReload = true;
    private AppSettings _settings;
    private string? _currentFolder;
    private string _searchQuery = string.Empty;
    private SortMode _sortMode = SortMode.NameAsc;
    private MediaTypeFilter _mediaFilter = MediaTypeFilter.All;
    private string _activeQuickCategory = "All";
    private string? _activeTagOrCollection;
    private bool _isListView;
    private bool _groupByType = true;
    private bool _isImporting;
    private bool _isStartingRenderer;
    private Task? _startRendererTask;
    private bool _suppressEffectSync;
    private bool _suppressDisplaySync;
    private string? _lastSelectedId;
    private int _selectedMonitorSlot;
    private List<LibraryCardView> _visibleCards = [];
    private LibraryCardView? _detailCard;
    private IntPtr _smallIconHandle;
    private IntPtr _bigIconHandle;
    private EventWaitHandle? _trayQuitEvent;
    private RegisteredWaitHandle? _trayQuitWaitHandle;
    private bool _closingFromTray;

    public MainWindow()
    {
        InitializeComponent();
        _paths = new AppPaths();
        _paths.EnsureDirectoriesExist();
        _libraryStore = new LibraryStore(_paths);
        _dynamicSceneStore = new DynamicSceneStore(_paths);
        _webWallpaperStore = new WebWallpaperStore(_paths);
        _settings = AppSettings.Load(_paths);

        MonitorModeCombo.ItemsSource = Enum.GetValues<MultiMonitorMode>();
        DisplayLayoutModeCombo.ItemsSource = new[]
        {
            "Wallpaper per display",
            "Stretch single wallpaper",
            "Clone single wallpaper",
            "Primary display only"
        };
        FitModeCombo.ItemsSource = Enum.GetValues<WallpaperFitMode>();
        FitModeCombo.SelectedItem = _settings.FitMode;
        DetailFitCombo.ItemsSource = Enum.GetValues<WallpaperFitMode>();
        DetailFitCombo.SelectedItem = _settings.FitMode;
        SlotFitModeCombo.ItemsSource = Enum.GetValues<WallpaperFitMode>();
        SlotFitModeCombo.SelectedItem = _settings.FitMode;

        InteractiveDifficultyCombo.ItemsSource = Enum.GetValues<GameDifficulty>();
        InteractiveDifficultyCombo.SelectedItem = _settings.InteractiveDifficulty;
        InteractiveStyleCombo.ItemsSource = new[]
        {
            "Neon Silk (Cyan / Violet)",
            "Molten Gold (Amber / Magma)",
            "Bioluminescent Tide (Emerald / Teal)",
            "Iridescent Chrome (Liquid Mercury)",
            "Plasma Velvet (Crimson / Rose)",
            "Frost Prism (Ice / Crystal)"
        };
        InteractiveStyleCombo.SelectedIndex = Math.Clamp(_settings.InteractiveStyleIndex, 0, 5);
        MediaFilterCombo.ItemsSource = new[] { "All media", "Images", "Videos", "Animated", "Interactive", "Dynamic", "Web (HTML5)", "Live", "Turbo" };
        MediaFilterCombo.SelectedIndex = 0;

        SortModeCombo.ItemsSource = new[]
        {
            "Name (A–Z)",
            "Name (Z–A)",
            "Date Added",
            "Size",
            "Type"
        };
        SortModeCombo.SelectedIndex = 0;

        GroupModeCombo.ItemsSource = new[]
        {
            "By Type (Default)",
            "None (Flat)"
        };
        GroupModeCombo.SelectedIndex = 0;

        var monCount = Math.Max(1, GetMonitorRects().Count);
        PopulateDisplayTargets(monCount);
        UpdateViewToggleButtons();
        UpdateModeButtons();
        BuildSmartTagsStrip();
        InitializeActivityAndToasts();
        BindSettingsToUi();

        _dashboardTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _dashboardTimer.Tick += async (_, _) => await RefreshSystemDashboardAsync();

        Loaded += (_, _) =>
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                RefreshLibraryList();
                UpdateLibraryGridColumns();
                RefreshDisplaysView();
            });
            _ = EnsureRendererRunningOnStartupAsync();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyWin32TaskbarIcons();
        AttachWindowNavigationHook(new WindowInteropHelper(this).Handle);
        AttachTrayQuitListener();
    }

    private void AttachTrayQuitListener()
    {
        try
        {
            _trayQuitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, IpcProtocol.GetUiShutdownEventName(), out var createdNew);
            if (createdNew)
                _trayQuitEvent.Reset();

            _trayQuitWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _trayQuitEvent,
                (_, timedOut) =>
                {
                    if (timedOut)
                        return;

                    Dispatcher.BeginInvoke(() =>
                    {
                        _closingFromTray = true;
                        Application.Current.Shutdown();
                    });
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: true);
        }
        catch
        {
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        try { _trayQuitWaitHandle?.Unregister(null); } catch { }
        _trayQuitWaitHandle = null;
        try { _trayQuitEvent?.Dispose(); } catch { }
        _trayQuitEvent = null;
        DetachWindowNavigationHook();
        StopDetailLivePreview(suspendWeb: false);
        DisposeDetailWebPreview();
        _thumbLoadCts?.Cancel();
        _thumbLoadCts?.Dispose();
        _thumbCache.Clear();
        if (_smallIconHandle != IntPtr.Zero)
        {
            DestroyIcon(_smallIconHandle);
            _smallIconHandle = IntPtr.Zero;
        }
        if (_bigIconHandle != IntPtr.Zero)
        {
            DestroyIcon(_bigIconHandle);
            _bigIconHandle = IntPtr.Zero;
        }
        base.OnClosed(e);
    }

    private void ApplyWin32TaskbarIcons()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/ProjectWall.ico"));
            if (res?.Stream is null)
                return;

            using var stream = res.Stream;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            var icoBytes = ms.ToArray();

            _smallIconHandle = CreateIconFromIcoData(icoBytes, 16);
            _bigIconHandle = CreateIconFromIcoData(icoBytes, 48);

            if (_smallIconHandle != IntPtr.Zero)
                SendMessage(hwnd, WmSetIcon, (IntPtr)IconSmall, _smallIconHandle);
            if (_bigIconHandle != IntPtr.Zero)
                SendMessage(hwnd, WmSetIcon, (IntPtr)IconBig, _bigIconHandle);
        }
        catch
        {
        }
    }

    private static IntPtr CreateIconFromIcoData(byte[] icoBytes, int targetSize)
    {
        if (icoBytes.Length < 6)
            return IntPtr.Zero;

        var count = BitConverter.ToUInt16(icoBytes, 4);
        var bestOffset = 0;
        var bestLen = 0;
        var bestDiff = int.MaxValue;

        for (var i = 0; i < count; i++)
        {
            var dirOffset = 6 + i * 16;
            if (dirOffset + 16 > icoBytes.Length)
                break;

            var w = icoBytes[dirOffset] == 0 ? 256 : icoBytes[dirOffset];
            var len = BitConverter.ToInt32(icoBytes, dirOffset + 8);
            var imgOffset = BitConverter.ToInt32(icoBytes, dirOffset + 12);
            if (imgOffset < 0 || len <= 0 || imgOffset + len > icoBytes.Length)
                continue;

            var diff = Math.Abs(w - targetSize);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestOffset = imgOffset;
                bestLen = len;
            }
        }

        if (bestLen <= 0)
            return IntPtr.Zero;

        var frameBytes = new byte[bestLen];
        Buffer.BlockCopy(icoBytes, bestOffset, frameBytes, 0, bestLen);
        return CreateIconFromResourceEx(frameBytes, (uint)frameBytes.Length, true, 0x00030000, targetSize, targetSize, 0);
    }

    private const int WmSetIcon = 0x0080;
    private const int IconSmall = 0;
    private const int IconBig = 1;

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref MonitorRect lprcMonitor, IntPtr dwData);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateIconFromResourceEx(
        byte[] presbits,
        uint dwResSize,
        [MarshalAs(UnmanagedType.Bool)] bool fIcon,
        uint dwVer,
        int cxDesired,
        int cyDesired,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static List<(int Width, int Height)> GetMonitorRects()
    {
        var list = new List<(int Width, int Height)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr _, IntPtr _, ref MonitorRect r, IntPtr _) =>
        {
            list.Add((Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top)));
            return true;
        }, IntPtr.Zero);
        if (list.Count == 0)
            list.Add((1920, 1080));
        return list;
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_closingFromTray)
            return;

        var latest = AppSettings.Load(_paths);
        if (!_settings.HasAskedClosePreference)
        {
            var choice = MessageBox.Show(
                this,
                "Would you like to keep ProjectWall running in the system tray when closing this window?\n\n" +
                "• Yes: Keep running in system tray (UI closes to 0 MB)\n" +
                "• No: Close ProjectWall completely\n" +
                "• Cancel: Stay open",
                "Close ProjectWall",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.Cancel)
            {
                e.Cancel = true;
                return;
            }

            latest.HasAskedClosePreference = true;
            latest.CloseToTrayOnExit = choice == MessageBoxResult.Yes;
            latest.LastModifiedUtc = DateTimeOffset.UtcNow;
            latest.Save(_paths);
            _settings = latest;
        }
        else if (latest.CloseToTrayOnExit != _settings.CloseToTrayOnExit)
        {
            latest.CloseToTrayOnExit = _settings.CloseToTrayOnExit;
            latest.LastModifiedUtc = DateTimeOffset.UtcNow;
            latest.Save(_paths);
            _settings = latest;
        }

        if (!_settings.CloseToTrayOnExit)
        {
            try
            {
                Task.Run(() => IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.Shutdown))).Wait(800);
                for (var i = 0; i < 10; i++)
                {
                    var procs = FindOwnRendererProcesses();
                    var alive = procs.Count > 0;
                    foreach (var p in procs) p.Dispose();
                    if (!alive) break;
                    Thread.Sleep(120);
                }
            }
            catch
            {
            }
        }
    }

    private void OnNavChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
            return;

        var newTab = GetActiveTabIndex();
        if (!_isRestoringNav && newTab != _lastTabIndex)
        {
            RecordNavigationPoint(_lastTabIndex);
            _lastTabIndex = newTab;
        }

        LibraryView.Visibility = NavLibrary.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DisplaysView.Visibility = NavDisplays.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CollectionsView.Visibility = NavCollections.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        if (NavDisplays.IsChecked == true)
            RefreshDisplaysView();

        if (NavCollections.IsChecked == true)
            _ = RefreshCollectionsDashboardAsync();

        if (NavSettings.IsChecked == true)
        {
            _dashboardTimer.Start();
            _ = RefreshSystemDashboardAsync();
        }
        else
        {
            _dashboardTimer.Stop();
        }
    }

    private void OnHeaderSettingsClick(object sender, RoutedEventArgs e) => NavSettings.IsChecked = true;

    private async void OnStatusPillClick(object sender, MouseButtonEventArgs e)
    {
        using var probeCts = new CancellationTokenSource(500);
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus), probeCts.Token);
        if (!resp.Ok)
            await StartRendererAndWaitAsync();
        else
            UpdateRendererStatusUi(resp);
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OnImportFilesClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            NavLibrary.IsChecked = true;
            CloseDetailView();
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.BrowserBack || (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt))
        {
            if (NavigateBack())
                e.Handled = true;
        }
        else if (e.Key == Key.BrowserForward || (e.Key == Key.Right && Keyboard.Modifiers == ModifierKeys.Alt))
        {
            if (NavigateForward())
                e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (DetailView.Visibility == Visibility.Visible)
            {
                NavigateDetailBackToLibrary();
                e.Handled = true;
            }
            else if (_selectedIds.Count > 0)
            {
                _selectedIds.Clear();
                RefreshLibraryList();
                e.Handled = true;
            }
            else if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = string.Empty;
                e.Handled = true;
            }
            else if (_currentFolder is not null)
            {
                RecordNavigationPoint();
                _currentFolder = null;
                RefreshLibraryList();
                e.Handled = true;
            }
        }
        else if (e.Key == Key.F5)
        {
            RefreshLibraryList();
            _ = RefreshStatusOnlyAsync();
            e.Handled = true;
        }
    }

    private async Task EnsureRendererRunningOnStartupAsync()
    {
        var ownProcs = FindOwnRendererProcesses();
        var hasOwn = ownProcs.Count > 0;
        foreach (var p in ownProcs) p.Dispose();

        if (!hasOwn)
        {
            await StopForeignRendererProcessesAsync();
            await StartRendererAndWaitAsync();
            await RefreshDisplayTargetsAsync();
            return;
        }

        using var probeCts = new CancellationTokenSource(500);
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus), probeCts.Token);
        if (!resp.Ok)
            await StartRendererAndWaitAsync();
        else
            UpdateRendererStatusUi(resp);

        await RefreshDisplayTargetsAsync();
    }

    private static async Task StopForeignRendererProcessesAsync()
    {
        var currentSession = Process.GetCurrentProcess().SessionId;
        var expectedExe = FindCompanionExe("ProjectWall.Renderer", "ProjectWall.Renderer.exe");
        var foreign = new List<Process>();

        foreach (var proc in Process.GetProcessesByName("ProjectWall.Renderer"))
        {
            if (proc.SessionId != currentSession)
            {
                proc.Dispose();
                continue;
            }

            var isOwn = false;
            if (expectedExe is not null)
            {
                try
                {
                    var actualPath = proc.MainModule?.FileName;
                    isOwn = !string.IsNullOrEmpty(actualPath) &&
                            string.Equals(Path.GetFullPath(actualPath), Path.GetFullPath(expectedExe), StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                }
            }

            if (isOwn)
                proc.Dispose();
            else
                foreign.Add(proc);
        }

        if (foreign.Count == 0)
            return;

        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.Shutdown));
        for (var i = 0; i < 16; i++)
        {
            if (foreign.All(p => p.HasExited))
                break;
            await Task.Delay(150);
        }

        foreach (var proc in foreign)
        {
            try
            {
                if (!proc.HasExited)
                    proc.Kill();
            }
            catch
            {
            }
            finally
            {
                proc.Dispose();
            }
        }
    }

    private async Task RefreshStatusOnlyAsync()
    {
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus));
        UpdateRendererStatusUi(resp);
    }

    private async Task RefreshDisplayTargetsAsync()
    {
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetMonitorCount));
        if (resp.Ok && int.TryParse(resp.Message, out var count) && count > 0)
            PopulateDisplayTargets(count);
    }

    private void PopulateDisplayTargets(int count)
    {
        var prevIndex = DisplayTargetCombo.SelectedIndex;
        var prevDetailIdx = DetailDisplayCombo.SelectedIndex;
        var items = new List<string> { "All displays" };
        for (var i = 1; i <= count; i++)
            items.Add($"Display {i}");

        DisplayTargetCombo.ItemsSource = items;
        DisplayTargetCombo.SelectedIndex = prevIndex >= 0 && prevIndex < items.Count ? prevIndex : 0;

        DetailDisplayCombo.ItemsSource = items;
        DetailDisplayCombo.SelectedIndex = prevDetailIdx >= 0 && prevDetailIdx < items.Count ? prevDetailIdx : DisplayTargetCombo.SelectedIndex;
    }

    private Task StartRendererAndWaitAsync()
    {
        if (_startRendererTask is { IsCompleted: false })
            return _startRendererTask;

        _startRendererTask = StartRendererCoreAsync();
        return _startRendererTask;
    }

    private async Task StartRendererCoreAsync()
    {
        var rendererExe = FindCompanionExe("ProjectWall.Renderer", "ProjectWall.Renderer.exe");
        if (rendererExe is null)
        {
            StatusSubtitle.Text = "Renderer missing";
            DashRendererStateBadge.Text = "Error";
            RecordStatusMessage("ProjectWall.Renderer.exe not found. Build both projects first.", ActivityTarget.Renderer);
            return;
        }

        _isStartingRenderer = true;
        StatusSubtitle.Text = "Starting...";
        StatusSubtitle.Foreground = (Brush)FindResource("WarningBrush");
        RendererDot.Fill = (Brush)FindResource("WarningBrush");
        DashRendererStateBadge.Text = "Starting";
        StartRendererBtn.IsEnabled = false;
        DashStartBtn.IsEnabled = false;

        var existingProcs = FindOwnRendererProcesses();
        var alreadyRunning = existingProcs.Count > 0;
        foreach (var p in existingProcs) p.Dispose();

        if (!alreadyRunning)
            Process.Start(new ProcessStartInfo { FileName = rendererExe, UseShellExecute = false });

        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                using var attemptCts = new CancellationTokenSource(250);
                var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus), attemptCts.Token);
                if (resp.Ok)
                {
                    UpdateRendererStatusUi(resp);
                    await RefreshDisplayTargetsAsync();
                    await RefreshSystemDashboardAsync();
                    return;
                }

                await Task.Delay(150);
            }

            UpdateRendererStatusUi(new IpcResponse(false, "Offline"));
        }
        finally
        {
            _isStartingRenderer = false;
            _startRendererTask = null;
        }
    }

    private static List<Process> FindOwnRendererProcesses()
    {
        var currentSession = Process.GetCurrentProcess().SessionId;
        var expectedExe = FindCompanionExe("ProjectWall.Renderer", "ProjectWall.Renderer.exe");
        var matches = new List<Process>();

        foreach (var proc in Process.GetProcessesByName("ProjectWall.Renderer"))
        {
            if (proc.SessionId != currentSession)
            {
                proc.Dispose();
                continue;
            }

            if (expectedExe is not null)
            {
                try
                {
                    var actualPath = proc.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(actualPath) &&
                        !string.Equals(Path.GetFullPath(actualPath), Path.GetFullPath(expectedExe), StringComparison.OrdinalIgnoreCase))
                    {
                        proc.Dispose();
                        continue;
                    }
                }
                catch
                {
                }
            }

            matches.Add(proc);
        }

        return matches;
    }

    private async void OnStopRendererClick(object sender, RoutedEventArgs e)
    {
        DashStopBtn.IsEnabled = false;
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.Shutdown));
        if (resp.Ok)
        {
            for (var i = 0; i < 12; i++)
            {
                var procs = FindOwnRendererProcesses();
                var alive = procs.Count > 0;
                foreach (var p in procs) p.Dispose();
                if (!alive) break;
                await Task.Delay(150);
            }
        }

        foreach (var proc in FindOwnRendererProcesses())
        {
            try { proc.Kill(); } catch { }
            finally { proc.Dispose(); }
        }

        await RefreshStatusOnlyAsync();
        await RefreshSystemDashboardAsync();
        RecordActivity("Renderer stopped", "Live wallpaper renderer shut down.", ActivitySeverity.Info, ActivityTarget.Renderer);
    }

    private void UpdateRendererStatusUi(IpcResponse resp)
    {
        if (resp.Ok)
        {
            var msg = resp.Message;
            if (string.Equals(msg, "Static", StringComparison.OrdinalIgnoreCase))
            {
                StatusSubtitle.Text = "Running (static)";
                StatusSubtitle.Foreground = (Brush)FindResource("SuccessBrush");
                RendererDot.Fill = (Brush)FindResource("SuccessBrush");
                PauseToggleBtn.Content = "Static";
                PauseToggleBtn.IsEnabled = false;
            }
            else if (string.Equals(msg, "Paused", StringComparison.OrdinalIgnoreCase))
            {
                StatusSubtitle.Text = "Paused";
                StatusSubtitle.Foreground = (Brush)FindResource("WarningBrush");
                RendererDot.Fill = (Brush)FindResource("WarningBrush");
                PauseToggleBtn.Content = "Resume";
                PauseToggleBtn.IsEnabled = true;
            }
            else if (string.Equals(msg, "SafeFallback", StringComparison.OrdinalIgnoreCase))
            {
                StatusSubtitle.Text = "Safe fallback";
                StatusSubtitle.Foreground = (Brush)FindResource("ErrorBrush");
                RendererDot.Fill = (Brush)FindResource("ErrorBrush");
                PauseToggleBtn.Content = "Pause";
                PauseToggleBtn.IsEnabled = false;
            }
            else
            {
                StatusSubtitle.Text = "Running";
                StatusSubtitle.Foreground = (Brush)FindResource("SuccessBrush");
                RendererDot.Fill = (Brush)FindResource("SuccessBrush");
                PauseToggleBtn.Content = "Pause";
                PauseToggleBtn.IsEnabled = true;
            }
            StartRendererBtn.IsEnabled = false;
        }
        else
        {
            var ownProcs = FindOwnRendererProcesses();
            var isRunning = ownProcs.Count > 0;
            foreach (var p in ownProcs) p.Dispose();

            StatusSubtitle.Text = _isStartingRenderer ? "Starting..." : isRunning ? "Unresponsive" : "Stopped";
            StatusSubtitle.Foreground = isRunning ? (Brush)FindResource("DangerTextBrush") : (Brush)FindResource("MutedTextBrush");
            RendererDot.Fill = isRunning
                ? (Brush)FindResource("DangerTextBrush")
                : (Brush)FindResource("MutedTextBrush");
            PauseToggleBtn.Content = "Pause";
            PauseToggleBtn.IsEnabled = false;
            StartRendererBtn.IsEnabled = !isRunning && !_isStartingRenderer;
        }
    }

    private void BuildSmartTagsStrip()
    {
        SmartTagsPanel.Children.Clear();
        var activeStyle = (Style)FindResource("PillFilterActiveButtonStyle");
        var normalStyle = (Style)FindResource("PillFilterButtonStyle");

        var allSmart = WallpaperMetadataHelper.SmartTags
            .Concat(_settings.CustomCollections)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var tag in allSmart)
        {
            var isSelected = string.Equals(_activeTagOrCollection, tag, StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Content = tag,
                Tag = tag,
                Style = isSelected ? activeStyle : normalStyle,
                Margin = new Thickness(0, 0, 6, 4),
                MinHeight = 26,
                Padding = new Thickness(10, 3, 10, 3),
                FontSize = 11.5
            };
            btn.Click += OnSmartTagClick;
            SmartTagsPanel.Children.Add(btn);
        }

        var addColBtn = new Button
        {
            Content = "+ Collection",
            Style = normalStyle,
            Margin = new Thickness(4, 0, 0, 4),
            MinHeight = 26,
            Padding = new Thickness(10, 3, 10, 3),
            FontSize = 11.5,
            ToolTip = "Create a new custom collection"
        };
        addColBtn.Click += (_, _) => CreateCustomCollectionFromPrompt(assignToCard: null);
        SmartTagsPanel.Children.Add(addColBtn);
    }

    private void OnQuickCategoryClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string cat)
            return;

        _activeQuickCategory = cat;
        _activeTagOrCollection = null;
        _mediaFilter = cat switch
        {
            "Interactive" => MediaTypeFilter.Interactive,
            "Static" => MediaTypeFilter.Images,
            "Video" => MediaTypeFilter.Videos,
            "Live" => MediaTypeFilter.LiveGroup,
            _ => MediaTypeFilter.All
        };

        UpdateModeButtons();
        BuildSmartTagsStrip();
        RefreshLibraryList();
    }

    private void OnSmartTagClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string tag)
            return;

        _activeTagOrCollection = string.Equals(_activeTagOrCollection, tag, StringComparison.OrdinalIgnoreCase)
            ? null
            : tag;
        if (_activeTagOrCollection is not null)
            _activeQuickCategory = "All";

        UpdateModeButtons();
        BuildSmartTagsStrip();
        RefreshLibraryList();
    }

    private bool MatchesCategoryAndTags(string itemId, string displayName, WallpaperKind kind, bool isVideo)
    {
        var meta = _settings.ItemMetadata.TryGetValue(itemId, out var m) ? m : null;
        var defaultTags = WallpaperMetadataHelper.GetDefaultTagsForItem(itemId, displayName, kind);

        if (string.Equals(_activeQuickCategory, "Favorites", StringComparison.OrdinalIgnoreCase))
        {
            if (meta?.IsFavorite != true)
                return false;
        }
        else if (string.Equals(_activeQuickCategory, "Gaming", StringComparison.OrdinalIgnoreCase))
        {
            var isGaming = (meta?.Tags.Contains("Gaming", StringComparer.OrdinalIgnoreCase) ?? false)
                || defaultTags.Contains("Gaming", StringComparer.OrdinalIgnoreCase);
            if (!isGaming)
                return false;
        }

        if (!string.IsNullOrWhiteSpace(_activeTagOrCollection))
        {
            var hasTag = (meta?.Tags.Contains(_activeTagOrCollection, StringComparer.OrdinalIgnoreCase) ?? false)
                || (meta?.Collections.Contains(_activeTagOrCollection, StringComparer.OrdinalIgnoreCase) ?? false)
                || defaultTags.Contains(_activeTagOrCollection, StringComparer.OrdinalIgnoreCase);
            if (!hasTag)
                return false;
        }

        return true;
    }

    private void RefreshLibraryList()
    {
        if (_skipInitialStoreReload)
        {
            _skipInitialStoreReload = false;
        }
        else
        {
            _libraryStore.Load();
            _dynamicSceneStore.Load();
            _webWallpaperStore.Load();
        }

        var borderBrush = (Brush)FindResource("BorderBrush");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var cardBrush = (Brush)FindResource("CardBrush");
        var selectedBrush = (Brush)FindResource("SelectedBgBrush");
        var successBrush = (Brush)FindResource("SuccessBrush");
        var warningBrush = (Brush)FindResource("WarningBrush");
        var errorBrush = (Brush)FindResource("ErrorBrush");
        var heartOutline = (ImageSource)FindResource("IconHeartOutline");
        var heartFilled = (ImageSource)FindResource("IconHeartFilled");
        var interactiveBadgeBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
        var liveBadgeBrush = new SolidColorBrush(Color.FromRgb(0x08, 0x91, 0xB2));
        var staticBadgeBrush = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
        var videoBadgeBrush = new SolidColorBrush(Color.FromRgb(0x93, 0x33, 0xEA));

        var query = _searchQuery.Trim();
        List<LibraryCardGroup> groups;
        List<LibraryCardView> cards;

        if (_currentFolder is not null)
        {
            BackToRootBtn.Visibility = Visibility.Visible;
            LibraryTitleText.Text = $"Media Library  ›  {_currentFolder}";

            var items = _libraryStore.Entries
                .Where(e => string.Equals(e.FolderName, _currentFolder, StringComparison.OrdinalIgnoreCase))
                .Where(MatchesFilter)
                .Where(e => MatchesCategoryAndTags(e.Id, e.DisplayName, e.IsVideo ? WallpaperKind.Video : e.Kind, e.IsVideo))
                .Where(e => string.IsNullOrEmpty(query) || e.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(e => CreateFileCard(e, borderBrush, accentBrush, cardBrush, selectedBrush, successBrush, warningBrush, errorBrush, heartOutline, heartFilled, liveBadgeBrush, staticBadgeBrush, videoBadgeBrush))
                .ToList();

            if (_groupByType)
            {
                var staticItems = SortCards(items.Where(c => !c.IsLive)).ToList();
                var liveItems = SortCards(items.Where(c => c.IsLive)).ToList();
                groups = BuildLibraryGroups([], [], staticItems, liveItems, interactiveBadgeBrush, staticBadgeBrush, liveBadgeBrush, accentBrush);
                cards = groups.SelectMany(g => g.Items).ToList();
            }
            else
            {
                cards = SortCards(items).ToList();
                groups = cards.Count > 0
                    ? [new LibraryCardGroup(string.Empty, string.Empty, accentBrush, Visibility.Collapsed, cards)]
                    : [];
            }
        }
        else
        {
            BackToRootBtn.Visibility = Visibility.Collapsed;
            LibraryTitleText.Text = !string.IsNullOrWhiteSpace(_activeTagOrCollection)
                ? _activeTagOrCollection
                : _activeQuickCategory == "All" ? "Media Library" : _activeQuickCategory;

            var showFolders = _mediaFilter == MediaTypeFilter.All
                && string.Equals(_activeQuickCategory, "All", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(_activeTagOrCollection);

            var folderCards = showFolders
                ? _libraryStore.Entries
                    .Where(e => !string.IsNullOrWhiteSpace(e.FolderName))
                    .GroupBy(e => e.FolderName!, StringComparer.OrdinalIgnoreCase)
                    .Where(g => string.IsNullOrEmpty(query) || g.Key.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(g =>
                    {
                        var totalSize = g.Sum(ResolveSizeBytes);
                        var latest = g.Max(x => x.ImportedAtUtc);
                        var isSelected = _selectedIds.Contains($"folder:{g.Key}");
                        return new LibraryCardView(
                            IsFolder: true,
                            IsInteractive: false,
                            IsDynamic: false,
                            IsLive: false,
                            Id: $"folder:{g.Key}",
                            DisplayName: g.Key,
                            StoredPath: string.Empty,
                            IsVideo: false,
                            FileSizeBytes: totalSize,
                            ImportedAtUtc: latest,
                            TypeAndResolution: $"Folder • {g.Count()} item(s)",
                            ResolutionAndAspect: $"{g.Count()} items",
                            TypeBadgeText: "FOLDER",
                            TypeBadgeBrush: interactiveBadgeBrush,
                            QualityBadgeText: string.Empty,
                            QualityBadgeVisibility: Visibility.Collapsed,
                            SizeText: FormatBytes(totalSize),
                            ValidationText: "Verified",
                            SizeAndValidation: $"{FormatBytes(totalSize)} • Verified",
                            ScanTooltip: "Imported folder collection",
                            Description: "Local imported wallpaper folder.",
                            PrimaryActionText: "Open",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Visible,
                            NonFolderVisibility: Visibility.Collapsed,
                            FolderCountText: $"{g.Count()} ITEMS",
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            ScanDotBrush: successBrush,
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            FavoriteIcon: heartOutline,
                            Thumbnail: null);
                    })
                : [];

            var interactiveCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Interactive or MediaTypeFilter.LiveGroup or MediaTypeFilter.TurboGroup)
                ? InteractivePresets.All
                    .Where(p => MatchesCategoryAndTags(p.Id, p.Name, WallpaperKind.Interactive, false))
                    .Where(p => string.IsNullOrEmpty(query) || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(p =>
                    {
                        var isSelected = _selectedIds.Contains(p.Id);
                        var isFav = _settings.ItemMetadata.TryGetValue(p.Id, out var m) && m.IsFavorite;
                        var previewPath = Path.Combine(_paths.ThumbnailsDir, $"interactive_{p.Id}_v8.png");
                        var thumb = LoadThumbnail(previewPath, false);
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: true,
                            IsDynamic: false,
                            IsLive: true,
                            Id: p.Id,
                            DisplayName: p.Name,
                            StoredPath: string.Empty,
                            IsVideo: false,
                            FileSizeBytes: 0,
                            ImportedAtUtc: DateTimeOffset.UtcNow,
                            TypeAndResolution: "Interactive • GPU / Web",
                            ResolutionAndAspect: "Interactive • 16:9",
                            TypeBadgeText: "INTERACTIVE",
                            TypeBadgeBrush: interactiveBadgeBrush,
                            QualityBadgeText: "LIVE",
                            QualityBadgeVisibility: Visibility.Collapsed,
                            SizeText: "Built-in",
                            ValidationText: "Interactive",
                            SizeAndValidation: "Built-in • Interactive",
                            ScanTooltip: p.Description,
                            Description: p.Description,
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            NonFolderVisibility: Visibility.Visible,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            ScanDotBrush: (Brush)FindResource("GoldBrush"),
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            FavoriteIcon: isFav ? heartFilled : heartOutline,
                            Thumbnail: thumb);
                    })
                : [];

            var dynamicCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Dynamic or MediaTypeFilter.LiveGroup or MediaTypeFilter.TurboGroup)
                ? _dynamicSceneStore.Recipes
                    .Where(r => _mediaFilter != MediaTypeFilter.TurboGroup || _settings.TurboMode || r.QualityProfile is RenderQualityProfile.Turbo or RenderQualityProfile.Low)
                    .Where(r => MatchesCategoryAndTags($"dyn:{r.Id}", r.Name, WallpaperKind.DynamicScene, false))
                    .Where(r => string.IsNullOrEmpty(query) || r.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(r =>
                    {
                        var cardId = $"dyn:{r.Id}";
                        var isSelected = _selectedIds.Contains(cardId);
                        var isFav = _settings.ItemMetadata.TryGetValue(cardId, out var m) && m.IsFavorite;
                        var thumb = File.Exists(r.SourceImagePath) ? LoadThumbnail(r.SourceImagePath, false) : null;
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: false,
                            IsDynamic: true,
                            IsLive: true,
                            Id: cardId,
                            DisplayName: r.Name,
                            StoredPath: r.SourceImagePath,
                            IsVideo: false,
                            FileSizeBytes: 0,
                            ImportedAtUtc: r.CreatedAtUtc,
                            TypeAndResolution: $"Dynamic • {r.PresetStyle}",
                            ResolutionAndAspect: $"Dynamic • {r.PresetStyle}",
                            TypeBadgeText: "LIVE",
                            TypeBadgeBrush: liveBadgeBrush,
                            QualityBadgeText: "2.5D",
                            QualityBadgeVisibility: Visibility.Visible,
                            SizeText: "Recipe",
                            ValidationText: "Dynamic",
                            SizeAndValidation: $"{r.PresetStyle} • Dynamic",
                            ScanTooltip: $"Dynamic scene based on {Path.GetFileName(r.SourceImagePath)}",
                            Description: $"2.5D parallax & shaders based on {Path.GetFileName(r.SourceImagePath)}.",
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            NonFolderVisibility: Visibility.Visible,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Visible,
                            ScanDotBrush: (Brush)FindResource("GoldBrush"),
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            FavoriteIcon: isFav ? heartFilled : heartOutline,
                            Thumbnail: thumb);
                    })
                : [];

            var webCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Interactive or MediaTypeFilter.Web or MediaTypeFilter.LiveGroup)
                ? _webWallpaperStore.Entries
                    .Where(w => MatchesCategoryAndTags($"web:{w.Id}", w.Name, WallpaperKind.Web, false))
                    .Where(w => string.IsNullOrEmpty(query) || w.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(w =>
                    {
                        var cardId = $"web:{w.Id}";
                        var isSelected = _selectedIds.Contains(cardId);
                        var isFav = _settings.ItemMetadata.TryGetValue(cardId, out var m) && m.IsFavorite;
                        var thumb = !string.IsNullOrWhiteSpace(w.PreviewImagePath) && File.Exists(w.PreviewImagePath)
                            ? LoadThumbnail(w.PreviewImagePath, false)
                            : null;
                        var scanLabel = w.ScanOutcome == AvScanOutcome.Clean ? "Clean" : "Unscanned";
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: false,
                            IsDynamic: false,
                            IsLive: true,
                            Id: cardId,
                            DisplayName: w.Name,
                            StoredPath: w.RootDir,
                            IsVideo: false,
                            FileSizeBytes: w.TotalSizeBytes,
                            ImportedAtUtc: w.ImportedAtUtc,
                            TypeAndResolution: $"HTML5 Web • {w.FileCount} files",
                            ResolutionAndAspect: $"HTML5 • {w.FileCount} files",
                            TypeBadgeText: "INTERACTIVE",
                            TypeBadgeBrush: interactiveBadgeBrush,
                            QualityBadgeText: "WEB",
                            QualityBadgeVisibility: Visibility.Visible,
                            SizeText: FormatBytes(w.TotalSizeBytes),
                            ValidationText: scanLabel,
                            SizeAndValidation: $"{FormatBytes(w.TotalSizeBytes)} • {scanLabel}",
                            ScanTooltip: w.ScanNote,
                            Description: w.ScanNote,
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: thumb is null ? "HTML5" : string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            NonFolderVisibility: Visibility.Visible,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            ScanDotBrush: w.ScanOutcome == AvScanOutcome.Clean ? successBrush : warningBrush,
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            FavoriteIcon: isFav ? heartFilled : heartOutline,
                            Thumbnail: thumb);
                    })
                : [];

            var builtInWebCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Interactive or MediaTypeFilter.Web or MediaTypeFilter.LiveGroup or MediaTypeFilter.TurboGroup)
                ? BuiltInWebPresets.All
                    .Where(p => MatchesCategoryAndTags($"web:{p.Id}", p.Name, WallpaperKind.Web, false))
                    .Where(p => string.IsNullOrEmpty(query) || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(p =>
                    {
                        var cardId = $"web:{p.Id}";
                        var isSelected = _selectedIds.Contains(cardId);
                        var isFav = _settings.ItemMetadata.TryGetValue(cardId, out var m) && m.IsFavorite;
                        var previewPath = Path.Combine(_paths.ThumbnailsDir, $"interactive_{p.Id}_v8.png");
                        var thumb = LoadThumbnail(previewPath, false);
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: false,
                            IsDynamic: false,
                            IsLive: true,
                            Id: cardId,
                            DisplayName: p.Name,
                            StoredPath: string.Empty,
                            IsVideo: false,
                            FileSizeBytes: 0,
                            ImportedAtUtc: DateTimeOffset.UtcNow,
                            TypeAndResolution: "Interactive • HTML5",
                            ResolutionAndAspect: "Interactive • 16:9",
                            TypeBadgeText: "INTERACTIVE",
                            TypeBadgeBrush: interactiveBadgeBrush,
                            QualityBadgeText: "WEB",
                            QualityBadgeVisibility: Visibility.Visible,
                            SizeText: "Built-in",
                            ValidationText: "Interactive",
                            SizeAndValidation: "Built-in • HTML5",
                            ScanTooltip: p.Description,
                            Description: p.Description,
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            NonFolderVisibility: Visibility.Visible,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            ScanDotBrush: (Brush)FindResource("GoldBrush"),
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            FavoriteIcon: isFav ? heartFilled : heartOutline,
                            Thumbnail: thumb);
                    })
                : [];

            var looseCards = _libraryStore.Entries
                .Where(e => string.IsNullOrWhiteSpace(e.FolderName))
                .Where(MatchesFilter)
                .Where(e => MatchesCategoryAndTags(e.Id, e.DisplayName, e.IsVideo ? WallpaperKind.Video : e.Kind, e.IsVideo))
                .Where(e => string.IsNullOrEmpty(query) || e.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(e => CreateFileCard(e, borderBrush, accentBrush, cardBrush, selectedBrush, successBrush, warningBrush, errorBrush, heartOutline, heartFilled, liveBadgeBrush, staticBadgeBrush, videoBadgeBrush))
                .ToList();

            if (_groupByType)
            {
                var sortedFolders = SortCards(folderCards).ToList();
                var allInteractive = SortCards(webCards.Concat(builtInWebCards).Concat(interactiveCards)).ToList();
                var allStatic = SortCards(looseCards.Where(c => !c.IsLive)).ToList();
                var allLive = SortCards(dynamicCards.Concat(looseCards.Where(c => c.IsLive))).ToList();

                groups = BuildLibraryGroups(sortedFolders, allInteractive, allStatic, allLive, interactiveBadgeBrush, staticBadgeBrush, liveBadgeBrush, accentBrush);
                cards = groups.SelectMany(g => g.Items).ToList();
            }
            else
            {
                cards = SortCards(folderCards).Concat(dynamicCards).Concat(webCards).Concat(builtInWebCards).Concat(interactiveCards).Concat(SortCards(looseCards)).ToList();
                groups = cards.Count > 0
                    ? [new LibraryCardGroup(string.Empty, string.Empty, accentBrush, Visibility.Collapsed, cards)]
                    : [];
            }
        }

        _visibleCards = cards;
        LibraryGridControl.ItemsSource = _isListView ? null : groups;
        LibraryListControl.ItemsSource = _isListView ? groups : null;
        LibraryGridControl.Visibility = _isListView ? Visibility.Collapsed : Visibility.Visible;
        LibraryListControl.Visibility = _isListView ? Visibility.Visible : Visibility.Collapsed;

        LibraryCountText.Text = $"{cards.Count} item(s)";
        UpdateEmptyState(cards.Count == 0, query);
        UpdateSelectionBar();
        if (_detailCard is not null && DetailView.Visibility == Visibility.Visible)
        {
            var refreshed = cards.FirstOrDefault(c => string.Equals(c.Id, _detailCard.Id, StringComparison.OrdinalIgnoreCase));
            if (refreshed is not null)
                ShowDetailView(refreshed, preservePlayback: true);
            else
                CloseDetailView();
        }
        QueueMissingThumbnails(cards);
    }

    private void OnLibraryScrollViewerSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateLibraryGridColumns(e.NewSize.Width);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateLibraryGridColumns());
    }

    private void UpdateLibraryGridColumns(double? knownWidth = null)
    {
        var rawWidth = knownWidth ?? (LibraryScrollViewer.ViewportWidth > 0
            ? LibraryScrollViewer.ViewportWidth
            : LibraryScrollViewer.ActualWidth);
        if (rawWidth <= 0)
            return;

        var scrollbarReserve = knownWidth.HasValue && LibraryScrollViewer.ComputedVerticalScrollBarVisibility == Visibility.Visible
            ? SystemParameters.VerticalScrollBarWidth
            : 0.0;
        var available = Math.Max(1.0, rawWidth - scrollbarReserve);
        var cols = Math.Max(1, (int)Math.Floor((available + 14.0) / 276.0));
        if (GridColumns != cols)
            GridColumns = cols;
    }

    private void ShowDetailView(LibraryCardView card, bool preservePlayback = false)
    {
        var sameCardOpen = DetailView.Visibility == Visibility.Visible &&
                           _detailCard is not null &&
                           string.Equals(_detailCard.Id, card.Id, StringComparison.OrdinalIgnoreCase);

        if (!_isRestoringNav && !sameCardOpen)
            RecordNavigationPoint();

        _detailCard = card;
        LibraryBrowseGrid.Visibility = Visibility.Collapsed;
        DetailView.Visibility = Visibility.Visible;

        if (!preservePlayback || !sameCardOpen)
        {
            DetailThumbnail.Source = !string.IsNullOrWhiteSpace(card.StoredPath) && !card.IsVideo && File.Exists(card.StoredPath)
                ? DecodeDetailPreview(card.StoredPath) ?? card.Thumbnail
                : card.Thumbnail;
            DetailPlaceholder.Text = DetailThumbnail.Source is null && !SupportsInAppLivePlayback(card)
                ? card.PlaceholderLabel
                : string.Empty;
        }

        DetailCategoryBadgeText.Text = card.TypeBadgeText;
        DetailNameText.Text = card.DisplayName;
        DetailDescriptionText.Text = string.IsNullOrWhiteSpace(card.Description) ? card.ScanTooltip : card.Description;
        DetailResolutionText.Text = $"Resolution: {card.ResolutionAndAspect}";
        DetailTypeText.Text = $"Type: {card.TypeAndResolution}";
        DetailSizeText.Text = $"File size: {card.SizeText}";
        DetailDateText.Text = $"Added: {card.ImportedAtUtc.LocalDateTime:g}";
        DetailScanText.Text = $"Status: {card.ScanTooltip}";
        DetailPrimaryBtn.Content = "Apply Wallpaper";
        DetailPreviewBtn.Visibility = card.PreviewMenuVisibility;
        DetailMakeDynamicBtn.Visibility = card.MakeDynamicVisibility;
        DetailRemoveBtn.Visibility = card.IsInteractive || card.Id.StartsWith("web:preset_", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Collapsed
            : Visibility.Visible;

        DetailDisplayCombo.SelectedIndex = DisplayTargetCombo.SelectedIndex >= 0 ? DisplayTargetCombo.SelectedIndex : 0;
        DetailFitCombo.SelectedItem = _settings.FitMode;

        DetailLiveControlsCard.Visibility = card.IsLive ? Visibility.Visible : Visibility.Collapsed;
        DetailOpenPreviewBtn.Visibility = card.PreviewMenuVisibility;
        InteractiveControlsPanel.Visibility = card.IsInteractive ? Visibility.Visible : Visibility.Collapsed;

        UpdateDetailFavoriteUi(card.Id);
        RebuildDetailTagsPanel(card);

        if (card.IsInteractive)
        {
            _suppressEffectSync = true;
            try
            {
                InteractiveSpeedSlider.Value = Math.Clamp(_settings.InteractiveSpeed, 0.2, 2.5);
                InteractiveIntensitySlider.Value = Math.Clamp(_settings.InteractiveIntensity, 0.1, 2.0);
                InteractiveSpeedValue.Text = $"{InteractiveSpeedSlider.Value:0.0}x";
                InteractiveIntensityValue.Text = $"{InteractiveIntensitySlider.Value:0.0}x";
                InteractiveCursorBox.IsChecked = _settings.InteractiveCursorReactive;
                InteractiveDifficultyPanel.Visibility = Visibility.Collapsed;
                InteractiveDifficultyCombo.SelectedItem = _settings.InteractiveDifficulty;
                InteractiveStylePanel.Visibility = card.Id is "liquid_aurora" ? Visibility.Visible : Visibility.Collapsed;
                InteractiveStyleCombo.SelectedIndex = Math.Clamp(_settings.InteractiveStyleIndex, 0, 5);
            }
            finally
            {
                _suppressEffectSync = false;
            }
        }

        var idx = _visibleCards.FindIndex(c => string.Equals(c.Id, card.Id, StringComparison.OrdinalIgnoreCase));
        DetailPrevBtn.IsEnabled = idx > 0;
        DetailNextBtn.IsEnabled = idx >= 0 && idx < _visibleCards.Count - 1;

        if (!preservePlayback || !sameCardOpen)
            StartDetailLivePreview(card);
    }

    private void UpdateDetailFavoriteUi(string cardId)
    {
        var isFav = _settings.ItemMetadata.TryGetValue(cardId, out var meta) && meta.IsFavorite;
        DetailFavoriteIcon.Source = (ImageSource)FindResource(isFav ? "IconHeartFilled" : "IconHeartOutline");
        DetailFavoriteText.Text = isFav ? "Favorited" : "Favorite";
    }

    private void CloseDetailView()
    {
        StopDetailLivePreview(suspendWeb: true);
        _detailCard = null;
        DetailThumbnail.Source = null;
        DetailView.Visibility = Visibility.Collapsed;
        LibraryBrowseGrid.Visibility = Visibility.Visible;
    }

    private void RebuildDetailTagsPanel(LibraryCardView card)
    {
        DetailTagsPanel.Children.Clear();
        var meta = _settings.ItemMetadata.TryGetValue(card.Id, out var m) ? m : null;
        var kind = card.IsInteractive ? WallpaperKind.Interactive : card.IsDynamic ? WallpaperKind.DynamicScene : card.IsVideo ? WallpaperKind.Video : WallpaperKind.Static;
        var tags = WallpaperMetadataHelper.GetDefaultTagsForItem(card.Id, card.DisplayName, kind)
            .Concat(meta?.Tags ?? [])
            .Concat(meta?.Collections ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var tag in tags)
        {
            var pill = new Border
            {
                Background = (Brush)FindResource("SurfaceBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(0, 0, 6, 6),
                Child = new TextBlock
                {
                    Text = tag,
                    FontSize = 11,
                    Foreground = (Brush)FindResource("SecondaryTextBrush")
                }
            };
            DetailTagsPanel.Children.Add(pill);
        }

        var addTagBtn = new Button
        {
            Content = "+ Tag",
            MinHeight = 24,
            Padding = new Thickness(8, 2, 8, 2),
            FontSize = 11,
            Margin = new Thickness(0, 0, 0, 6)
        };
        addTagBtn.Click += (_, _) => PromptAssignTag(card);
        DetailTagsPanel.Children.Add(addTagBtn);
    }

    private void OnDetailBackClick(object sender, RoutedEventArgs e) => NavigateDetailBackToLibrary();

    private void OnDetailPrevClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is null) return;
        var idx = _visibleCards.FindIndex(c => string.Equals(c.Id, _detailCard.Id, StringComparison.OrdinalIgnoreCase));
        for (var i = idx - 1; i >= 0; i--)
        {
            if (!_visibleCards[i].IsFolder)
            {
                ShowDetailView(_visibleCards[i]);
                return;
            }
        }
    }

    private void OnDetailNextClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is null) return;
        var idx = _visibleCards.FindIndex(c => string.Equals(c.Id, _detailCard.Id, StringComparison.OrdinalIgnoreCase));
        for (var i = idx + 1; i < _visibleCards.Count; i++)
        {
            if (!_visibleCards[i].IsFolder)
            {
                ShowDetailView(_visibleCards[i]);
                return;
            }
        }
    }

    private void OnDetailFavoriteClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is null) return;
        ToggleFavorite(_detailCard.Id);
        UpdateDetailFavoriteUi(_detailCard.Id);
    }

    private void OnDetailDisplayChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && DetailDisplayCombo.SelectedIndex >= 0 && DetailDisplayCombo.SelectedIndex < DisplayTargetCombo.Items.Count)
            DisplayTargetCombo.SelectedIndex = DetailDisplayCombo.SelectedIndex;
    }

    private void OnDetailAddCollectionClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is not null)
            PromptAddToCollection(_detailCard, sender as UIElement);
    }

    private async void OnInteractiveSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_suppressEffectSync && IsLoaded)
            await SendInteractiveParamsUpdateAsync();
    }

    private async void OnInteractiveCheckChanged(object sender, RoutedEventArgs e)
    {
        if (!_suppressEffectSync && IsLoaded)
            await SendInteractiveParamsUpdateAsync();
    }

    private async void OnInteractiveDifficultyChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressEffectSync && IsLoaded)
            await SendInteractiveParamsUpdateAsync();
    }

    private async void OnInteractiveStyleChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressEffectSync && IsLoaded)
            await SendInteractiveParamsUpdateAsync();
    }

    private async Task SendInteractiveParamsUpdateAsync()
    {
        var speed = Math.Round(Math.Clamp(InteractiveSpeedSlider.Value, 0.2, 2.5), 2);
        var intensity = Math.Round(Math.Clamp(InteractiveIntensitySlider.Value, 0.1, 2.0), 2);
        var cursorReactive = InteractiveCursorBox.IsChecked == true;
        var difficulty = InteractiveDifficultyCombo.SelectedItem is GameDifficulty gd
            ? gd
            : _settings.InteractiveDifficulty;
        var styleIndex = Math.Clamp(InteractiveStyleCombo.SelectedIndex, 0, 5);

        InteractiveSpeedValue.Text = $"{speed:0.0}x";
        InteractiveIntensityValue.Text = $"{intensity:0.0}x";

        _settings.InteractiveSpeed = speed;
        _settings.InteractiveIntensity = intensity;
        _settings.InteractiveCursorReactive = cursorReactive;
        _settings.InteractiveDifficulty = difficulty;
        _settings.InteractiveStyleIndex = styleIndex;

        var payload = JsonSerializer.Serialize(new EffectParamsUpdate(speed, intensity, null, cursorReactive, difficulty, styleIndex));
        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.UpdateEffectParams, payload));
    }

    private async void OnDetailPrimaryClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is null)
            return;

        if (DetailFitCombo.SelectedItem is WallpaperFitMode fit && fit != _settings.FitMode)
        {
            _settings.FitMode = fit;
            _settings.Save(_paths);
            await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        }

        var targetMon = DetailDisplayCombo.SelectedIndex > 0 ? DetailDisplayCombo.SelectedIndex - 1 : -1;
        await ApplyCardAsync(_detailCard, targetMon);
    }

    private void OnDetailPreviewClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is { IsFolder: false })
            OpenPreview(_detailCard);
    }

    private void OnDetailRemoveClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is not null)
            ConfirmAndRemoveCard(_detailCard);
    }

    private bool MatchesFilter(LibraryEntry e) => _mediaFilter switch
    {
        MediaTypeFilter.Images => !e.IsVideo && e.Kind != WallpaperKind.AnimatedImage && WallpaperValidator.DetectWallpaperKind(e.StoredPath) != WallpaperKind.AnimatedImage,
        MediaTypeFilter.Videos => e.IsVideo,
        MediaTypeFilter.Animated => !e.IsVideo && (e.Kind == WallpaperKind.AnimatedImage || WallpaperValidator.DetectWallpaperKind(e.StoredPath) == WallpaperKind.AnimatedImage),
        MediaTypeFilter.Interactive => false,
        MediaTypeFilter.Dynamic => e.Kind == WallpaperKind.DynamicScene,
        MediaTypeFilter.LiveGroup => e.IsVideo || e.Kind == WallpaperKind.AnimatedImage || WallpaperValidator.DetectWallpaperKind(e.StoredPath) == WallpaperKind.AnimatedImage,
        MediaTypeFilter.TurboGroup => !e.IsVideo && (e.Kind == WallpaperKind.AnimatedImage || WallpaperValidator.DetectWallpaperKind(e.StoredPath) == WallpaperKind.AnimatedImage),
        _ => true
    };

    private LibraryCardView CreateFileCard(
        LibraryEntry e,
        Brush borderBrush,
        Brush accentBrush,
        Brush cardBrush,
        Brush selectedBrush,
        Brush successBrush,
        Brush warningBrush,
        Brush errorBrush,
        ImageSource heartOutline,
        ImageSource heartFilled,
        Brush liveBadgeBrush,
        Brush staticBadgeBrush,
        Brush videoBadgeBrush)
    {
        var sizeBytes = ResolveSizeBytes(e);
        var sizeText = FormatBytes(sizeBytes);
        var isAnimated = !e.IsVideo && (e.Kind == WallpaperKind.AnimatedImage || WallpaperValidator.DetectWallpaperKind(e.StoredPath) == WallpaperKind.AnimatedImage);
        var kind = e.IsVideo ? "Video" : (isAnimated ? "Animated" : "Static");
        var (w, h) = (e.Width, e.Height);
        if ((w <= 0 || h <= 0) && File.Exists(e.StoredPath))
        {
            (w, h) = e.IsVideo
                ? VideoThumbnailHelper.TryGetVideoDimensions(e.StoredPath)
                : WallpaperImporter.TryReadImageDimensions(e.StoredPath);
        }

        var aspect = WallpaperMetadataHelper.FormatAspectRatio(w, h);
        var quality = WallpaperMetadataHelper.FormatQualityBadge(w, h);
        var resText = w > 0 && h > 0 ? $"{w} × {h}" : "Local";
        var resAndAspect = !string.IsNullOrEmpty(aspect) ? $"{resText} • {aspect}" : $"{kind} • {resText}";

        var (scanLabel, scanTip, scanBrush) = e.ScanOutcome switch
        {
            AvScanOutcome.Clean => ("Clean", "Scanned locally with Windows Defender (no threats detected).", successBrush),
            AvScanOutcome.ThreatQuarantined => ("Quarantined", "Blocked and quarantined by local antivirus.", errorBrush),
            _ => ("Unscanned", "Local antivirus scanner was unavailable; file was not scanned.", warningBrush)
        };

        var isSelected = _selectedIds.Contains(e.Id);
        var isFav = _settings.ItemMetadata.TryGetValue(e.Id, out var meta) && meta.IsFavorite;
        BitmapImage? thumb = null;
        if (e.IsVideo)
        {
            var cachedThumb = Path.Combine(_paths.ThumbnailsDir, $"{e.Id}.png");
            if (File.Exists(cachedThumb))
                thumb = LoadThumbnail(cachedThumb, false);
            else
                _ = QueueVideoThumbnailAsync(e.StoredPath, e.Id);
        }
        else
        {
            var cachedImgThumb = Path.Combine(_paths.ThumbnailsDir, $"img_{e.Id}.jpg");
            thumb = LoadThumbnail(File.Exists(cachedImgThumb) ? cachedImgThumb : e.StoredPath, false);
        }

        var badgeText = e.IsVideo ? "VIDEO" : (isAnimated ? "LIVE" : "STATIC");
        var badgeBrush = e.IsVideo ? videoBadgeBrush : (isAnimated ? liveBadgeBrush : staticBadgeBrush);

        return new LibraryCardView(
            IsFolder: false,
            IsInteractive: false,
            IsDynamic: false,
            IsLive: e.IsVideo || isAnimated,
            Id: e.Id,
            DisplayName: e.DisplayName,
            StoredPath: e.StoredPath,
            IsVideo: e.IsVideo,
            FileSizeBytes: sizeBytes,
            ImportedAtUtc: e.ImportedAtUtc,
            TypeAndResolution: $"{kind} • {resText}",
            ResolutionAndAspect: resAndAspect,
            TypeBadgeText: badgeText,
            TypeBadgeBrush: badgeBrush,
            QualityBadgeText: quality,
            QualityBadgeVisibility: string.IsNullOrEmpty(quality) ? Visibility.Collapsed : Visibility.Visible,
            SizeText: sizeText,
            ValidationText: scanLabel,
            SizeAndValidation: $"{sizeText} • {scanLabel}",
            ScanTooltip: scanTip,
            Description: $"{kind} wallpaper ({resAndAspect}, {sizeText}).",
            PrimaryActionText: "Set as Wallpaper",
            PlaceholderLabel: thumb is null && e.IsVideo ? "VIDEO" : string.Empty,
            FolderHeroVisibility: Visibility.Collapsed,
            NonFolderVisibility: Visibility.Visible,
            FolderCountText: string.Empty,
            PreviewMenuVisibility: Visibility.Visible,
            MakeDynamicVisibility: !e.IsVideo && !isAnimated ? Visibility.Visible : Visibility.Collapsed,
            ScanDotBrush: scanBrush,
            CardBorderBrush: isSelected ? accentBrush : borderBrush,
            CardBackground: isSelected ? selectedBrush : cardBrush,
            FavoriteIcon: isFav ? heartFilled : heartOutline,
            Thumbnail: thumb);
    }

    private void UpdateEmptyState(bool isEmpty, string query)
    {
        LibraryEmptyState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (!isEmpty)
            return;

        if (!string.IsNullOrEmpty(query))
        {
            EmptyStateTitle.Text = "No matching wallpapers";
            EmptyStateBody.Text = $"No items match \"{query}\". Clear your search or filter to see more.";
        }
        else if (_currentFolder is not null || !string.IsNullOrWhiteSpace(_activeTagOrCollection))
        {
            EmptyStateTitle.Text = "No wallpapers in this category";
            EmptyStateBody.Text = "Add media or assign items to this collection or tag.";
        }
        else
        {
            EmptyStateTitle.Text = "No media in library";
            EmptyStateBody.Text = "Add local images or videos, or drop a folder here to scan and organize them offline.";
        }
    }

    private void UpdateSelectionBar()
    {
        if (_selectedIds.Count > 1)
        {
            MultiSelectBar.Visibility = Visibility.Visible;
            SelectionCountText.Text = $"{_selectedIds.Count} item(s) selected";
        }
        else
        {
            MultiSelectBar.Visibility = Visibility.Collapsed;
        }
    }

    private IEnumerable<LibraryCardView> SortCards(IEnumerable<LibraryCardView> cards) => _sortMode switch
    {
        SortMode.NameDesc => cards.OrderByDescending(c => c.DisplayName, NaturalStringComparer.Instance),
        SortMode.DateNewest => cards.OrderByDescending(c => c.ImportedAtUtc),
        SortMode.SizeLargest => cards.OrderByDescending(c => c.FileSizeBytes),
        SortMode.Type => cards.OrderBy(c => c.IsFolder ? 0 : c.IsVideo ? 2 : 1).ThenBy(c => c.DisplayName, NaturalStringComparer.Instance),
        _ => cards.OrderBy(c => c.DisplayName, NaturalStringComparer.Instance)
    };

    private sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new();
        public int Compare(string? x, string? y) => StrCmpLogicalW(x ?? string.Empty, y ?? string.Empty);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int StrCmpLogicalW(string psz1, string psz2);
    }

    private static long ResolveSizeBytes(LibraryEntry entry)
    {
        if (entry.FileSizeBytes > 0)
            return entry.FileSizeBytes;

        try
        {
            return File.Exists(entry.StoredPath) ? new FileInfo(entry.StoredPath).Length : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
        return $"{bytes / (1024.0 * 1024.0):0.#} MB";
    }

    private BitmapImage? LoadThumbnail(string storedPath, bool isVideo)
    {
        if (isVideo || string.IsNullOrWhiteSpace(storedPath))
            return null;

        return _thumbCache.TryGetValue(storedPath, out var cached) ? cached : null;
    }

    private void TrimThumbCacheIfNeeded()
    {
        if (_thumbCache.Count <= 120)
            return;

        foreach (var key in _thumbCache.Keys.Take(40))
            _thumbCache.TryRemove(key, out _);
    }

    private void QueueMissingThumbnails(List<LibraryCardView> cards)
    {
        _thumbLoadCts?.Cancel();
        _thumbLoadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _thumbLoadCts = cts;
        var token = cts.Token;

        var pending = new List<(LibraryCardView Card, string Path, string? CachePath)>();
        foreach (var card in cards)
        {
            if (card.Thumbnail is not null || card.IsFolder)
                continue;

            string? path = null;
            string? cachePath = null;
            if (card.IsInteractive)
                path = $"interactive:{card.Id}";
            else if (card.Id.StartsWith("web:preset_", StringComparison.OrdinalIgnoreCase))
                path = $"interactive:{card.Id["web:".Length..]}";
            else if (card.Id.StartsWith("web:", StringComparison.Ordinal))
                path = _webWallpaperStore.FindById(card.Id["web:".Length..])?.PreviewImagePath;
            else if (card.IsVideo)
                path = Path.Combine(_paths.ThumbnailsDir, $"{card.Id}.png");
            else if (card.IsDynamic)
            {
                path = card.StoredPath;
                cachePath = Path.Combine(_paths.ThumbnailsDir, $"dyn_{card.Id["dyn:".Length..]}.jpg");
            }
            else
            {
                path = card.StoredPath;
                cachePath = Path.Combine(_paths.ThumbnailsDir, $"img_{card.Id}.jpg");
            }

            if (!string.IsNullOrWhiteSpace(path))
                pending.Add((card, path, cachePath));
        }

        if (pending.Count == 0)
            return;

        TrimThumbCacheIfNeeded();

        _ = Task.Run(async () =>
        {
            try
            {
                Directory.CreateDirectory(_paths.ThumbnailsDir);
                await Parallel.ForEachAsync(
                    pending,
                    new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = token },
                    (item, ct) =>
                    {
                        if (ct.IsCancellationRequested)
                            return ValueTask.CompletedTask;

                        BitmapImage? bmp = null;
                        if (item.CachePath is not null && File.Exists(item.CachePath))
                        {
                            bmp = _thumbCache.GetOrAdd(item.CachePath, static p => DecodeFrozenThumbnail(p, 360));
                        }
                        else
                        {
                            var resolvedPath = item.Path.StartsWith("interactive:", StringComparison.Ordinal)
                                ? InteractivePreviewGenerator.EnsurePreviewPng(_paths.ThumbnailsDir, item.Path["interactive:".Length..])
                                : item.Path;

                            bmp = _thumbCache.GetOrAdd(resolvedPath, static p => DecodeFrozenThumbnail(p, 360));
                            if (bmp is not null && item.CachePath is not null)
                                TrySaveCachedThumbnail(bmp, item.CachePath);
                        }

                        if (bmp is not null && !ct.IsCancellationRequested)
                        {
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                            {
                                if (!ct.IsCancellationRequested)
                                    item.Card.Thumbnail = bmp;
                            });
                        }
                        return ValueTask.CompletedTask;
                    });
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }

    private static void TrySaveCachedThumbnail(BitmapSource bmp, string cachePath)
    {
        var tmp = $"{cachePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(tmp))
                encoder.Save(fs);
            File.Move(tmp, cachePath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
            catch
            {
            }
        }
    }

    private static BitmapImage? DecodeDetailPreview(string path) => DecodeFrozenThumbnail(path, 960);

    private static BitmapImage? DecodeFrozenThumbnail(string path, int decodeWidth = 360)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = decodeWidth;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void OnCardMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LibraryCardView card)
            return;

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (!_selectedIds.Remove(card.Id))
                _selectedIds.Add(card.Id);
            _lastSelectedId = card.Id;
            RefreshLibraryList();
            return;
        }

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && _lastSelectedId is not null)
        {
            var currentList = _visibleCards;
            if (currentList.Count > 0)
            {
                var idxA = currentList.FindIndex(c => c.Id == _lastSelectedId);
                var idxB = currentList.FindIndex(c => c.Id == card.Id);
                if (idxA >= 0 && idxB >= 0)
                {
                    var min = Math.Min(idxA, idxB);
                    var max = Math.Max(idxA, idxB);
                    for (var i = min; i <= max; i++)
                        _selectedIds.Add(currentList[i].Id);
                }
            }
            RefreshLibraryList();
            return;
        }

        if (card.IsFolder)
        {
            RecordNavigationPoint();
            _currentFolder = card.DisplayName;
            _selectedIds.Clear();
            RefreshLibraryList();
            return;
        }

        _selectedIds.Clear();
        _selectedIds.Add(card.Id);
        _lastSelectedId = card.Id;
        ShowDetailView(card);
    }

    private void OnCardMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LibraryCardView card)
            return;

        if (!_selectedIds.Contains(card.Id))
        {
            _selectedIds.Clear();
            _selectedIds.Add(card.Id);
            _lastSelectedId = card.Id;
            RefreshLibraryList();
        }
    }

    private void OnCardThreeDotClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button btn || btn.Tag is not LibraryCardView card)
            return;

        if (LibraryView.Resources["MediaCardContextMenu"] is ContextMenu menu)
        {
            menu.DataContext = card;
            foreach (var item in menu.Items.OfType<MenuItem>())
                item.Tag = card;
            menu.PlacementTarget = btn;
            menu.IsOpen = true;
        }
    }

    private void OnToggleFavoriteCardClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is LibraryCardView card)
            ToggleFavorite(card.Id);
    }

    private void ToggleFavorite(string itemId)
    {
        var meta = WallpaperMetadataHelper.GetOrCreateMetadata(_settings, itemId);
        meta.IsFavorite = !meta.IsFavorite;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        RefreshLibraryList();
    }

    private void OnPreviewCardClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is LibraryCardView card)
            ShowDetailView(card);
    }

    private void OnAddToCollectionCardClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is LibraryCardView card)
            PromptAddToCollection(card, sender as UIElement);
    }

    private void OnContextAddToCollectionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView card)
            PromptAddToCollection(card);
    }

    private void OnContextTagItemClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView card)
            PromptAssignTag(card);
    }

    private void PromptAddToCollection(LibraryCardView card, UIElement? placementTarget = null)
    {
        var collections = _settings.CustomCollections.ToList();
        var menu = new ContextMenu();
        if (placementTarget is not null)
        {
            menu.PlacementTarget = placementTarget;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        }

        foreach (var colName in collections)
        {
            var meta = WallpaperMetadataHelper.GetOrCreateMetadata(_settings, card.Id);
            var exists = meta.Collections.Contains(colName, StringComparer.OrdinalIgnoreCase);
            var item = new MenuItem { Header = exists ? $"✓ {colName}" : colName };
            item.Click += (_, _) =>
            {
                if (exists)
                    meta.Collections.RemoveAll(c => string.Equals(c, colName, StringComparison.OrdinalIgnoreCase));
                else
                    meta.Collections.Add(colName);
                _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
                _settings.Save(_paths);
                BuildSmartTagsStrip();
                CustomCollectionsList.ItemsSource = _settings.CustomCollections.ToList();
                if (_detailCard?.Id == card.Id) RebuildDetailTagsPanel(card);
                RecordStatusMessage(exists ? $"Removed from \"{colName}\"." : $"Added to \"{colName}\".", ActivityTarget.Collections);
            };
            menu.Items.Add(item);
        }

        if (collections.Count > 0)
            menu.Items.Add(new Separator());

        var createItem = new MenuItem
        {
            Header = "+ New Collection...",
            Foreground = (Brush)FindResource("GoldBrush"),
            FontWeight = FontWeights.SemiBold
        };
        createItem.Click += (_, _) => CreateCustomCollectionFromPrompt(card);
        menu.Items.Add(createItem);

        menu.IsOpen = true;
    }

    private void CreateCustomCollectionFromPrompt(LibraryCardView? assignToCard)
    {
        var promptText = assignToCard is not null
            ? $"Enter a name for the new custom collection to add \"{assignToCard.DisplayName}\" to:"
            : "Enter a name for the new custom collection:";
        var name = AppDialogs.PromptText(this, "Create Collection", promptText, string.Empty, assignToCard is not null ? "Create & Add" : "Create");
        if (string.IsNullOrWhiteSpace(name))
            return;

        var addedNew = false;
        if (!_settings.CustomCollections.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            _settings.CustomCollections.Add(name);
            addedNew = true;
        }

        if (assignToCard is not null)
        {
            var meta = WallpaperMetadataHelper.GetOrCreateMetadata(_settings, assignToCard.Id);
            if (!meta.Collections.Contains(name, StringComparer.OrdinalIgnoreCase))
                meta.Collections.Add(name);
        }

        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        BuildSmartTagsStrip();
        CustomCollectionsList.ItemsSource = _settings.CustomCollections.ToList();
        CustomCollectionsEmptyText.Visibility = _settings.CustomCollections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (assignToCard is not null && _detailCard?.Id == assignToCard.Id)
            RebuildDetailTagsPanel(assignToCard);

        if (addedNew)
            RecordActivity("Collection created", name, ActivitySeverity.Success, ActivityTarget.Collections);

        var msg = assignToCard is not null ? $"Added to \"{name}\"." : $"Created collection \"{name}\".";
        RecordStatusMessage(msg, ActivityTarget.Collections);
        ShowToast(assignToCard is not null ? "Added to Collection" : "Collection Created", msg, ActivitySeverity.Success);
    }

    private void PromptAssignTag(LibraryCardView card)
    {
        var menu = new ContextMenu();
        var meta = WallpaperMetadataHelper.GetOrCreateMetadata(_settings, card.Id);
        foreach (var tag in WallpaperMetadataHelper.SmartTags)
        {
            var exists = meta.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase);
            var item = new MenuItem { Header = exists ? $"✓ {tag}" : tag };
            item.Click += (_, _) =>
            {
                if (exists)
                    meta.Tags.RemoveAll(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
                else
                    meta.Tags.Add(tag);
                _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
                _settings.Save(_paths);
                if (_detailCard?.Id == card.Id) RebuildDetailTagsPanel(card);
                RefreshLibraryList();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    private void OpenPreview(LibraryCardView card)
    {
        var preview = new PreviewWindow(
            card.DisplayName,
            card.StoredPath,
            card.IsVideo,
            $"{card.TypeAndResolution} • {card.SizeAndValidation}",
            () => _ = ApplyCardAsync(card))
        {
            Owner = this
        };
        preview.ShowDialog();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchQuery = SearchBox.Text ?? string.Empty;
        var hasText = !string.IsNullOrEmpty(_searchQuery);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        if (IsLoaded)
            RefreshLibraryList();
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        SearchBox.Focus();
    }

    private void OnDismissFeedbackClick(object sender, RoutedEventArgs e)
    {
        ImportFeedbackBanner.Visibility = Visibility.Collapsed;
    }

    private void OnToggleFiltersDrawerClick(object sender, RoutedEventArgs e)
    {
        FilterDrawer.Visibility = FilterDrawer.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OnToggleViewModeClick(object sender, RoutedEventArgs e)
    {
        _isListView = !_isListView;
        UpdateViewToggleButtons();
        RefreshLibraryList();
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        _mediaFilter = MediaFilterCombo.SelectedIndex switch
        {
            1 => MediaTypeFilter.Images,
            2 => MediaTypeFilter.Videos,
            3 => MediaTypeFilter.Animated,
            4 => MediaTypeFilter.Interactive,
            5 => MediaTypeFilter.Dynamic,
            6 => MediaTypeFilter.Web,
            7 => MediaTypeFilter.LiveGroup,
            8 => MediaTypeFilter.TurboGroup,
            _ => MediaTypeFilter.All
        };
        UpdateModeButtons();
        if (IsLoaded)
            RefreshLibraryList();
    }

    private async void OnToggleTurboModeClick(object sender, RoutedEventArgs e)
    {
        _settings.TurboMode = !_settings.TurboMode;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        UpdateModeButtons();

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        RecordStatusMessage(_settings.TurboMode
            ? (resp.Ok ? "Turbo Engine enabled (55% render scale, 24 FPS cap)." : "Turbo Engine enabled.")
            : (resp.Ok ? "Turbo Engine disabled (standard quality)." : "Turbo Engine disabled."), ActivityTarget.Renderer);

        if (_mediaFilter == MediaTypeFilter.TurboGroup)
            RefreshLibraryList();
    }

    private void UpdateModeButtons()
    {
        var activeStyle = (Style)FindResource("PillFilterActiveButtonStyle");
        var normalStyle = (Style)FindResource("PillFilterButtonStyle");
        var goldStyle = (Style)FindResource("GoldButtonStyle");
        var defaultBtnStyle = (Style)FindResource(typeof(Button));

        var noSubTag = string.IsNullOrWhiteSpace(_activeTagOrCollection);
        CatAllBtn.Style = noSubTag && _activeQuickCategory == "All" ? activeStyle : normalStyle;
        CatFavBtn.Style = noSubTag && _activeQuickCategory == "Favorites" ? activeStyle : normalStyle;
        CatInteractiveBtn.Style = noSubTag && _activeQuickCategory == "Interactive" ? activeStyle : normalStyle;
        CatStaticBtn.Style = noSubTag && _activeQuickCategory == "Static" ? activeStyle : normalStyle;
        CatVideoBtn.Style = noSubTag && _activeQuickCategory == "Video" ? activeStyle : normalStyle;
        CatLiveBtn.Style = noSubTag && _activeQuickCategory == "Live" ? activeStyle : normalStyle;
        CatGamingBtn.Style = noSubTag && _activeQuickCategory == "Gaming" ? activeStyle : normalStyle;

        TurboModeToggleBtn.Content = _settings.TurboMode ? "Turbo: On" : "Turbo: Off";
        TurboModeToggleBtn.Style = _settings.TurboMode ? goldStyle : defaultBtnStyle;
    }

    private void OnSortModeChanged(object sender, SelectionChangedEventArgs e)
    {
        _sortMode = SortModeCombo.SelectedIndex switch
        {
            1 => SortMode.NameDesc,
            2 => SortMode.DateNewest,
            3 => SortMode.SizeLargest,
            4 => SortMode.Type,
            _ => SortMode.NameAsc
        };
        if (IsLoaded)
            RefreshLibraryList();
    }

    private void OnGroupModeChanged(object sender, SelectionChangedEventArgs e)
    {
        _groupByType = GroupModeCombo.SelectedIndex == 0;
        if (IsLoaded)
            RefreshLibraryList();
    }

    private static List<LibraryCardGroup> BuildLibraryGroups(
        List<LibraryCardView> folders,
        List<LibraryCardView> interactive,
        List<LibraryCardView> staticItems,
        List<LibraryCardView> liveItems,
        Brush interactiveBrush,
        Brush staticBrush,
        Brush liveBrush,
        Brush folderBrush)
    {
        var groups = new List<LibraryCardGroup>(4);
        if (folders.Count > 0)
            groups.Add(new LibraryCardGroup("Folders", $"{folders.Count} folder(s)", folderBrush, Visibility.Visible, folders));
        if (interactive.Count > 0)
            groups.Add(new LibraryCardGroup("Interactive", $"{interactive.Count} item(s)", interactiveBrush, Visibility.Visible, interactive));
        if (staticItems.Count > 0)
            groups.Add(new LibraryCardGroup("Static", $"{staticItems.Count} item(s)", staticBrush, Visibility.Visible, staticItems));
        if (liveItems.Count > 0)
            groups.Add(new LibraryCardGroup("Live", $"{liveItems.Count} item(s)", liveBrush, Visibility.Visible, liveItems));
        return groups;
    }

    private async void OnFitModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || FitModeCombo.SelectedItem is not WallpaperFitMode mode)
            return;

        _settings.FitMode = mode;
        _settings.Save(_paths);
        var reloadResp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        if (!reloadResp.Ok)
        {
            RecordStatusMessage($"Scaling saved locally ({mode}); renderer offline.", ActivityTarget.Renderer);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath) && File.Exists(_settings.ActiveWallpaperPath))
        {
            var targetMonitor = DisplayTargetCombo.SelectedIndex > 0 ? DisplayTargetCombo.SelectedIndex - 1 : -1;
            var applyResp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyWallpaper, $"{targetMonitor}|{_settings.ActiveWallpaperPath}"));
            RecordStatusMessage(applyResp.Ok ? $"Scaling mode set to {mode}." : applyResp.Message, ActivityTarget.Renderer);
            return;
        }

        RecordStatusMessage($"Scaling mode set to {mode}.", ActivityTarget.Renderer);
    }

    private async void OnToggleDesktopIconsClick(object sender, RoutedEventArgs e)
    {
        var nextShow = !_settings.ShowDesktopIcons;
        _settings.ShowDesktopIcons = nextShow;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        BindSettingsToUi();

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.SetDesktopIconsVisible, nextShow ? "true" : "false"));
        if (!resp.Ok)
            DesktopIconsHelper.SetDesktopIconsVisible(nextShow);

        RecordStatusMessage(resp.Ok
            ? resp.Message
            : (nextShow ? "Desktop icons shown." : "Desktop icons hidden."), ActivityTarget.Settings);
    }

    private readonly HashSet<string> _pendingThumbs = new(StringComparer.OrdinalIgnoreCase);

    private async Task QueueVideoThumbnailAsync(string videoPath, string id)
    {
        if (!_pendingThumbs.Add(id))
            return;

        var created = await Task.Run(() => VideoThumbnailHelper.GetOrCreateThumbnail(videoPath, _paths.ThumbnailsDir, id) is not null);
        if (created && IsLoaded)
            RefreshLibraryList();
    }

    private void OnCardPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LibraryCardView card)
            return;

        if (e.Key == Key.Enter)
        {
            _ = ApplyCardAsync(card);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            ConfirmAndRemoveCard(card);
            e.Handled = true;
        }
    }

    private void UpdateViewToggleButtons()
    {
        ViewToggleIcon.Source = (ImageSource)FindResource(_isListView ? "IconList" : "IconGrid");
        ViewToggleBtn.ToolTip = _isListView ? "List view (click for Grid)" : "Grid view (click for List)";
    }

    private void OnBackToRootClick(object sender, RoutedEventArgs e)
    {
        _currentFolder = null;
        _selectedIds.Clear();
        RefreshLibraryList();
    }

    private async void OnStartRendererClick(object sender, RoutedEventArgs e)
    {
        await StopForeignRendererProcessesAsync();
        await StartRendererAndWaitAsync();
    }

    private static string? FindCompanionExe(string projectFolderName, string exeName)
    {
        var baseDir = AppContext.BaseDirectory;
        var direct = Path.Combine(baseDir, exeName);
        if (File.Exists(direct))
            return direct;

        var dir = new DirectoryInfo(baseDir);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var release = Path.Combine(dir.FullName, "src", projectFolderName, "bin", "x64", "Release", "net10.0-windows", "win-x64", exeName);
            if (File.Exists(release))
                return release;

            var debug = Path.Combine(dir.FullName, "src", projectFolderName, "bin", "x64", "Debug", "net10.0-windows", "win-x64", exeName);
            if (File.Exists(debug))
                return debug;
        }

        return null;
    }

    private async void OnTogglePauseClick(object sender, RoutedEventArgs e)
    {
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.TogglePause));
        RecordStatusMessage(resp.Ok ? $"Playback: {resp.Message}" : resp.Message, ActivityTarget.Renderer);
        await RefreshStatusOnlyAsync();
    }

    private async void OnImportFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add Local Media",
            Multiselect = true,
            Filter = "Supported Media|*.mp4;*.m4v;*.mov;*.wmv;*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif"
        };

        if (dialog.ShowDialog() == true)
            await ImportPathsAsync(dialog.FileNames, _currentFolder);
    }

    private async void OnImportFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Add Local Folder" };
        if (dialog.ShowDialog() != true)
            return;

        if (WebWallpaperImporter.IsWebWallpaperFolder(dialog.FolderName))
        {
            await ImportWebFolderAsync(dialog.FolderName);
            return;
        }

        var folderName = Path.GetFileName(dialog.FolderName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(folderName))
            folderName = "Imported Folder";

        var files = Directory.EnumerateFiles(dialog.FolderName, "*.*", SearchOption.TopDirectoryOnly).ToArray();
        await ImportPathsAsync(files, folderName);
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;

        var looseFiles = new List<string>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                if (WebWallpaperImporter.IsWebWallpaperFolder(path))
                {
                    await ImportWebFolderAsync(path);
                }
                else
                {
                    var folderName = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    var files = Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly).ToArray();
                    await ImportPathsAsync(files, folderName);
                }
            }
            else
            {
                looseFiles.Add(path);
            }
        }

        if (looseFiles.Count > 0)
            await ImportPathsAsync(looseFiles, _currentFolder);
    }

    private async Task ImportWebFolderAsync(string folderPath)
    {
        if (_isImporting)
            return;

        _isImporting = true;
        SetImportButtonsEnabled(false);
        ImportLoadingText.Text = "Scanning and importing HTML5 web wallpaper...";
        ImportLoadingBar.Visibility = Visibility.Visible;

        try
        {
            var allowUnscanned = _settings.AllowUnscannedImports;
            var result = await Task.Run(() =>
                WebWallpaperImporter.ImportFolder(_paths, _webWallpaperStore, folderPath, allowUnscanned));

            RefreshLibraryList();
            ImportFeedbackText.Text = result.Message;
            ImportFeedbackBanner.Visibility = result.Success ? Visibility.Collapsed : Visibility.Visible;
            RecordStatusMessage(result.Message, ActivityTarget.Validation);
        }
        finally
        {
            _isImporting = false;
            ImportLoadingBar.Visibility = Visibility.Collapsed;
            SetImportButtonsEnabled(true);
        }
    }

    private async Task ImportPathsAsync(IEnumerable<string> paths, string? folderName)
    {
        if (_isImporting)
            return;

        var list = paths.Where(p => !Directory.Exists(p)).ToList();
        if (list.Count == 0)
            return;

        _isImporting = true;
        SetImportButtonsEnabled(false);
        ImportLoadingText.Text = $"Scanning and importing {list.Count} local file(s)...";
        ImportLoadingBar.Visibility = Visibility.Visible;

        try
        {
            var (imported, duplicates, invalid, lastError) = await Task.Run(() =>
            {
                var ok = 0;
                var dup = 0;
                var bad = 0;
                var err = string.Empty;
                var allowUnscanned = _settings.AllowUnscannedImports;
                foreach (var path in list)
                {
                    var result = WallpaperImporter.ImportFile(
                        path,
                        _paths,
                        _libraryStore,
                        folderName: folderName,
                        allowUnscannedImports: allowUnscanned);
                    if (result.Success)
                        ok++;
                    else if (result.IsDuplicate)
                        dup++;
                    else
                    {
                        bad++;
                        err = result.Message;
                    }
                }
                return (ok, dup, bad, err);
            });

            RefreshLibraryList();

            var parts = new List<string>();
            if (imported > 0) parts.Add($"{imported} imported");
            if (duplicates > 0) parts.Add($"{duplicates} duplicate(s) skipped");
            if (invalid > 0) parts.Add($"{invalid} invalid/blocked ({lastError})");
            var summary = parts.Count > 0 ? string.Join(" • ", parts) : "No files imported.";
            RecordActivity(
                "Media validation completed",
                $"{list.Count} files checked ({summary})",
                invalid > 0 ? ActivitySeverity.Warning : ActivitySeverity.Success,
                ActivityTarget.Validation);

            if (invalid > 0 || duplicates > 0)
            {
                ImportFeedbackText.Text = summary;
                ImportFeedbackBanner.Visibility = Visibility.Visible;
            }
            else
            {
                ImportFeedbackBanner.Visibility = Visibility.Collapsed;
            }
        }
        finally
        {
            ImportLoadingBar.Visibility = Visibility.Collapsed;
            SetImportButtonsEnabled(true);
            _isImporting = false;
        }
    }

    private void SetImportButtonsEnabled(bool enabled)
    {
        HeaderAddMediaBtn.IsEnabled = enabled;
        ToolbarAddFolderBtn.IsEnabled = enabled;
    }

    private async void OnPrimaryCardActionClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is LibraryCardView card)
            await ApplyCardAsync(card);
    }

    private async void OnContextPrimaryClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView card)
            await ApplyCardAsync(card);
    }

    private void OnContextPreviewClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView { IsFolder: false } card)
            ShowDetailView(card);
    }

    private void OnContextRemoveClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView card)
            ConfirmAndRemoveCard(card);
    }

    private static bool IsTransientOrHungRendererError(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        return message.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("not running", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("Empty response", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("pipe", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<IpcResponse> SendApplyWithRecoveryAsync(IpcRequest request)
    {
        var resp = await IpcProtocol.SendAsync(request);
        if (resp.Ok)
            return resp;

        if (_startRendererTask is { IsCompleted: false } pendingStart)
        {
            await pendingStart;
            resp = await IpcProtocol.SendAsync(request);
            if (resp.Ok)
                return resp;
        }

        var ownProcs = FindOwnRendererProcesses();
        var alive = ownProcs.Count > 0;
        foreach (var p in ownProcs) p.Dispose();

        if (!alive)
        {
            await StopForeignRendererProcessesAsync();
            await StartRendererAndWaitAsync();
            return await IpcProtocol.SendAsync(request);
        }

        if (IsTransientOrHungRendererError(resp.Message))
        {
            await Task.Delay(300);
            resp = await IpcProtocol.SendAsync(request);
            if (resp.Ok)
                return resp;

            if (IsTransientOrHungRendererError(resp.Message))
            {
                foreach (var proc in FindOwnRendererProcesses())
                {
                    try { proc.Kill(); } catch { }
                    finally { proc.Dispose(); }
                }
                await Task.Delay(250);
                await StopForeignRendererProcessesAsync();
                await StartRendererAndWaitAsync();
                resp = await IpcProtocol.SendAsync(request);
            }
        }

        return resp;
    }

    private async Task ApplyCardAsync(LibraryCardView card, int? explicitMonitor = null)
    {
        if (card.IsFolder)
        {
            RecordNavigationPoint();
            _currentFolder = card.DisplayName;
            _selectedIds.Clear();
            RefreshLibraryList();
            return;
        }

        var targetMonitor = explicitMonitor ?? (DisplayTargetCombo.SelectedIndex > 0 ? DisplayTargetCombo.SelectedIndex - 1 : -1);
        IpcRequest req;
        if (card.IsDynamic)
        {
            var sceneId = card.Id["dyn:".Length..];
            req = new IpcRequest(IpcCommandType.ApplyDynamicScene, $"{targetMonitor}|{sceneId}");
        }
        else if (card.Id.StartsWith("web:", StringComparison.Ordinal))
        {
            var webId = card.Id["web:".Length..];
            req = new IpcRequest(IpcCommandType.ApplyWebWallpaper, $"{targetMonitor}|{webId}");
        }
        else if (card.IsInteractive)
        {
            req = new IpcRequest(IpcCommandType.ApplyInteractivePreset, $"{targetMonitor}|{card.Id}");
        }
        else
        {
            req = new IpcRequest(IpcCommandType.ApplyWallpaper, $"{targetMonitor}|{card.StoredPath}");
        }

        var resp = await SendApplyWithRecoveryAsync(req);
        RecordStatusMessage(resp.Ok ? $"Applied: {card.DisplayName}" : $"Apply failed: {resp.Message}", ActivityTarget.Renderer);
        if (!resp.Ok)
            ShowToast("Apply Failed", resp.Message, ActivitySeverity.Warning);
        _settings = await Task.Run(() => AppSettings.Load(_paths));
        await RefreshStatusOnlyAsync();
        if (DisplaysView.Visibility == Visibility.Visible)
            RefreshDisplaysView();
    }

    private async void OnMakeDynamicCardClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is LibraryCardView card)
            await OpenDynamicStudioAsync(card);
    }

    private async void OnContextMakeDynamicClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView card)
            await OpenDynamicStudioAsync(card);
    }

    private async void OnDetailMakeDynamicClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is not null)
            await OpenDynamicStudioAsync(_detailCard);
    }

    private async Task OpenDynamicStudioAsync(LibraryCardView card)
    {
        if (card.IsFolder || card.IsInteractive || card.IsVideo || card.Id.StartsWith("web:", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(card.StoredPath))
            return;

        var existingRecipe = card.IsDynamic ? _dynamicSceneStore.FindById(card.Id["dyn:".Length..]) : null;
        var entryId = card.IsDynamic ? existingRecipe?.SourceEntryId : card.Id;
        var studio = new DynamicStudioWindow(card.DisplayName, card.StoredPath, entryId, existingRecipe) { Owner = this };

        if (studio.ShowDialog() == true && studio.SavedRecipe is { } saved)
        {
            _dynamicSceneStore.AddOrUpdate(saved);
            var targetMonitor = DisplayTargetCombo.SelectedIndex > 0 ? DisplayTargetCombo.SelectedIndex - 1 : -1;
            var resp = await SendApplyWithRecoveryAsync(new IpcRequest(IpcCommandType.ApplyDynamicScene, $"{targetMonitor}|{saved.Id}"));
            _selectedIds.Clear();
            _selectedIds.Add($"dyn:{saved.Id}");
            RefreshLibraryList();
            RecordStatusMessage(resp.Ok ? $"Saved and applied dynamic scene: {saved.Name}" : $"Saved dynamic scene ({resp.Message})", ActivityTarget.Renderer);
            await RefreshStatusOnlyAsync();
        }
    }

    private void OnRemoveCardClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Button)?.Tag is LibraryCardView card)
            ConfirmAndRemoveCard(card);
    }

    private void ConfirmAndRemoveCard(LibraryCardView card)
    {
        if (card.IsInteractive || card.Id.StartsWith("web:preset_", StringComparison.OrdinalIgnoreCase))
            return;

        if (card.IsDynamic)
        {
            var confirmDyn = MessageBox.Show(
                this,
                $"Remove dynamic scene \"{card.DisplayName}\"?\n\nThe original static image will be preserved.",
                "Confirm Removal",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirmDyn != MessageBoxResult.Yes)
                return;

            _dynamicSceneStore.Remove(card.Id["dyn:".Length..]);
            _selectedIds.Remove(card.Id);
            if (_detailCard?.Id == card.Id) CloseDetailView();
            RefreshLibraryList();
            RecordActivity("Removed dynamic scene", card.DisplayName, ActivitySeverity.Info, ActivityTarget.None);
            return;
        }

        if (card.Id.StartsWith("web:", StringComparison.Ordinal))
        {
            var confirmWeb = MessageBox.Show(
                this,
                $"Remove HTML5 wallpaper \"{card.DisplayName}\" from your library?",
                "Confirm Removal",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirmWeb != MessageBoxResult.Yes)
                return;

            _webWallpaperStore.Remove(card.Id["web:".Length..]);
            _selectedIds.Remove(card.Id);
            if (_detailCard?.Id == card.Id) CloseDetailView();
            RefreshLibraryList();
            RecordActivity("Removed HTML5 wallpaper", card.DisplayName, ActivitySeverity.Info, ActivityTarget.None);
            return;
        }

        var message = card.IsFolder
            ? $"Remove collection \"{card.DisplayName}\" and its {card.FolderCountText.ToLowerInvariant()} from your library?"
            : $"Remove \"{card.DisplayName}\" from your library?\n\nYour original file outside the app remains untouched.";

        var confirm = MessageBox.Show(this, message, "Confirm Removal", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;

        if (card.IsFolder)
        {
            _libraryStore.RemoveFolder(card.DisplayName);
            if (string.Equals(_currentFolder, card.DisplayName, StringComparison.OrdinalIgnoreCase))
                _currentFolder = null;
        }
        else
        {
            _libraryStore.Remove(card.Id);
        }

        _selectedIds.Remove(card.Id);
        if (_detailCard?.Id == card.Id) CloseDetailView();
        RefreshLibraryList();
        RecordActivity("Removed from library", card.DisplayName, ActivitySeverity.Info, ActivityTarget.None);
    }

    private void OnRemoveSelectedClick(object sender, RoutedEventArgs e)
    {
        if (_selectedIds.Count == 0)
            return;

        var removable = _selectedIds.Where(id => !InteractivePresets.All.Any(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))).ToList();
        if (removable.Count == 0)
            return;

        var confirm = MessageBox.Show(
            this,
            $"Remove {removable.Count} selected item(s) from your library?",
            "Remove Selected",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;

        foreach (var id in removable)
        {
            if (id.StartsWith("folder:", StringComparison.OrdinalIgnoreCase))
                _libraryStore.RemoveFolder(id["folder:".Length..]);
            else if (id.StartsWith("dyn:", StringComparison.OrdinalIgnoreCase))
                _dynamicSceneStore.Remove(id["dyn:".Length..]);
            else if (id.StartsWith("web:", StringComparison.OrdinalIgnoreCase) && !id.StartsWith("web:preset_", StringComparison.OrdinalIgnoreCase))
                _webWallpaperStore.Remove(id["web:".Length..]);
            else
                _libraryStore.Remove(id);
        }

        _selectedIds.Clear();
        RefreshLibraryList();
        RecordActivity("Removed selected items", $"{removable.Count} item(s) removed from library.", ActivitySeverity.Info, ActivityTarget.None);
    }

    private void OnClearSelectionClick(object sender, RoutedEventArgs e)
    {
        _selectedIds.Clear();
        RefreshLibraryList();
    }

    // Multi-Monitor Setup View Logic (Image 5)
    private void RefreshDisplaysView()
    {
        _settings = AppSettings.Load(_paths);
        var screens = GetMonitorRects();
        if (_selectedMonitorSlot < 0 || _selectedMonitorSlot >= screens.Count)
            _selectedMonitorSlot = 0;

        var selectedBrush = (Brush)FindResource("SelectedBgBrush");
        var cardBrush = (Brush)FindResource("CardBrush");
        var accentBrush = (Brush)FindResource("GoldBrush");
        var borderBrush = (Brush)FindResource("BorderBrush");

        var cards = new List<MonitorCardView>();
        for (var i = 0; i < screens.Count; i++)
        {
            var (w, h) = screens[i];
            var slot = _settings.MonitorSlots.TryGetValue(i, out var s) ? s : new MonitorSlotConfig { FitMode = _settings.FitMode };
            var activeTitle = ResolveSlotDisplayName(slot);
            var posText = $"Fit: {slot.FitMode} • Offset: ({slot.OffsetX * 100:0}%, {slot.OffsetY * 100:0}%)";
            var slideText = slot.SlideshowEnabled
                ? $"Slideshow: Every {slot.SlideshowIntervalMinutes}m ({slot.SlideshowFilter ?? "All"})"
                : "Slideshow: Off";
            var isSelected = i == _selectedMonitorSlot;
            cards.Add(new MonitorCardView(
                i,
                $"Monitor {i + 1}",
                $"{w} × {h}",
                activeTitle,
                posText,
                slideText,
                isSelected ? accentBrush : borderBrush,
                isSelected ? selectedBrush : cardBrush));
        }

        MonitorCardsList.ItemsSource = cards;
        LoadSelectedMonitorSlotToUi();
    }

    private string ResolveSlotDisplayName(MonitorSlotConfig slot)
    {
        if (string.IsNullOrWhiteSpace(slot.TargetIdOrPath))
        {
            if (!string.IsNullOrWhiteSpace(_settings.ActiveWebWallpaperId))
                return BuiltInWebPresets.All.FirstOrDefault(p => p.Id == _settings.ActiveWebWallpaperId)?.Name ?? _settings.ActiveWebWallpaperId;
            if (!string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath))
                return Path.GetFileName(_settings.ActiveWallpaperPath);
            return "No wallpaper assigned";
        }

        if (slot.Kind == WallpaperKind.Web)
            return BuiltInWebPresets.All.FirstOrDefault(p => p.Id == slot.TargetIdOrPath)?.Name ?? Path.GetFileName(slot.TargetIdOrPath);
        if (slot.Kind == WallpaperKind.Interactive)
            return InteractivePresets.FindById(slot.TargetIdOrPath)?.Name ?? slot.TargetIdOrPath;
        return Path.GetFileName(slot.TargetIdOrPath);
    }

    private void LoadSelectedMonitorSlotToUi()
    {
        _suppressDisplaySync = true;
        try
        {
            var slot = _settings.MonitorSlots.TryGetValue(_selectedMonitorSlot, out var s)
                ? s
                : new MonitorSlotConfig { FitMode = _settings.FitMode };

            SelectedMonitorHeaderText.Text = $"Monitor {_selectedMonitorSlot + 1} — Positioning & Slideshow";
            SlotAssignedTextBox.Text = ResolveSlotDisplayName(slot);
            SlotFitModeCombo.SelectedItem = slot.FitMode;
            SlotOffsetXSlider.Value = Math.Clamp(slot.OffsetX, -1.0, 1.0);
            SlotOffsetYSlider.Value = Math.Clamp(slot.OffsetY, -1.0, 1.0);
            SlotOffsetXText.Text = $"{SlotOffsetXSlider.Value * 100:0}%";
            SlotOffsetYText.Text = $"{SlotOffsetYSlider.Value * 100:0}%";

            SlotSlideshowEnabledBox.IsChecked = slot.SlideshowEnabled;
            SlotSlideshowShuffleBox.IsChecked = slot.SlideshowShuffle;
            SlotSlideshowIntervalBox.Text = Math.Clamp(slot.SlideshowIntervalMinutes, 1, 1440).ToString();

            var filters = new List<string> { "All", "Favorites", "Static", "Video" };
            filters.AddRange(WallpaperMetadataHelper.SmartTags);
            filters.AddRange(_settings.CustomCollections);
            var distinct = filters.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            SlotSlideshowFilterCombo.ItemsSource = distinct;
            var matchIdx = distinct.FindIndex(f => string.Equals(f, slot.SlideshowFilter ?? "All", StringComparison.OrdinalIgnoreCase));
            SlotSlideshowFilterCombo.SelectedIndex = matchIdx >= 0 ? matchIdx : 0;

            DisplayModeSummaryText.Text = DisplayLayoutModeCombo.SelectedIndex switch
            {
                0 => "Wallpaper per display — independent wallpaper, positioning, and slideshow per monitor.",
                1 => "Stretch single wallpaper — span one wallpaper seamlessly across all connected monitors.",
                2 => "Clone single wallpaper — share one decoded stream across all monitors for low RAM/GPU.",
                _ => "Primary display only — render only on your main display to minimize resource usage."
            };
        }
        finally
        {
            _suppressDisplaySync = false;
        }
    }

    private void OnMonitorCardClick(object sender, MouseButtonEventArgs e)
    {
        if ((sender as Border)?.Tag is MonitorCardView card)
        {
            _selectedMonitorSlot = card.MonitorIndex;
            RefreshDisplaysView();
        }
    }

    private void OnDisplayLayoutModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressDisplaySync || !IsLoaded)
            return;

        _settings.MonitorMode = DisplayLayoutModeCombo.SelectedIndex switch
        {
            0 => MultiMonitorMode.PerDisplay,
            1 => MultiMonitorMode.Span,
            2 => MultiMonitorMode.Clone,
            _ => MultiMonitorMode.PrimaryOnly
        };
        LoadSelectedMonitorSlotToUi();
    }

    private void OnSlotOffsetChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        SlotOffsetXText.Text = $"{SlotOffsetXSlider.Value * 100:0}%";
        SlotOffsetYText.Text = $"{SlotOffsetYSlider.Value * 100:0}%";
    }

    private void OnPickWallpaperForMonitorClick(object sender, RoutedEventArgs e)
    {
        var idx = _selectedMonitorSlot + 1;
        if (idx < DisplayTargetCombo.Items.Count)
            DisplayTargetCombo.SelectedIndex = idx;
        NavLibrary.IsChecked = true;
        CloseDetailView();
        RecordActivity("Display target selected", $"Select a wallpaper to apply to Display {idx}.", ActivitySeverity.Info, ActivityTarget.None);
    }

    private async void OnSaveDisplayConfigClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(SlotSlideshowIntervalBox.Text, out var interval))
            interval = 15;

        var slot = _settings.MonitorSlots.TryGetValue(_selectedMonitorSlot, out var existing)
            ? existing
            : new MonitorSlotConfig();

        slot.FitMode = SlotFitModeCombo.SelectedItem is WallpaperFitMode fit ? fit : _settings.FitMode;
        slot.OffsetX = Math.Round(SlotOffsetXSlider.Value, 2);
        slot.OffsetY = Math.Round(SlotOffsetYSlider.Value, 2);
        slot.SlideshowEnabled = SlotSlideshowEnabledBox.IsChecked == true;
        slot.SlideshowShuffle = SlotSlideshowShuffleBox.IsChecked == true;
        slot.SlideshowIntervalMinutes = Math.Clamp(interval, 1, 1440);
        slot.SlideshowFilter = SlotSlideshowFilterCombo.SelectedItem as string ?? "All";

        _settings.MonitorSlots[_selectedMonitorSlot] = slot;
        _settings.MonitorMode = DisplayLayoutModeCombo.SelectedIndex switch
        {
            0 => MultiMonitorMode.PerDisplay,
            1 => MultiMonitorMode.Span,
            2 => MultiMonitorMode.Clone,
            _ => MultiMonitorMode.PrimaryOnly
        };
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        BindSettingsToUi();

        var resp = await SendApplyWithRecoveryAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        RefreshDisplaysView();
        RecordStatusMessage(resp.Ok
            ? $"Saved and applied display configuration for Monitor {_selectedMonitorSlot + 1}."
            : $"Display configuration saved locally ({resp.Message}).", ActivityTarget.Renderer);
    }

    // Custom Collections
    private void OnCreateCollectionClick(object sender, RoutedEventArgs e)
    {
        var name = (NewCollectionNameBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (!_settings.CustomCollections.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            _settings.CustomCollections.Add(name);
            _settings.Save(_paths);
            CustomCollectionsList.ItemsSource = _settings.CustomCollections.ToList();
            CustomCollectionsEmptyText.Visibility = _settings.CustomCollections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            BuildSmartTagsStrip();
            NewCollectionNameBox.Text = string.Empty;
            RecordActivity("Collection created", name, ActivitySeverity.Success, ActivityTarget.Collections);
            ShowToast("Collection Created", $"Created \"{name}\".", ActivitySeverity.Success);
        }
    }

    private void OnOpenSelectedCollectionClick(object sender, RoutedEventArgs e)
    {
        if (CustomCollectionsList.SelectedItem is not string selected)
            return;

        RecordNavigationPoint();
        _activeTagOrCollection = selected;
        _activeQuickCategory = "All";
        NavLibrary.IsChecked = true;
        CloseDetailView();
        UpdateModeButtons();
        BuildSmartTagsStrip();
        RefreshLibraryList();
    }

    private void OnDeleteCollectionClick(object sender, RoutedEventArgs e)
    {
        if (CustomCollectionsList.SelectedItem is not string selected)
            return;

        _settings.CustomCollections.RemoveAll(c => string.Equals(c, selected, StringComparison.OrdinalIgnoreCase));
        foreach (var meta in _settings.ItemMetadata.Values)
            meta.Collections.RemoveAll(c => string.Equals(c, selected, StringComparison.OrdinalIgnoreCase));
        _settings.Save(_paths);

        if (string.Equals(_activeTagOrCollection, selected, StringComparison.OrdinalIgnoreCase))
            _activeTagOrCollection = null;

        CustomCollectionsList.ItemsSource = _settings.CustomCollections.ToList();
        CustomCollectionsEmptyText.Visibility = _settings.CustomCollections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BuildSmartTagsStrip();
        RefreshLibraryList();
        RecordActivity("Collection deleted", selected, ActivitySeverity.Info, ActivityTarget.Collections);
        ShowToast("Collection Deleted", $"Deleted \"{selected}\".", ActivitySeverity.Info);
    }

    private void OnMinimizeWindowClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreWindowClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseWindowClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object? sender, EventArgs e) =>
        RootShellGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);

    private sealed record LibraryCardGroup(
        string Title,
        string CountLabel,
        Brush AccentBrush,
        Visibility HeaderVisibility,
        IReadOnlyList<LibraryCardView> Items);

    private sealed record MonitorCardView(
        int MonitorIndex,
        string Title,
        string ResolutionText,
        string ActiveWallpaperTitle,
        string PositioningSummary,
        string SlideshowSummary,
        Brush CardBorderBrush,
        Brush CardBackground);

    private sealed class LibraryCardView : INotifyPropertyChanged
    {
        private BitmapImage? _thumbnail;

        public LibraryCardView(
            bool IsFolder,
            bool IsInteractive,
            bool IsDynamic,
            bool IsLive,
            string Id,
            string DisplayName,
            string StoredPath,
            bool IsVideo,
            long FileSizeBytes,
            DateTimeOffset ImportedAtUtc,
            string TypeAndResolution,
            string ResolutionAndAspect,
            string TypeBadgeText,
            Brush TypeBadgeBrush,
            string QualityBadgeText,
            Visibility QualityBadgeVisibility,
            string SizeText,
            string ValidationText,
            string SizeAndValidation,
            string ScanTooltip,
            string Description,
            string PrimaryActionText,
            string PlaceholderLabel,
            Visibility FolderHeroVisibility,
            Visibility NonFolderVisibility,
            string FolderCountText,
            Visibility PreviewMenuVisibility,
            Visibility MakeDynamicVisibility,
            Brush ScanDotBrush,
            Brush CardBorderBrush,
            Brush CardBackground,
            ImageSource FavoriteIcon,
            BitmapImage? Thumbnail)
        {
            this.IsFolder = IsFolder;
            this.IsInteractive = IsInteractive;
            this.IsDynamic = IsDynamic;
            this.IsLive = IsLive;
            this.Id = Id;
            this.DisplayName = DisplayName;
            this.StoredPath = StoredPath;
            this.IsVideo = IsVideo;
            this.FileSizeBytes = FileSizeBytes;
            this.ImportedAtUtc = ImportedAtUtc;
            this.TypeAndResolution = TypeAndResolution;
            this.ResolutionAndAspect = ResolutionAndAspect;
            this.TypeBadgeText = TypeBadgeText;
            this.TypeBadgeBrush = TypeBadgeBrush;
            this.QualityBadgeText = QualityBadgeText;
            this.QualityBadgeVisibility = QualityBadgeVisibility;
            this.SizeText = SizeText;
            this.ValidationText = ValidationText;
            this.SizeAndValidation = SizeAndValidation;
            this.ScanTooltip = ScanTooltip;
            this.Description = Description;
            this.PrimaryActionText = PrimaryActionText;
            this.PlaceholderLabel = PlaceholderLabel;
            this.FolderHeroVisibility = FolderHeroVisibility;
            this.NonFolderVisibility = NonFolderVisibility;
            this.FolderCountText = FolderCountText;
            this.PreviewMenuVisibility = PreviewMenuVisibility;
            this.MakeDynamicVisibility = MakeDynamicVisibility;
            this.ScanDotBrush = ScanDotBrush;
            this.CardBorderBrush = CardBorderBrush;
            this.CardBackground = CardBackground;
            this.FavoriteIcon = FavoriteIcon;
            _thumbnail = Thumbnail;
        }

        public bool IsFolder { get; }
        public bool IsInteractive { get; }
        public bool IsDynamic { get; }
        public bool IsLive { get; }
        public string Id { get; }
        public string DisplayName { get; }
        public string StoredPath { get; }
        public bool IsVideo { get; }
        public long FileSizeBytes { get; }
        public DateTimeOffset ImportedAtUtc { get; }
        public string TypeAndResolution { get; }
        public string ResolutionAndAspect { get; }
        public string TypeBadgeText { get; }
        public Brush TypeBadgeBrush { get; }
        public string QualityBadgeText { get; }
        public Visibility QualityBadgeVisibility { get; }
        public string SizeText { get; }
        public string ValidationText { get; }
        public string SizeAndValidation { get; }
        public string ScanTooltip { get; }
        public string Description { get; }
        public string PrimaryActionText { get; }
        public string PlaceholderLabel { get; }
        public Visibility FolderHeroVisibility { get; }
        public Visibility NonFolderVisibility { get; }
        public string FolderCountText { get; }
        public Visibility PreviewMenuVisibility { get; }
        public Visibility MakeDynamicVisibility { get; }
        public Brush ScanDotBrush { get; }
        public Brush CardBorderBrush { get; }
        public Brush CardBackground { get; }
        public ImageSource FavoriteIcon { get; }

        public BitmapImage? Thumbnail
        {
            get => _thumbnail;
            set
            {
                if (!ReferenceEquals(_thumbnail, value))
                {
                    _thumbnail = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Thumbnail)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
