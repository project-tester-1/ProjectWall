using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ProjectWall.Core;
using ProjectWall.Core.Desktop;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;
using ProjectWall.Core.Physics;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Core.Watchdog;
using ProjectWall.Renderer.Ipc;
using ProjectWall.Renderer.Media;
using ProjectWall.Renderer.Optimization;
using ProjectWall.Renderer.Physics;
using ProjectWall.Renderer.Rendering;
using ProjectWall.Renderer.Win32;

namespace ProjectWall.Renderer.Tray;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppPaths _paths;
    private readonly CrashLoopGuard _crashGuard;
    private readonly LibraryStore _libraryStore;
    private readonly FolderWatcherService _folderWatcher;
    private readonly SynchronizationContext _uiSyncContext;
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _pauseMenuItem;
    private readonly ToolStripMenuItem _physicsMenuItem;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly System.Windows.Forms.Timer _playlistTimer;
    private readonly List<(DesktopHostWindow Host, D3D11Presenter Presenter)> _outputs = [];
    private readonly WindowOcclusionMonitor _occlusionMonitor;
    private readonly SystemStateMonitor _systemMonitor;
    private readonly ResourceWatchdog _watchdog;
    private readonly DesktopPhysicsWorld _physicsWorld;
    private readonly DesktopColliderTracker _colliderTracker;
    private readonly PhysicsFrameCompositor _physicsCompositor;
    private readonly IpcServer _ipcServer;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private readonly Random _playlistRng = new();

    private AppSettings _settings;
    private Rectangle _canvasBounds;
    private IMediaDecoder? _decoder;
    private long _lastFrameTicks;
    private int _playlistIndex;
    private bool _physicsEnabled;
    private bool _userPaused;
    private bool _occludedPaused;
    private bool _powerOrLockPaused;
    private bool _loadPaused;
    private bool _safeModeStopped;
    private bool _disposed;

    public TrayApplicationContext(AppPaths paths, string? initialWallpaperPath = null)
    {
        _paths = paths;
        _paths.EnsureDirectoriesExist();
        _uiSyncContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _ipcServer = new IpcServer(HandleIpcRequest);
        _settings = AppSettings.Load(_paths);
        _physicsEnabled = _settings.DesktopPhysicsEnabled;

        _crashGuard = new CrashLoopGuard(_paths.LogsDir);
        _safeModeStopped = _crashGuard.RecordStartupAndCheckSafeMode();

        _libraryStore = new LibraryStore(_paths);
        _folderWatcher = new FolderWatcherService(_paths, _libraryStore);
        _folderWatcher.UpdateFolders(_settings.WatchedFolders);

        StartupManager.ApplyStartupSetting(_paths, _settings.StartWithWindows, Environment.ProcessPath ?? string.Empty);

        RebuildOutputs(_settings.MonitorMode);

        _physicsWorld = new DesktopPhysicsWorld();
        _physicsCompositor = new PhysicsFrameCompositor();
        _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);

        var primaryHost = _outputs[0].Host;
        _colliderTracker = new DesktopColliderTracker(primaryHost.Handle, _canvasBounds);
        _colliderTracker.CollidersUpdated += colliders => _physicsWorld.UpdateColliders(colliders);
        _colliderTracker.RefreshNow(force: true);

        var openUiItem = new ToolStripMenuItem("Open Library & Settings...", null, (_, _) => LaunchSettingsUi());
        _pauseMenuItem = new ToolStripMenuItem("Pause", null, (_, _) => ToggleUserPause());
        _physicsMenuItem = new ToolStripMenuItem(_physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off", null, (_, _) => TogglePhysics());
        var openItem = new ToolStripMenuItem("Open Local Wallpaper...", null, (_, _) => PromptOpenWallpaper());
        var testWatchdogItem = new ToolStripMenuItem("Simulate Watchdog Fallback", null, (_, _) => TriggerStaticFallback("Simulated watchdog RAM cap reached."));
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitThread());

        var menu = new ContextMenuStrip();
        menu.Items.Add(openUiItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(_physicsMenuItem);
        menu.Items.Add(openItem);
        menu.Items.Add(testWatchdogItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _trayIcon = new NotifyIcon
        {
            Text = AppDefaults.TemporaryName,
            Icon = CreateMinimalTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.MouseClick += OnTrayMouseClick;
        _trayIcon.DoubleClick += (_, _) => LaunchSettingsUi();

        _frameTimer = new System.Windows.Forms.Timer
        {
            Interval = Math.Max(16, 1000 / Math.Clamp(_settings.FpsCap, 5, 120))
        };
        _frameTimer.Tick += OnFrameTick;

        _playlistTimer = new System.Windows.Forms.Timer();
        _playlistTimer.Tick += (_, _) => AdvancePlaylist();
        ConfigurePlaylistTimer();

        _occlusionMonitor = new WindowOcclusionMonitor(primaryHost.Handle, _canvasBounds);
        _occlusionMonitor.OcclusionChanged += occluded =>
        {
            _occludedPaused = occluded;
            UpdatePlaybackState();
        };

        _systemMonitor = new SystemStateMonitor(_settings.PauseOnBattery);
        _systemMonitor.StateChanged += () =>
        {
            _powerOrLockPaused = _systemMonitor.IsSessionLocked || _systemMonitor.IsPowerRestricted;
            UpdatePlaybackState();
        };

        _watchdog = new ResourceWatchdog(new WatchdogPolicy
        {
            RamHardLimitMb = _settings.WatchdogRamLimitMb,
            CpuPausePercent = _settings.CpuPausePercent,
            CpuResumePercent = _settings.CpuResumePercent,
            GpuPausePercent = _settings.GpuPausePercent,
            GpuResumePercent = _settings.GpuResumePercent
        });
        _watchdog.ActionTriggered += OnWatchdogAction;

        _occludedPaused = _occlusionMonitor.IsOccluded;
        _powerOrLockPaused = _systemMonitor.IsSessionLocked || _systemMonitor.IsPowerRestricted;

        var startWallpaper = initialWallpaperPath ?? _settings.ActiveWallpaperPath;
        if (_safeModeStopped)
        {
            var fallbackPath = Path.Combine(_paths.FallbackDir, "current.png");
            DesktopFallback.ApplyStaticFallback(fallbackPath);
            _trayIcon.ShowBalloonTip(4000, AppDefaults.TemporaryName, "Safe Static Mode active after repeated restarts.", ToolTipIcon.Warning);
        }
        else if (!string.IsNullOrWhiteSpace(startWallpaper) && File.Exists(startWallpaper))
        {
            LoadWallpaper(startWallpaper);
        }

        UpdatePlaybackState();
    }

    private void RebuildOutputs(MultiMonitorMode mode)
    {
        foreach (var (host, presenter) in _outputs)
        {
            presenter.Dispose();
            host.DetachFromDesktop();
            host.Dispose();
        }
        _outputs.Clear();

        var targets = new List<Rectangle>();
        switch (mode)
        {
            case MultiMonitorMode.Span:
                targets.Add(SystemInformation.VirtualScreen);
                break;
            case MultiMonitorMode.Clone:
                foreach (var screen in Screen.AllScreens)
                    targets.Add(screen.Bounds);
                break;
            default:
                targets.Add(Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080));
                break;
        }

        if (targets.Count == 0)
            targets.Add(new Rectangle(0, 0, 1920, 1080));

        _canvasBounds = targets[0];

        foreach (var rect in targets)
        {
            var host = new DesktopHostWindow(rect);
            host.AttachToDesktop(rect);
            var presenter = new D3D11Presenter(host.Handle, rect.Width, rect.Height);
            _outputs.Add((host, presenter));
        }
    }

    private IpcResponse HandleIpcRequest(IpcRequest request)
    {
        if (request.Command == IpcCommandType.GetStatus)
        {
            var status = _safeModeStopped ? "SafeFallback" : _userPaused ? "Paused" : "Active";
            return new IpcResponse(true, status);
        }

        var tcs = new TaskCompletionSource<IpcResponse>();
        _uiSyncContext.Post(_ =>
        {
            try
            {
                switch (request.Command)
                {
                    case IpcCommandType.ApplyWallpaper when !string.IsNullOrWhiteSpace(request.Payload):
                        LoadWallpaper(request.Payload);
                        tcs.SetResult(new IpcResponse(true, "Wallpaper applied."));
                        break;
                    case IpcCommandType.TogglePause:
                        ToggleUserPause();
                        tcs.SetResult(new IpcResponse(true, _userPaused ? "Paused" : "Playing"));
                        break;
                    case IpcCommandType.SetPhysicsEnabled:
                        var enable = string.Equals(request.Payload, "true", StringComparison.OrdinalIgnoreCase);
                        _physicsEnabled = enable;
                        _physicsMenuItem.Text = _physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off";
                        UpdatePlaybackState();
                        tcs.SetResult(new IpcResponse(true, $"Physics={_physicsEnabled}"));
                        break;
                    case IpcCommandType.ReloadSettings:
                        ReloadSettingsFromDisk();
                        tcs.SetResult(new IpcResponse(true, "Settings reloaded."));
                        break;
                    case IpcCommandType.GetStatus:
                        var status = _safeModeStopped ? "SafeFallback" : _userPaused ? "Paused" : "Active";
                        tcs.SetResult(new IpcResponse(true, status));
                        break;
                    default:
                        tcs.SetResult(new IpcResponse(false, "Unknown command."));
                        break;
                }
            }
            catch (Exception ex)
            {
                tcs.SetResult(new IpcResponse(false, ex.Message));
            }
        }, null);

        return tcs.Task.GetAwaiter().GetResult();
    }

    private void ReloadSettingsFromDisk()
    {
        var previousMode = _settings.MonitorMode;
        _settings = AppSettings.Load(_paths);
        _physicsEnabled = _settings.DesktopPhysicsEnabled;
        _physicsMenuItem.Text = _physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off";
        _systemMonitor.SetPauseOnBattery(_settings.PauseOnBattery);
        _folderWatcher.UpdateFolders(_settings.WatchedFolders);
        StartupManager.ApplyStartupSetting(_paths, _settings.StartWithWindows, Environment.ProcessPath ?? string.Empty);
        ConfigurePlaylistTimer();

        if (_settings.MonitorMode != previousMode)
        {
            RebuildOutputs(_settings.MonitorMode);
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);
            _colliderTracker.UpdateMonitorBounds(_canvasBounds);
            if (!string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath) && File.Exists(_settings.ActiveWallpaperPath))
                LoadWallpaper(_settings.ActiveWallpaperPath);
        }

        UpdatePlaybackState();
    }

    private void ConfigurePlaylistTimer()
    {
        _playlistTimer.Stop();
        if (_settings.PlaylistEnabled)
        {
            var minutes = Math.Clamp(_settings.PlaylistIntervalMinutes, 1, 1440);
            _playlistTimer.Interval = minutes * 60 * 1000;
            _playlistTimer.Start();
        }
    }

    private void AdvancePlaylist()
    {
        _libraryStore.Load();
        if (_libraryStore.Entries.Count == 0)
            return;

        _playlistIndex = _settings.PlaylistShuffle
            ? _playlistRng.Next(_libraryStore.Entries.Count)
            : (_playlistIndex + 1) % _libraryStore.Entries.Count;

        var next = _libraryStore.Entries[_playlistIndex];
        if (File.Exists(next.StoredPath))
            LoadWallpaper(next.StoredPath);
    }

    public void LoadWallpaper(string filePath)
    {
        var validation = WallpaperValidator.ValidateFile(filePath);
        if (!validation.IsValid)
        {
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Blocked: {validation.Reason}", ToolTipIcon.Warning);
            return;
        }

        _safeModeStopped = false;
        _loadPaused = false;
        _frameTimer.Stop();
        _decoder?.Dispose();
        _decoder = null;

        try
        {
            _decoder = validation.IsVideo
                ? new MfVideoDecoder(filePath)
                : new StaticImageDecoder(filePath);

            if (_decoder.TryReadNextFrame(out var firstFrame))
            {
                PresentSafe(firstFrame);
                SaveAndApplyStaticFallback(firstFrame);

                if (_decoder.IsStatic)
                    SetPhysicsBaseFromFrame(firstFrame);
            }

            _settings.ActiveWallpaperPath = filePath;
            _settings.Save(_paths);

            var fpsCap = Math.Clamp(_settings.FpsCap, 5, 120);
            _frameTimer.Interval = _decoder.IsStatic
                ? Math.Max(16, 1000 / fpsCap)
                : Math.Max(1000 / fpsCap, (int)_decoder.FrameDuration.TotalMilliseconds);

            UpdatePlaybackState();
        }
        catch (Exception ex)
        {
            _decoder?.Dispose();
            _decoder = null;
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Failed to load media: {ex.Message}", ToolTipIcon.Error);
        }
    }

    private void LaunchSettingsUi()
    {
        var uiExe = FindCompanionExe("ProjectWall.UI", "ProjectWall.UI.exe");
        if (uiExe is null)
        {
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, "ProjectWall.UI.exe was not found next to the renderer.", ToolTipIcon.Info);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = uiExe,
            UseShellExecute = false
        });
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

    public void ToggleUserPause()
    {
        _userPaused = !_userPaused;
        _pauseMenuItem.Text = _userPaused ? "Resume" : "Pause";
        UpdatePlaybackState();
    }

    private void TogglePhysics()
    {
        _physicsEnabled = !_physicsEnabled;
        _physicsMenuItem.Text = _physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off";
        _settings.DesktopPhysicsEnabled = _physicsEnabled;
        _settings.Save(_paths);
        UpdatePlaybackState();
    }

    private void OnWatchdogAction(WatchdogAction action, double cpuPercent, double gpuPercent, double ramMb)
    {
        switch (action)
        {
            case WatchdogAction.SoftMemoryTrim:
                GC.Collect(2, GCCollectionMode.Optimized, blocking: false);
                break;
            case WatchdogAction.PauseForLoad:
                _loadPaused = true;
                UpdatePlaybackState();
                break;
            case WatchdogAction.ResumeFromLoad:
                _loadPaused = false;
                UpdatePlaybackState();
                break;
            case WatchdogAction.StopToStaticFallback:
                TriggerStaticFallback($"Watchdog stopped live playback ({ramMb:F0} MB RAM).");
                break;
        }
    }

    private void TriggerStaticFallback(string reason)
    {
        _safeModeStopped = true;
        _frameTimer.Stop();
        _decoder?.Dispose();
        _decoder = null;

        var fallbackPath = Path.Combine(_paths.FallbackDir, "current.png");
        DesktopFallback.ApplyStaticFallback(fallbackPath);
        foreach (var (host, _) in _outputs)
            host.Hide();

        UpdatePlaybackState();
        _trayIcon.ShowBalloonTip(4000, AppDefaults.TemporaryName, reason, ToolTipIcon.Warning);
    }

    private void UpdatePlaybackState()
    {
        var anyPause = _userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused || _safeModeStopped;
        var hasVideo = _decoder is { IsStatic: false };
        var needsPhysicsLoop = (_decoder is null || _decoder.IsStatic) && _physicsEnabled;

        if (anyPause || (!hasVideo && !needsPhysicsLoop))
        {
            _frameTimer.Stop();
        }
        else
        {
            foreach (var (host, _) in _outputs)
            {
                if (!host.Visible)
                    host.Show();
            }
            _lastFrameTicks = _frameClock.ElapsedTicks;
            _frameTimer.Start();
        }

        _trayIcon.Text = _safeModeStopped
            ? $"{AppDefaults.TemporaryName} (Safe Fallback)"
            : anyPause
                ? $"{AppDefaults.TemporaryName} (Paused)"
                : AppDefaults.TemporaryName;
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Middle)
            ToggleUserPause();
    }

    private void PromptOpenWallpaper()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select Local Wallpaper",
            Filter = "Supported Media|*.mp4;*.m4v;*.mov;*.wmv;*.png;*.jpg;*.jpeg;*.bmp;*.webp",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            var result = WallpaperImporter.ImportFile(dialog.FileName, _paths, _libraryStore);
            if (!result.Success || result.Entry is null)
            {
                _trayIcon.ShowBalloonTip(3500, AppDefaults.TemporaryName, result.Message, ToolTipIcon.Warning);
                return;
            }

            LoadWallpaper(result.Entry.StoredPath);
        }
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_decoder is { IsStatic: false })
        {
            if (!_decoder.TryReadNextFrame(out var frame))
            {
                _decoder.SeekToStart();
                if (!_decoder.TryReadNextFrame(out frame))
                    return;
            }

            PresentSafe(frame);
            return;
        }

        if (!_physicsEnabled)
            return;

        var nowTicks = _frameClock.ElapsedTicks;
        var dt = (float)(nowTicks - _lastFrameTicks) / Stopwatch.Frequency;
        _lastFrameTicks = nowTicks;

        var cursor = Cursor.Position;
        _physicsWorld.Step(
            dt,
            _canvasBounds.Width,
            _canvasBounds.Height,
            cursor.X - _canvasBounds.Left,
            cursor.Y - _canvasBounds.Top);

        var composed = _physicsCompositor.Compose(_physicsWorld.Particles);
        PresentSafe(composed);
    }

    private void PresentSafe(in DecodedFrame frame)
    {
        try
        {
            foreach (var (_, presenter) in _outputs)
                presenter.PresentFrame(frame);
        }
        catch (Exception)
        {
            TriggerStaticFallback("Graphics device error; switched to static fallback.");
        }
    }

    private void SetPhysicsBaseFromFrame(in DecodedFrame frame)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || frame.BgraPixels.Length == 0)
            return;

        if (frame.Width == _canvasBounds.Width && frame.Height == _canvasBounds.Height)
        {
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height, frame.BgraPixels);
            return;
        }

        using var src = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppArgb);
        var srcData = src.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(frame.BgraPixels, 0, srcData.Scan0, Math.Min(frame.BgraPixels.Length, Math.Abs(srcData.Stride) * frame.Height));
        }
        finally
        {
            src.UnlockBits(srcData);
        }

        using var scaled = new Bitmap(_canvasBounds.Width, _canvasBounds.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.DrawImage(src, 0, 0, _canvasBounds.Width, _canvasBounds.Height);
        }

        var dstData = scaled.LockBits(new Rectangle(0, 0, scaled.Width, scaled.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[Math.Abs(dstData.Stride) * scaled.Height];
            Marshal.Copy(dstData.Scan0, bytes, 0, bytes.Length);
            _physicsCompositor.SetBaseCanvas(scaled.Width, scaled.Height, bytes);
        }
        finally
        {
            scaled.UnlockBits(dstData);
        }
    }

    private void SaveAndApplyStaticFallback(in DecodedFrame frame)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || frame.BgraPixels.Length == 0)
            return;

        var fallbackPath = Path.Combine(_paths.FallbackDir, "current.png");
        using var bmp = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(frame.BgraPixels, 0, data.Scan0, Math.Min(frame.BgraPixels.Length, Math.Abs(data.Stride) * frame.Height));
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        bmp.Save(fallbackPath, ImageFormat.Png);
        DesktopFallback.ApplyStaticFallback(fallbackPath);
    }

    private static Icon CreateMinimalTrayIcon()
    {
        using var bmp = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bmp);
        g.Clear(ColorTranslator.FromHtml(AppDefaults.ColorBackground));
        using var brush = new SolidBrush(ColorTranslator.FromHtml(AppDefaults.ColorAccent));
        g.FillRectangle(brush, 3, 3, 10, 10);
        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    protected override void ExitThreadCore()
    {
        _crashGuard.MarkCleanExit();
        DisposeResources();
        base.ExitThreadCore();
    }

    private void DisposeResources()
    {
        if (_disposed)
            return;

        _disposed = true;
        _ipcServer.Dispose();
        _playlistTimer.Stop();
        _playlistTimer.Dispose();
        _frameTimer.Stop();
        _frameTimer.Dispose();
        _folderWatcher.Dispose();
        _watchdog.Dispose();
        _systemMonitor.Dispose();
        _occlusionMonitor.Dispose();
        _colliderTracker.Dispose();
        _decoder?.Dispose();

        foreach (var (host, presenter) in _outputs)
        {
            presenter.Dispose();
            host.DetachFromDesktop();
            host.Dispose();
        }
        _outputs.Clear();

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }
}
