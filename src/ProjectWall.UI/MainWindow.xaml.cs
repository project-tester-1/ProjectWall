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
    private bool _isListView;
    private bool _isImporting;
    private bool _isStartingRenderer;
    private bool _suppressEffectSync;
    private string? _lastSelectedId;
    private IntPtr _smallIconHandle;
    private IntPtr _bigIconHandle;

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
        FitModeCombo.ItemsSource = Enum.GetValues<WallpaperFitMode>();
        FitModeCombo.SelectedItem = _settings.FitMode;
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
        PopulateDisplayTargets(1);
        UpdateViewToggleButtons();
        UpdateModeButtons();

        BindSettingsToUi();

        _dashboardTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _dashboardTimer.Tick += async (_, _) => await RefreshSystemDashboardAsync();

        Loaded += (_, _) =>
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                RefreshLibraryList();
                UpdateLibraryGridColumns();
            });
            _ = EnsureRendererRunningOnStartupAsync();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyWin32TaskbarIcons();
    }

    protected override void OnClosed(EventArgs e)
    {
        _thumbLoadCts?.Cancel();
        _thumbLoadCts?.Dispose();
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

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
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

            _settings.HasAskedClosePreference = true;
            _settings.CloseToTrayOnExit = choice == MessageBoxResult.Yes;
            _settings.Save(_paths);
        }

        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);

        if (!_settings.CloseToTrayOnExit)
        {
            try
            {
                Task.Run(() => IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.Shutdown))).Wait(800);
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

        LibraryView.Visibility = NavLibrary.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CollectionsView.Visibility = NavCollections.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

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
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_selectedIds.Count > 0)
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

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus));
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
        for (var i = 0; i < 8; i++)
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
        var items = new List<string> { "All displays" };
        for (var i = 1; i <= count; i++)
            items.Add($"Display {i}");

        DisplayTargetCombo.ItemsSource = items;
        DisplayTargetCombo.SelectedIndex = prevIndex >= 0 && prevIndex < items.Count ? prevIndex : 0;
    }

    private async Task StartRendererAndWaitAsync()
    {
        var rendererExe = FindCompanionExe("ProjectWall.Renderer", "ProjectWall.Renderer.exe");
        if (rendererExe is null)
        {
            StatusSubtitle.Text = "Renderer missing";
            DashRendererStateBadge.Text = "Error";
            FooterMessageText.Text = "ProjectWall.Renderer.exe not found. Build both projects first.";
            return;
        }

        _isStartingRenderer = true;
        StatusSubtitle.Text = "Starting...";
        DashRendererStateBadge.Text = "Starting";
        StartRendererBtn.IsEnabled = false;
        DashStartBtn.IsEnabled = false;
        Process.Start(new ProcessStartInfo { FileName = rendererExe, UseShellExecute = false });

        try
        {
            for (var attempt = 0; attempt < 16; attempt++)
            {
                await Task.Delay(350);
                var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus));
                if (resp.Ok)
                {
                    UpdateRendererStatusUi(resp);
                    await RefreshDisplayTargetsAsync();
                    await RefreshSystemDashboardAsync();
                    return;
                }
            }

            UpdateRendererStatusUi(new IpcResponse(false, "Offline"));
        }
        finally
        {
            _isStartingRenderer = false;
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
            for (var i = 0; i < 8; i++)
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
        FooterMessageText.Text = "Renderer stopped.";
    }

    private async void OnRefreshDashboardClick(object sender, RoutedEventArgs e) => await RefreshSystemDashboardAsync();

    private void OnOpenLogsFolderClick(object sender, RoutedEventArgs e)
    {
        _paths.EnsureDirectoriesExist();
        Process.Start(new ProcessStartInfo { FileName = _paths.LogsDir, UseShellExecute = true });
    }

    private async Task RefreshSystemDashboardAsync()
    {
        var ownProcs = FindOwnRendererProcesses();
        var isProcessRunning = ownProcs.Count > 0;
        foreach (var p in ownProcs) p.Dispose();

        var diagResp = isProcessRunning
            ? await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetDiagnostics))
            : new IpcResponse(false, "Stopped");

        if (_isStartingRenderer)
        {
            DashRendererStateBadge.Text = "Starting";
            DashRendererStateBadge.Foreground = (Brush)FindResource("WarningBrush");
        }
        else if (!isProcessRunning)
        {
            DashRendererStateBadge.Text = "Stopped";
            DashRendererStateBadge.Foreground = (Brush)FindResource("SecondaryTextBrush");
            DashActiveWallpaperText.Text = "Active wallpaper: None";
            DashRendererPerfText.Text = "Memory: — • FPS cap: — • Physics: —";
            DashRendererErrorText.Text = "Last error: None";
            DashStartBtn.IsEnabled = true;
            DashStopBtn.IsEnabled = false;
            DashPauseBtn.IsEnabled = false;
        }
        else if (!diagResp.Ok)
        {
            DashRendererStateBadge.Text = "Unresponsive";
            DashRendererStateBadge.Foreground = (Brush)FindResource("DangerTextBrush");
            DashStartBtn.IsEnabled = false;
            DashStopBtn.IsEnabled = true;
            DashPauseBtn.IsEnabled = false;
        }
        else
        {
            var diag = JsonSerializer.Deserialize<RendererDiagnostics>(diagResp.Message);
            if (diag is not null)
            {
                DashRendererStateBadge.Text = diag.State;
                DashRendererStateBadge.Foreground = diag.State switch
                {
                    "Error" => (Brush)FindResource("ErrorBrush"),
                    "Paused" => (Brush)FindResource("WarningBrush"),
                    _ => (Brush)FindResource("SuccessBrush")
                };
                DashActiveWallpaperText.Text = $"Active wallpaper: {diag.ActiveWallpaper}";
                DashRendererPerfText.Text = $"Memory: {diag.WorkingSetMb:0.0} MB • FPS cap: {diag.FpsCap} • Physics: {(diag.PhysicsEnabled ? "On" : "Off")}";
                DashRendererErrorText.Text = $"Last error: {diag.LastError}";
                DashStartBtn.IsEnabled = false;
                DashStopBtn.IsEnabled = true;
                DashPauseBtn.IsEnabled = diag.State is "Running" or "Paused";
                DashPauseBtn.Content = diag.State == "Paused" ? "Resume" : "Pause";
            }
        }

        _libraryStore.Load();
        var entries = _libraryStore.Entries;
        var withResolution = entries.Count(e => e.Width > 0 && e.Height > 0);
        var quarantineCount = Directory.Exists(_paths.QuarantineDir)
            ? Directory.GetFiles(_paths.QuarantineDir, "*.quarantine").Length
            : 0;

        DashValidatedCountText.Text = $"Validated in library: {entries.Count}";
        DashRejectedCountText.Text = $"Quarantined / rejected: {quarantineCount}";
        DashMetadataText.Text = $"Cached image dimensions: {withResolution}/{entries.Count}";

        var cleanCount = entries.Count(e => e.ScanOutcome == AvScanOutcome.Clean);
        var unscannedCount = entries.Count(e => e.ScanOutcome == AvScanOutcome.ScannerUnavailable);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var defenderExists = File.Exists(Path.Combine(programFiles, "Windows Defender", "MpCmdRun.exe"));

        DashDefenderStatusText.Text = defenderExists
            ? "Defender scanner: Available (Windows Defender CLI)"
            : "Defender scanner: Unavailable — imports are not antivirus-scanned";
        DashScanBreakdownText.Text = $"Scan summary: {cleanCount} Clean • {unscannedCount} Unscanned • {quarantineCount} Quarantined";

        var logPath = Path.Combine(_paths.LogsDir, "security.log");
        if (File.Exists(logPath))
        {
            var recent = File.ReadLines(logPath).TakeLast(4).Reverse().ToList();
            DashImportActivityText.Text = recent.Count > 0 ? string.Join(Environment.NewLine, recent) : "No recent import events.";
            var warnings = File.ReadLines(logPath)
                .Where(l => !l.Contains("outcome=Clean", StringComparison.Ordinal))
                .TakeLast(4)
                .Reverse()
                .ToList();
            DashSecurityWarningsText.Text = warnings.Count > 0 ? string.Join(Environment.NewLine, warnings) : "No security warnings recorded.";
        }
        else
        {
            DashImportActivityText.Text = "No recent import events.";
            DashSecurityWarningsText.Text = "No security warnings recorded.";
        }

        var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        DashAppVersionText.Text = $"Version: {ver}";
        DashStoragePathText.Text = $"Data folder: {_paths.DataRoot}";
        DashLogsPathText.Text = $"Logs folder: {_paths.LogsDir}";
    }

    private void UpdateRendererStatusUi(IpcResponse resp)
    {
        if (resp.Ok)
        {
            var msg = resp.Message;
            if (string.Equals(msg, "Static", StringComparison.OrdinalIgnoreCase))
            {
                StatusSubtitle.Text = "Running (static)";
                RendererDot.Fill = (Brush)FindResource("SuccessBrush");
                PauseToggleBtn.Content = "Static";
                PauseToggleBtn.ToolTip = "No live playback active (static wallpaper)";
                PauseToggleBtn.IsEnabled = false;
            }
            else if (string.Equals(msg, "Paused", StringComparison.OrdinalIgnoreCase))
            {
                StatusSubtitle.Text = "Paused";
                RendererDot.Fill = (Brush)FindResource("WarningBrush");
                PauseToggleBtn.Content = "Resume";
                PauseToggleBtn.ToolTip = "Resume live wallpaper playback";
                PauseToggleBtn.IsEnabled = true;
            }
            else if (string.Equals(msg, "SafeFallback", StringComparison.OrdinalIgnoreCase))
            {
                StatusSubtitle.Text = "Error (safe fallback)";
                RendererDot.Fill = (Brush)FindResource("ErrorBrush");
                PauseToggleBtn.Content = "Pause";
                PauseToggleBtn.IsEnabled = false;
            }
            else
            {
                StatusSubtitle.Text = "Running";
                RendererDot.Fill = (Brush)FindResource("SuccessBrush");
                PauseToggleBtn.Content = "Pause";
                PauseToggleBtn.ToolTip = "Pause live wallpaper playback";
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
            RendererDot.Fill = isRunning
                ? (Brush)FindResource("DangerTextBrush")
                : (Brush)FindResource("SecondaryTextBrush");
            PauseToggleBtn.Content = "Pause";
            PauseToggleBtn.ToolTip = isRunning ? "Renderer is unresponsive" : "Renderer is stopped";
            PauseToggleBtn.IsEnabled = false;
            StartRendererBtn.IsEnabled = !isRunning && !_isStartingRenderer;
        }
    }

    private void BindSettingsToUi()
    {
        FpsCapBox.Text = _settings.FpsCap.ToString();
        RamLimitBox.Text = _settings.WatchdogRamLimitMb.ToString();
        CpuPauseBox.Text = _settings.CpuPausePercent.ToString("0");
        CpuResumeBox.Text = _settings.CpuResumePercent.ToString("0");
        GpuPauseBox.Text = _settings.GpuPausePercent.ToString("0");
        GpuResumeBox.Text = _settings.GpuResumePercent.ToString("0");
        PhysicsEnabledBox.IsChecked = _settings.DesktopPhysicsEnabled;
        ShowDesktopIconsBox.IsChecked = _settings.ShowDesktopIcons;
        DesktopIconsToggleBtn.Content = _settings.ShowDesktopIcons ? "Hide Icons" : "Show Icons";
        PauseOnBatteryBox.IsChecked = _settings.PauseOnBattery;
        StartWithWindowsBox.IsChecked = _settings.StartWithWindows;
        CloseToTrayBox.IsChecked = _settings.CloseToTrayOnExit;
        AllowUnscannedImportsBox.IsChecked = _settings.AllowUnscannedImports;
        MonitorModeCombo.SelectedItem = _settings.MonitorMode;
        PlaylistEnabledBox.IsChecked = _settings.PlaylistEnabled;
        PlaylistShuffleBox.IsChecked = _settings.PlaylistShuffle;
        PlaylistIntervalBox.Text = _settings.PlaylistIntervalMinutes.ToString();

        RefreshWatchedFoldersUi();

        StorageModeText.Text = _paths.IsPortable
            ? "Storage mode: Portable (./data/ — zero registry writes)"
            : "Storage mode: Per-user (%LOCALAPPDATA%\\ProjectWall)";
    }

    private void RefreshWatchedFoldersUi()
    {
        WatchedFoldersList.ItemsSource = _settings.WatchedFolders.ToList();
        WatchedFoldersEmptyText.Visibility = _settings.WatchedFolders.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        RemoveWatchFolderBtn.IsEnabled = WatchedFoldersList.SelectedItem is not null;
    }

    private void OnWatchedFolderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RemoveWatchFolderBtn.IsEnabled = WatchedFoldersList.SelectedItem is not null;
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
        var query = _searchQuery.Trim();

        List<LibraryCardView> cards;

        if (_currentFolder is not null)
        {
            BackToRootBtn.Visibility = Visibility.Visible;
            LibraryTitleText.Text = $"Media Library  ›  {_currentFolder}";

            var items = _libraryStore.Entries
                .Where(e => string.Equals(e.FolderName, _currentFolder, StringComparison.OrdinalIgnoreCase))
                .Where(MatchesFilter)
                .Where(e => string.IsNullOrEmpty(query) || e.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(e => CreateFileCard(e, borderBrush, accentBrush, cardBrush, selectedBrush, successBrush, warningBrush, errorBrush));

            cards = SortCards(items).ToList();
        }
        else
        {
            BackToRootBtn.Visibility = Visibility.Collapsed;
            LibraryTitleText.Text = "Media Library";

            var folderCards = _mediaFilter == MediaTypeFilter.All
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
                            Id: $"folder:{g.Key}",
                            DisplayName: g.Key,
                            StoredPath: string.Empty,
                            IsVideo: false,
                            FileSizeBytes: totalSize,
                            ImportedAtUtc: latest,
                            TypeAndResolution: $"Collection • {g.Count()} item(s)",
                            SizeText: FormatBytes(totalSize),
                            ValidationText: "Verified",
                            SizeAndValidation: $"{FormatBytes(totalSize)} • Verified",
                            ScanTooltip: "Imported folder collection",
                            PrimaryActionText: "Open",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Visible,
                            FolderCountText: $"{g.Count()} ITEMS",
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            DynamicBadgeVisibility: Visibility.Collapsed,
                            ScanDotBrush: successBrush,
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            Thumbnail: null);
                    })
                : [];

            var interactiveCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Interactive or MediaTypeFilter.LiveGroup or MediaTypeFilter.TurboGroup)
                ? InteractivePresets.All
                    .Where(p => string.IsNullOrEmpty(query) || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(p =>
                    {
                        var isSelected = _selectedIds.Contains(p.Id);
                        var previewPath = Path.Combine(_paths.ThumbnailsDir, $"interactive_{p.Id}_v3.png");
                        var thumb = LoadThumbnail(previewPath, false);
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: true,
                            IsDynamic: false,
                            Id: p.Id,
                            DisplayName: p.Name,
                            StoredPath: string.Empty,
                            IsVideo: false,
                            FileSizeBytes: 0,
                            ImportedAtUtc: DateTimeOffset.UtcNow,
                            TypeAndResolution: "Interactive • GPU Shader",
                            SizeText: "Built-in",
                            ValidationText: "INTERACTIVE",
                            SizeAndValidation: "GPU Shader • INTERACTIVE",
                            ScanTooltip: p.Description,
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            DynamicBadgeVisibility: Visibility.Collapsed,
                            ScanDotBrush: (Brush)FindResource("GoldBrush"),
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            Thumbnail: thumb);
                    })
                : [];

            var dynamicCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Dynamic or MediaTypeFilter.LiveGroup or MediaTypeFilter.TurboGroup)
                ? _dynamicSceneStore.Recipes
                    .Where(r => _mediaFilter != MediaTypeFilter.TurboGroup || _settings.TurboMode || r.QualityProfile is RenderQualityProfile.Turbo or RenderQualityProfile.Low)
                    .Where(r => string.IsNullOrEmpty(query) || r.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(r =>
                    {
                        var cardId = $"dyn:{r.Id}";
                        var isSelected = _selectedIds.Contains(cardId);
                        var thumb = File.Exists(r.SourceImagePath) ? LoadThumbnail(r.SourceImagePath, false) : null;
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: false,
                            IsDynamic: true,
                            Id: cardId,
                            DisplayName: r.Name,
                            StoredPath: r.SourceImagePath,
                            IsVideo: false,
                            FileSizeBytes: 0,
                            ImportedAtUtc: r.CreatedAtUtc,
                            TypeAndResolution: $"Dynamic • {r.PresetStyle}",
                            SizeText: "Recipe",
                            ValidationText: "DYNAMIC",
                            SizeAndValidation: $"{r.PresetStyle} • DYNAMIC",
                            ScanTooltip: $"Dynamic scene based on {Path.GetFileName(r.SourceImagePath)}",
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Visible,
                            DynamicBadgeVisibility: Visibility.Visible,
                            ScanDotBrush: (Brush)FindResource("GoldBrush"),
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            Thumbnail: thumb);
                    })
                : [];

            var webCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Web or MediaTypeFilter.LiveGroup)
                ? _webWallpaperStore.Entries
                    .Where(w => string.IsNullOrEmpty(query) || w.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(w =>
                    {
                        var cardId = $"web:{w.Id}";
                        var isSelected = _selectedIds.Contains(cardId);
                        var thumb = !string.IsNullOrWhiteSpace(w.PreviewImagePath) && File.Exists(w.PreviewImagePath)
                            ? LoadThumbnail(w.PreviewImagePath, false)
                            : null;
                        var scanLabel = w.ScanOutcome == AvScanOutcome.Clean ? "Clean" : "Unscanned";
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: false,
                            IsDynamic: false,
                            Id: cardId,
                            DisplayName: w.Name,
                            StoredPath: w.RootDir,
                            IsVideo: false,
                            FileSizeBytes: w.TotalSizeBytes,
                            ImportedAtUtc: w.ImportedAtUtc,
                            TypeAndResolution: $"HTML5 Web • {w.FileCount} files",
                            SizeText: FormatBytes(w.TotalSizeBytes),
                            ValidationText: scanLabel,
                            SizeAndValidation: $"{FormatBytes(w.TotalSizeBytes)} • {scanLabel}",
                            ScanTooltip: w.ScanNote,
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: thumb is null ? "HTML5" : string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            DynamicBadgeVisibility: Visibility.Collapsed,
                            ScanDotBrush: w.ScanOutcome == AvScanOutcome.Clean ? successBrush : warningBrush,
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            Thumbnail: thumb);
                    })
                : [];

            var builtInWebCards = (_mediaFilter is MediaTypeFilter.All or MediaTypeFilter.Web or MediaTypeFilter.LiveGroup or MediaTypeFilter.TurboGroup)
                ? BuiltInWebPresets.All
                    .Where(p => string.IsNullOrEmpty(query) || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Select(p =>
                    {
                        var cardId = $"web:{p.Id}";
                        var isSelected = _selectedIds.Contains(cardId);
                        var previewPath = Path.Combine(_paths.ThumbnailsDir, $"interactive_{p.Id}_v3.png");
                        var thumb = LoadThumbnail(previewPath, false);
                        return new LibraryCardView(
                            IsFolder: false,
                            IsInteractive: false,
                            IsDynamic: false,
                            Id: cardId,
                            DisplayName: p.Name,
                            StoredPath: string.Empty,
                            IsVideo: false,
                            FileSizeBytes: 0,
                            ImportedAtUtc: DateTimeOffset.UtcNow,
                            TypeAndResolution: "Interactive • HTML5",
                            SizeText: "Built-in",
                            ValidationText: "INTERACTIVE",
                            SizeAndValidation: "HTML5 • INTERACTIVE",
                            ScanTooltip: p.Description,
                            PrimaryActionText: "Set as Wallpaper",
                            PlaceholderLabel: string.Empty,
                            FolderHeroVisibility: Visibility.Collapsed,
                            FolderCountText: string.Empty,
                            PreviewMenuVisibility: Visibility.Collapsed,
                            MakeDynamicVisibility: Visibility.Collapsed,
                            DynamicBadgeVisibility: Visibility.Collapsed,
                            ScanDotBrush: (Brush)FindResource("GoldBrush"),
                            CardBorderBrush: isSelected ? accentBrush : borderBrush,
                            CardBackground: isSelected ? selectedBrush : cardBrush,
                            Thumbnail: thumb);
                    })
                : [];

            var looseCards = _libraryStore.Entries
                .Where(e => string.IsNullOrWhiteSpace(e.FolderName))
                .Where(MatchesFilter)
                .Where(e => string.IsNullOrEmpty(query) || e.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(e => CreateFileCard(e, borderBrush, accentBrush, cardBrush, selectedBrush, successBrush, warningBrush, errorBrush));

            cards = SortCards(folderCards).Concat(dynamicCards).Concat(webCards).Concat(builtInWebCards).Concat(interactiveCards).Concat(SortCards(looseCards)).ToList();
        }

        LibraryGridControl.ItemsSource = _isListView ? null : cards;
        LibraryListControl.ItemsSource = _isListView ? cards : null;
        LibraryGridControl.Visibility = _isListView ? Visibility.Collapsed : Visibility.Visible;
        LibraryListControl.Visibility = _isListView ? Visibility.Visible : Visibility.Collapsed;

        LibraryCountText.Text = $"{cards.Count} item(s)";
        UpdateEmptyState(cards.Count == 0, query);
        UpdateSelectionBar();
        UpdateDetailsPanel(cards);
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
        var cols = Math.Max(1, (int)Math.Floor((available + 12.0) / 240.0));
        if (GridColumns != cols)
            GridColumns = cols;
    }

    private void UpdateDetailsPanel(IReadOnlyList<LibraryCardView> cards)
    {
        var prevVisibility = DetailsPanel.Visibility;
        if (_selectedIds.Count != 1)
        {
            DetailsPanel.Visibility = Visibility.Collapsed;
            if (prevVisibility != DetailsPanel.Visibility)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateLibraryGridColumns());
            return;
        }

        var selectedId = _selectedIds.First();
        var card = cards.FirstOrDefault(c => string.Equals(c.Id, selectedId, StringComparison.OrdinalIgnoreCase));
        if (card is null)
        {
            DetailsPanel.Visibility = Visibility.Collapsed;
            if (prevVisibility != DetailsPanel.Visibility)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateLibraryGridColumns());
            return;
        }

        DetailsPanel.Visibility = Visibility.Visible;
        if (prevVisibility != DetailsPanel.Visibility)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateLibraryGridColumns());
        DetailThumbnail.Source = card.Thumbnail;
        DetailPlaceholder.Text = card.Thumbnail is null ? card.PlaceholderLabel : string.Empty;
        DetailNameText.Text = card.DisplayName;
        DetailTypeText.Text = card.TypeAndResolution;
        DetailSizeText.Text = $"Size: {card.SizeText}";
        DetailDateText.Text = $"Added: {card.ImportedAtUtc.LocalDateTime:g}";
        DetailScanText.Text = $"Status: {card.ScanTooltip}";
        DetailPrimaryBtn.Content = card.PrimaryActionText;
        DetailPreviewBtn.Visibility = card.PreviewMenuVisibility;
        DetailMakeDynamicBtn.Visibility = card.MakeDynamicVisibility;
        DetailRemoveBtn.Visibility = card.IsInteractive ? Visibility.Collapsed : Visibility.Visible;
        InteractiveControlsPanel.Visibility = card.IsInteractive ? Visibility.Visible : Visibility.Collapsed;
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
                InteractiveStylePanel.Visibility = card.Id is "liquid_aurora"
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                InteractiveStyleCombo.SelectedIndex = Math.Clamp(_settings.InteractiveStyleIndex, 0, 5);
            }
            finally
            {
                _suppressEffectSync = false;
            }
        }
        else
        {
            InteractiveDifficultyPanel.Visibility = Visibility.Collapsed;
            InteractiveStylePanel.Visibility = Visibility.Collapsed;
        }
        DetailsPanel.Tag = card;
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
        if (DetailsPanel.Tag is LibraryCardView card)
            await ApplyCardAsync(card);
    }

    private void OnDetailPreviewClick(object sender, RoutedEventArgs e)
    {
        if (DetailsPanel.Tag is LibraryCardView { IsFolder: false } card)
            OpenPreview(card);
    }

    private void OnDetailRemoveClick(object sender, RoutedEventArgs e)
    {
        if (DetailsPanel.Tag is LibraryCardView card)
            ConfirmAndRemoveCard(card);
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
        Brush errorBrush)
    {
        var sizeBytes = ResolveSizeBytes(e);
        var sizeText = FormatBytes(sizeBytes);
        var isAnimated = !e.IsVideo && (e.Kind == WallpaperKind.AnimatedImage || WallpaperValidator.DetectWallpaperKind(e.StoredPath) == WallpaperKind.AnimatedImage);
        var kind = e.IsVideo ? "Video" : (isAnimated ? "Animated" : "Image");
        var resText = e.Width > 0 && e.Height > 0
            ? $"{e.Width} × {e.Height}"
            : (File.Exists(e.StoredPath) ? FormatLazyDimensions(e.StoredPath, e.IsVideo) : "Local");

        var (scanLabel, scanTip, scanBrush) = e.ScanOutcome switch
        {
            AvScanOutcome.Clean => ("Clean", "Scanned locally with Windows Defender (no threats detected).", successBrush),
            AvScanOutcome.ThreatQuarantined => ("Quarantined", "Blocked and quarantined by local antivirus.", errorBrush),
            _ => ("Unscanned", "Local antivirus scanner was unavailable; file was not scanned.", warningBrush)
        };

        var isSelected = _selectedIds.Contains(e.Id);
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
            thumb = LoadThumbnail(e.StoredPath, false);
        }

        return new LibraryCardView(
            IsFolder: false,
            IsInteractive: false,
            IsDynamic: false,
            Id: e.Id,
            DisplayName: e.DisplayName,
            StoredPath: e.StoredPath,
            IsVideo: e.IsVideo,
            FileSizeBytes: sizeBytes,
            ImportedAtUtc: e.ImportedAtUtc,
            TypeAndResolution: $"{kind} • {resText}",
            SizeText: sizeText,
            ValidationText: scanLabel,
            SizeAndValidation: $"{sizeText} • {scanLabel}",
            ScanTooltip: scanTip,
            PrimaryActionText: "Set as Wallpaper",
            PlaceholderLabel: thumb is null && e.IsVideo ? "Video" : string.Empty,
            FolderHeroVisibility: Visibility.Collapsed,
            FolderCountText: string.Empty,
            PreviewMenuVisibility: Visibility.Visible,
            MakeDynamicVisibility: !e.IsVideo && !isAnimated ? Visibility.Visible : Visibility.Collapsed,
            DynamicBadgeVisibility: Visibility.Collapsed,
            ScanDotBrush: scanBrush,
            CardBorderBrush: isSelected ? accentBrush : borderBrush,
            CardBackground: isSelected ? selectedBrush : cardBrush,
            Thumbnail: thumb);
    }

    private static string FormatLazyDimensions(string path, bool isVideo)
    {
        var (w, h) = isVideo
            ? VideoThumbnailHelper.TryGetVideoDimensions(path)
            : WallpaperImporter.TryReadImageDimensions(path);
        return w > 0 && h > 0 ? $"{w} × {h}" : "Local";
    }

    private void UpdateEmptyState(bool isEmpty, string query)
    {
        LibraryEmptyState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (!isEmpty)
            return;

        if (!string.IsNullOrEmpty(query))
        {
            EmptyStateTitle.Text = "No matching media";
            EmptyStateBody.Text = $"No items match \"{query}\". Clear your search or filter to see more.";
        }
        else if (_currentFolder is not null)
        {
            EmptyStateTitle.Text = "Collection is empty";
            EmptyStateBody.Text = "Add media into this collection or return to the main library.";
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

    private void QueueMissingThumbnails(List<LibraryCardView> cards)
    {
        _thumbLoadCts?.Cancel();
        _thumbLoadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _thumbLoadCts = cts;
        var token = cts.Token;

        var pending = new List<(LibraryCardView Card, string Path)>();
        foreach (var card in cards)
        {
            if (card.Thumbnail is not null || card.IsFolder)
                continue;

            string? path = null;
            if (card.IsInteractive)
                path = $"interactive:{card.Id}";
            else if (card.Id.StartsWith("web:preset_", StringComparison.OrdinalIgnoreCase))
                path = $"interactive:{card.Id["web:".Length..]}";
            else if (card.Id.StartsWith("web:", StringComparison.Ordinal))
                path = _webWallpaperStore.FindById(card.Id["web:".Length..])?.PreviewImagePath;
            else if (card.IsVideo)
                path = Path.Combine(_paths.ThumbnailsDir, $"{card.Id}.png");
            else
                path = card.StoredPath;

            if (!string.IsNullOrWhiteSpace(path))
                pending.Add((card, path));
        }

        if (pending.Count == 0)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Parallel.ForEachAsync(
                    pending,
                    new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token },
                    (item, ct) =>
                    {
                        if (ct.IsCancellationRequested)
                            return ValueTask.CompletedTask;

                        var resolvedPath = item.Path.StartsWith("interactive:", StringComparison.Ordinal)
                            ? InteractivePreviewGenerator.EnsurePreviewPng(_paths.ThumbnailsDir, item.Path["interactive:".Length..])
                            : item.Path;

                        var bmp = _thumbCache.GetOrAdd(resolvedPath, static p => DecodeFrozenThumbnail(p));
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

    private static BitmapImage? DecodeFrozenThumbnail(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 240;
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

        if (e.ClickCount == 2)
        {
            if (card.IsFolder)
            {
                _currentFolder = card.DisplayName;
                _selectedIds.Clear();
                RefreshLibraryList();
            }
            else
            {
                OpenPreview(card);
            }
            return;
        }

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (!_selectedIds.Remove(card.Id))
                _selectedIds.Add(card.Id);
            _lastSelectedId = card.Id;
        }
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && _lastSelectedId is not null)
        {
            var currentList = (_isListView ? LibraryListControl.ItemsSource : LibraryGridControl.ItemsSource) as IList<LibraryCardView>;
            if (currentList is not null)
            {
                var idxA = currentList.ToList().FindIndex(c => c.Id == _lastSelectedId);
                var idxB = currentList.ToList().FindIndex(c => c.Id == card.Id);
                if (idxA >= 0 && idxB >= 0)
                {
                    var min = Math.Min(idxA, idxB);
                    var max = Math.Max(idxA, idxB);
                    for (var i = min; i <= max; i++)
                        _selectedIds.Add(currentList[i].Id);
                }
            }
        }
        else
        {
            _selectedIds.Clear();
            _selectedIds.Add(card.Id);
            _lastSelectedId = card.Id;
        }

        RefreshLibraryList();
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

    private void OnCategoryModeClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string tag)
            return;

        MediaFilterCombo.SelectedIndex = tag switch
        {
            "Live" => 7,
            "Static" => 1,
            "Turbo" => 8,
            _ => 0
        };
    }

    private async void OnToggleTurboModeClick(object sender, RoutedEventArgs e)
    {
        _settings.TurboMode = !_settings.TurboMode;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        UpdateModeButtons();

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        FooterMessageText.Text = _settings.TurboMode
            ? (resp.Ok ? "Turbo Engine enabled (55% render scale, 24 FPS cap)." : "Turbo Engine enabled.")
            : (resp.Ok ? "Turbo Engine disabled (standard quality)." : "Turbo Engine disabled.");

        if (_mediaFilter == MediaTypeFilter.TurboGroup)
            RefreshLibraryList();
    }

    private void UpdateModeButtons()
    {
        var defaultBtnStyle = (Style)FindResource(typeof(Button));
        var primaryBtnStyle = (Style)FindResource("PrimaryButtonStyle");
        var goldBtnStyle = (Style)FindResource("GoldButtonStyle");

        ModeAllBtn.Style = _mediaFilter == MediaTypeFilter.All ? primaryBtnStyle : defaultBtnStyle;
        ModeLiveBtn.Style = _mediaFilter == MediaTypeFilter.LiveGroup ? primaryBtnStyle : defaultBtnStyle;
        ModeStaticBtn.Style = _mediaFilter == MediaTypeFilter.Images ? primaryBtnStyle : defaultBtnStyle;
        ModeTurboBtn.Style = _mediaFilter == MediaTypeFilter.TurboGroup ? primaryBtnStyle : defaultBtnStyle;

        TurboModeToggleBtn.Content = _settings.TurboMode ? "TURBO: ON" : "TURBO: OFF";
        TurboModeToggleBtn.Style = _settings.TurboMode ? goldBtnStyle : defaultBtnStyle;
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

    private async void OnFitModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || FitModeCombo.SelectedItem is not WallpaperFitMode mode)
            return;

        _settings.FitMode = mode;
        _settings.Save(_paths);
        var reloadResp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        if (!reloadResp.Ok)
        {
            FooterMessageText.Text = $"Scaling saved locally ({mode}); renderer offline.";
            return;
        }

        if (!string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath) && File.Exists(_settings.ActiveWallpaperPath))
        {
            var targetMonitor = DisplayTargetCombo.SelectedIndex > 0 ? DisplayTargetCombo.SelectedIndex - 1 : -1;
            var applyResp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyWallpaper, $"{targetMonitor}|{_settings.ActiveWallpaperPath}"));
            FooterMessageText.Text = applyResp.Ok ? $"Scaling mode set to {mode}." : applyResp.Message;
            return;
        }

        FooterMessageText.Text = $"Scaling mode set to {mode}.";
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

        FooterMessageText.Text = resp.Ok
            ? resp.Message
            : (nextShow ? "Desktop icons shown." : "Desktop icons hidden.");
    }

    private void OnGridViewClick(object sender, RoutedEventArgs e)
    {
        _isListView = false;
        UpdateViewToggleButtons();
        RefreshLibraryList();
    }

    private void OnListViewClick(object sender, RoutedEventArgs e)
    {
        _isListView = true;
        UpdateViewToggleButtons();
        RefreshLibraryList();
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
        var primary = (Style)FindResource("PrimaryButtonStyle");
        var secondary = (Style)FindResource(typeof(Button));
        GridViewBtn.Style = _isListView ? secondary : primary;
        ListViewBtn.Style = _isListView ? primary : secondary;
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
        FooterMessageText.Text = resp.Ok ? $"Playback: {resp.Message}" : resp.Message;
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
            FooterMessageText.Text = result.Message;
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
            FooterMessageText.Text = summary;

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
            OpenPreview(card);
    }

    private void OnContextRemoveClick(object sender, RoutedEventArgs e)
    {
        if ((sender as MenuItem)?.Tag is LibraryCardView card)
            ConfirmAndRemoveCard(card);
    }

    private async Task ApplyCardAsync(LibraryCardView card)
    {
        if (card.IsFolder)
        {
            _currentFolder = card.DisplayName;
            _selectedIds.Clear();
            RefreshLibraryList();
            return;
        }

        var targetMonitor = DisplayTargetCombo.SelectedIndex > 0 ? DisplayTargetCombo.SelectedIndex - 1 : -1;
        IpcResponse resp;
        if (card.IsDynamic)
        {
            var sceneId = card.Id["dyn:".Length..];
            var dynPayload = $"{targetMonitor}|{sceneId}";
            resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyDynamicScene, dynPayload));
        }
        else if (card.Id.StartsWith("web:", StringComparison.Ordinal))
        {
            var webId = card.Id["web:".Length..];
            var webPayload = $"{targetMonitor}|{webId}";
            resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyWebWallpaper, webPayload));
        }
        else if (card.IsInteractive)
        {
            var presetPayload = $"{targetMonitor}|{card.Id}";
            resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyInteractivePreset, presetPayload));
        }
        else
        {
            var payload = $"{targetMonitor}|{card.StoredPath}";
            resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyWallpaper, payload));
        }
        FooterMessageText.Text = resp.Ok ? $"Applied: {card.DisplayName}" : resp.Message;
        await RefreshStatusOnlyAsync();
    }

    private async void OnMakeDynamicCardClick(object sender, RoutedEventArgs e)
    {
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
        if (DetailsPanel.Tag is LibraryCardView card)
            await OpenDynamicStudioAsync(card);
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
            var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyDynamicScene, $"{targetMonitor}|{saved.Id}"));
            _selectedIds.Clear();
            _selectedIds.Add($"dyn:{saved.Id}");
            RefreshLibraryList();
            FooterMessageText.Text = resp.Ok ? $"Saved and applied dynamic scene: {saved.Name}" : $"Saved dynamic scene ({resp.Message})";
            await RefreshStatusOnlyAsync();
        }
    }

    private void OnRemoveCardClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is LibraryCardView card)
            ConfirmAndRemoveCard(card);
    }

    private void ConfirmAndRemoveCard(LibraryCardView card)
    {
        if (card.IsInteractive)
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
            RefreshLibraryList();
            FooterMessageText.Text = $"Removed dynamic scene \"{card.DisplayName}\".";
            return;
        }

        if (card.Id.StartsWith("web:preset_", StringComparison.OrdinalIgnoreCase))
            return;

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
            RefreshLibraryList();
            FooterMessageText.Text = $"Removed HTML5 wallpaper \"{card.DisplayName}\".";
            return;
        }

        var targetDesc = card.IsFolder
            ? $"Remove collection \"{card.DisplayName}\" from your library?\n\nYour original files on disk will be preserved."
            : $"Remove \"{card.DisplayName}\" from your library?\n\nYour original file on disk will be preserved.";

        var confirm = MessageBox.Show(this, targetDesc, "Confirm Removal", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;

        if (card.IsFolder)
            _libraryStore.RemoveFolder(card.DisplayName);
        else
            _libraryStore.Remove(card.Id);

        _selectedIds.Remove(card.Id);
        RefreshLibraryList();
        FooterMessageText.Text = $"Removed \"{card.DisplayName}\" from library.";
    }

    private void OnRemoveSelectedClick(object sender, RoutedEventArgs e)
    {
        if (_selectedIds.Count == 0)
            return;

        var confirm = MessageBox.Show(
            this,
            $"Remove {_selectedIds.Count} selected item(s) from your library?\n\nOriginal files on disk will be preserved.",
            "Confirm Removal",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        foreach (var id in _selectedIds.ToList())
        {
            if (id.StartsWith("dyn:", StringComparison.Ordinal))
                _dynamicSceneStore.Remove(id["dyn:".Length..]);
            else if (id.StartsWith("web:", StringComparison.Ordinal))
                _webWallpaperStore.Remove(id["web:".Length..]);
            else if (id.StartsWith("folder:", StringComparison.Ordinal))
                _libraryStore.RemoveFolder(id["folder:".Length..]);
            else
                _libraryStore.Remove(id);
        }

        _selectedIds.Clear();
        RefreshLibraryList();
        FooterMessageText.Text = "Removed selected items from library.";
    }

    private void OnClearSelectionClick(object sender, RoutedEventArgs e)
    {
        _selectedIds.Clear();
        RefreshLibraryList();
    }

    private async void OnAddWatchFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select Folder to Watch" };
        if (dialog.ShowDialog() != true)
            return;

        if (!_settings.WatchedFolders.Contains(dialog.FolderName, StringComparer.OrdinalIgnoreCase))
        {
            _settings.WatchedFolders.Add(dialog.FolderName);
            _settings.Save(_paths);
            RefreshWatchedFoldersUi();
            var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
            FooterMessageText.Text = resp.Ok
                ? "Watched folder added and synced."
                : "Watched folder saved locally (renderer offline).";
        }
    }

    private async void OnRemoveWatchFolderClick(object sender, RoutedEventArgs e)
    {
        if (WatchedFoldersList.SelectedItem is not string selected)
            return;

        var confirm = MessageBox.Show(
            this,
            $"Stop watching \"{selected}\"?\n\nExisting wallpapers in your library will remain.",
            "Stop Watching Folder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        _settings.WatchedFolders.Remove(selected);
        _settings.Save(_paths);
        RefreshWatchedFoldersUi();
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        FooterMessageText.Text = resp.Ok
            ? "Stopped watching folder."
            : "Watched folder removed locally (renderer offline).";
    }

    private async void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            this,
            "Reset performance, watchdog, and playback settings to their defaults?",
            "Reset Settings",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
            return;

        var activeWallpaper = _settings.ActiveWallpaperPath;
        var watched = _settings.WatchedFolders;
        _settings = new AppSettings
        {
            ActiveWallpaperPath = activeWallpaper,
            WatchedFolders = watched
        };
        _settings.Save(_paths);
        BindSettingsToUi();

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        FooterMessageText.Text = resp.Ok ? "Defaults restored and applied." : "Defaults restored locally.";
    }

    private async void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(FpsCapBox.Text, out var fps) ||
            !int.TryParse(RamLimitBox.Text, out var ram) ||
            !double.TryParse(CpuPauseBox.Text, out var cp) ||
            !double.TryParse(CpuResumeBox.Text, out var cr) ||
            !double.TryParse(GpuPauseBox.Text, out var gp) ||
            !double.TryParse(GpuResumeBox.Text, out var gr) ||
            !int.TryParse(PlaylistIntervalBox.Text, out var interval))
        {
            FooterMessageText.Text = "Invalid numeric value in settings. Please enter whole/decimal numbers.";
            return;
        }

        _settings.FpsCap = Math.Clamp(fps, 5, 120);
        _settings.WatchdogRamLimitMb = Math.Clamp(ram, 100, 4096);
        _settings.CpuPausePercent = Math.Clamp(cp, 20, 99);
        _settings.CpuResumePercent = Math.Clamp(cr, 10, _settings.CpuPausePercent - 5);
        _settings.GpuPausePercent = Math.Clamp(gp, 20, 99);
        _settings.GpuResumePercent = Math.Clamp(gr, 10, _settings.GpuPausePercent - 5);
        _settings.PlaylistIntervalMinutes = Math.Clamp(interval, 1, 1440);

        _settings.DesktopPhysicsEnabled = PhysicsEnabledBox.IsChecked == true;
        _settings.ShowDesktopIcons = ShowDesktopIconsBox.IsChecked == true;
        _settings.PauseOnBattery = PauseOnBatteryBox.IsChecked == true;
        _settings.StartWithWindows = StartWithWindowsBox.IsChecked == true;
        _settings.CloseToTrayOnExit = CloseToTrayBox.IsChecked == true;
        _settings.AllowUnscannedImports = AllowUnscannedImportsBox.IsChecked == true;
        _settings.HasAskedClosePreference = true;
        _settings.PlaylistEnabled = PlaylistEnabledBox.IsChecked == true;
        _settings.PlaylistShuffle = PlaylistShuffleBox.IsChecked == true;
        if (MonitorModeCombo.SelectedItem is MultiMonitorMode mode)
            _settings.MonitorMode = mode;

        SaveSettingsBtn.IsEnabled = false;
        SavePlaylistBtn.IsEnabled = false;
        try
        {
            _settings.Save(_paths);
            BindSettingsToUi();
            var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
            FooterMessageText.Text = resp.Ok ? "Settings saved and applied to renderer." : "Settings saved locally (renderer offline).";
        }
        finally
        {
            SaveSettingsBtn.IsEnabled = true;
            SavePlaylistBtn.IsEnabled = true;
        }
    }

    private void OnMinimizeWindowClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreWindowClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseWindowClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object? sender, EventArgs e) =>
        RootShellGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);

    private sealed class LibraryCardView : INotifyPropertyChanged
    {
        private BitmapImage? _thumbnail;

        public LibraryCardView(
            bool IsFolder,
            bool IsInteractive,
            bool IsDynamic,
            string Id,
            string DisplayName,
            string StoredPath,
            bool IsVideo,
            long FileSizeBytes,
            DateTimeOffset ImportedAtUtc,
            string TypeAndResolution,
            string SizeText,
            string ValidationText,
            string SizeAndValidation,
            string ScanTooltip,
            string PrimaryActionText,
            string PlaceholderLabel,
            Visibility FolderHeroVisibility,
            string FolderCountText,
            Visibility PreviewMenuVisibility,
            Visibility MakeDynamicVisibility,
            Visibility DynamicBadgeVisibility,
            Brush ScanDotBrush,
            Brush CardBorderBrush,
            Brush CardBackground,
            BitmapImage? Thumbnail)
        {
            this.IsFolder = IsFolder;
            this.IsInteractive = IsInteractive;
            this.IsDynamic = IsDynamic;
            this.Id = Id;
            this.DisplayName = DisplayName;
            this.StoredPath = StoredPath;
            this.IsVideo = IsVideo;
            this.FileSizeBytes = FileSizeBytes;
            this.ImportedAtUtc = ImportedAtUtc;
            this.TypeAndResolution = TypeAndResolution;
            this.SizeText = SizeText;
            this.ValidationText = ValidationText;
            this.SizeAndValidation = SizeAndValidation;
            this.ScanTooltip = ScanTooltip;
            this.PrimaryActionText = PrimaryActionText;
            this.PlaceholderLabel = PlaceholderLabel;
            this.FolderHeroVisibility = FolderHeroVisibility;
            this.FolderCountText = FolderCountText;
            this.PreviewMenuVisibility = PreviewMenuVisibility;
            this.MakeDynamicVisibility = MakeDynamicVisibility;
            this.DynamicBadgeVisibility = DynamicBadgeVisibility;
            this.ScanDotBrush = ScanDotBrush;
            this.CardBorderBrush = CardBorderBrush;
            this.CardBackground = CardBackground;
            _thumbnail = Thumbnail;
        }

        public bool IsFolder { get; }
        public bool IsInteractive { get; }
        public bool IsDynamic { get; }
        public string Id { get; }
        public string DisplayName { get; }
        public string StoredPath { get; }
        public bool IsVideo { get; }
        public long FileSizeBytes { get; }
        public DateTimeOffset ImportedAtUtc { get; }
        public string TypeAndResolution { get; }
        public string SizeText { get; }
        public string ValidationText { get; }
        public string SizeAndValidation { get; }
        public string ScanTooltip { get; }
        public string PrimaryActionText { get; }
        public string PlaceholderLabel { get; }
        public Visibility FolderHeroVisibility { get; }
        public string FolderCountText { get; }
        public Visibility PreviewMenuVisibility { get; }
        public Visibility MakeDynamicVisibility { get; }
        public Visibility DynamicBadgeVisibility { get; }
        public Brush ScanDotBrush { get; }
        public Brush CardBorderBrush { get; }
        public Brush CardBackground { get; }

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
