using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using ProjectWall.Core;
using ProjectWall.Core.Desktop;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;
using ProjectWall.Core.Physics;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Core.Watchdog;
using ProjectWall.Renderer.Input;
using ProjectWall.Renderer.Ipc;
using ProjectWall.Renderer.Media;
using ProjectWall.Renderer.Optimization;
using ProjectWall.Renderer.Physics;
using ProjectWall.Renderer.Rendering;
using ProjectWall.Renderer.Rendering.EffectsEngine;
using ProjectWall.Renderer.Win32;

namespace ProjectWall.Renderer.Tray;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppPaths _paths;
    private readonly CrashLoopGuard _crashGuard;
    private readonly LibraryStore _libraryStore;
    private readonly DynamicSceneStore _dynamicSceneStore;
    private readonly WebWallpaperStore _webWallpaperStore;
    private readonly FolderWatcherService _folderWatcher;
    private readonly SynchronizationContext _uiSyncContext;
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _pauseMenuItem;
    private readonly ToolStripMenuItem _physicsMenuItem;
    private readonly ToolStripMenuItem _desktopIconsMenuItem;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly System.Windows.Forms.Timer _playlistTimer;
    private readonly System.Windows.Forms.Timer _telemetryTimer;
    private readonly List<(DesktopHostWindow Host, D3D11Presenter Presenter)> _outputs = [];
    private readonly List<ShaderEffectPresenter> _shaderPresenters = [];
    private readonly List<EffectsRenderGraph> _effectGraphs = [];
    private readonly List<WebWallpaperHost> _webHosts = [];
    private readonly WindowOcclusionMonitor _occlusionMonitor;
    private readonly SystemStateMonitor _systemMonitor;
    private readonly ResourceWatchdog _watchdog;
    private readonly DesktopPhysicsWorld _physicsWorld;
    private readonly WhiteDragonState _whiteDragon = new();
    private DesktopColliderTracker? _colliderTracker;
    private DesktopMouseTracker? _mouseTracker;
    private DesktopWebInputForwarder? _webInputForwarder;
    private readonly PhysicsFrameCompositor _physicsCompositor;
    private readonly IpcServer _ipcServer;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private readonly Random _playlistRng = new();

    private int _targetOutputIndex = -1;
    private AppSettings _settings;
    private Rectangle _canvasBounds;
    private IMediaDecoder? _decoder;
    private string? _lastRenderError;
    private long _lastFrameTicks;
    private int _playlistIndex;
    private bool _physicsEnabled;
    private bool _userPaused;
    private bool _occludedPaused;
    private bool _powerOrLockPaused;
    private bool _loadPaused;
    private bool _safeModeStopped;
    private bool _interactiveActive;
    private bool _dynamicSceneActive;
    private bool _webActive;
    private bool _gameStaticApplied;
    private DateTimeOffset _lastTrimUtc = DateTimeOffset.MinValue;
    private string? _activeShaderKey;
    private DynamicSceneRecipe? _activeDynamicRecipe;
    private WebWallpaperEntry? _activeWebEntry;
    private string? _cachedDynamicSourcePath;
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
        _dynamicSceneStore = new DynamicSceneStore(_paths);
        _webWallpaperStore = new WebWallpaperStore(_paths);
        _folderWatcher = new FolderWatcherService(_paths, _libraryStore);
        _folderWatcher.UpdateFolders(_settings.WatchedFolders);

        StartupManager.ApplyStartupSetting(_paths, _settings.StartWithWindows, Environment.ProcessPath ?? string.Empty);

        RebuildOutputs(_settings.MonitorMode);

        _physicsWorld = new DesktopPhysicsWorld();
        _physicsCompositor = new PhysicsFrameCompositor();
        if (_physicsEnabled)
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);

        EnsureColliderTrackerState();

        var openUiItem = new ToolStripMenuItem("Open ProjectWall", null, (_, _) => LaunchSettingsUi());
        _pauseMenuItem = new ToolStripMenuItem("Pause", null, (_, _) => ToggleUserPause());
        _physicsMenuItem = new ToolStripMenuItem(_physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off", null, (_, _) => TogglePhysics());
        _desktopIconsMenuItem = new ToolStripMenuItem(_settings.ShowDesktopIcons ? "Desktop Icons: Shown" : "Desktop Icons: Hidden", null, (_, _) => ToggleDesktopIcons());
        var openItem = new ToolStripMenuItem("Set Local Wallpaper...", null, (_, _) => PromptOpenWallpaper());
        var testWatchdogItem = new ToolStripMenuItem("Test Watchdog Fallback", null, (_, _) => TriggerStaticFallback("Simulated watchdog RAM cap reached."));
        var exitItem = new ToolStripMenuItem("Quit ProjectWall", null, (_, _) => RequestQuit());

        var menu = new ContextMenuStrip();
        menu.Items.Add(openUiItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(_physicsMenuItem);
        menu.Items.Add(_desktopIconsMenuItem);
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

        _telemetryTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _telemetryTimer.Tick += OnTelemetryTick;
        _telemetryTimer.Start();

        _occlusionMonitor = new WindowOcclusionMonitor(_outputs[0].Host.Handle, _canvasBounds);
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
            RamSoftWarningMb = (int)(_settings.WatchdogRamLimitMb * 0.8),
            RamHardLimitMb = _settings.WatchdogRamLimitMb,
            CpuPausePercent = _settings.CpuPausePercent,
            CpuResumePercent = _settings.CpuResumePercent,
            GpuPausePercent = _settings.GpuPausePercent,
            GpuResumePercent = _settings.GpuResumePercent
        });
        _watchdog.ActionTriggered += OnWatchdogAction;
        _watchdog.Heartbeat += () => _occlusionMonitor.EvaluateNow();

        _occludedPaused = _occlusionMonitor.IsOccluded;
        _powerOrLockPaused = _systemMonitor.IsSessionLocked || _systemMonitor.IsPowerRestricted;

        var startWallpaper = initialWallpaperPath ?? _settings.ActiveWallpaperPath;
        if (_safeModeStopped)
        {
            var fallbackPath = Path.Combine(_paths.FallbackDir, "current.png");
            DesktopFallback.ApplyStaticFallback(fallbackPath);
            _trayIcon.ShowBalloonTip(4000, AppDefaults.TemporaryName, "Safe Static Mode active after repeated restarts.", ToolTipIcon.Warning);
        }
        else if (!string.IsNullOrWhiteSpace(initialWallpaperPath) && File.Exists(initialWallpaperPath))
        {
            LoadWallpaper(initialWallpaperPath, _settings.ActiveMonitorIndex);
        }
        else if (_settings.ActiveWallpaperKind == WallpaperKind.DynamicScene &&
                 !string.IsNullOrWhiteSpace(_settings.ActiveDynamicSceneId))
        {
            ApplyDynamicScene(_settings.ActiveDynamicSceneId, _settings.ActiveMonitorIndex);
        }
        else if (_settings.ActiveWallpaperKind == WallpaperKind.Web &&
                 !string.IsNullOrWhiteSpace(_settings.ActiveWebWallpaperId))
        {
            var webErr = ApplyWebWallpaper(_settings.ActiveWebWallpaperId, _settings.ActiveMonitorIndex);
            if (webErr is not null)
            {
                _settings.ActiveWebWallpaperId = null;
                _settings.ActiveWallpaperKind = WallpaperKind.Static;
                _settings.Save(_paths);
                if (!string.IsNullOrWhiteSpace(startWallpaper) && File.Exists(startWallpaper))
                    LoadWallpaper(startWallpaper, _settings.ActiveMonitorIndex);
                else
                {
                    var fallbackPath = Path.Combine(_paths.FallbackDir, "current.png");
                    if (File.Exists(fallbackPath))
                        DesktopFallback.ApplyStaticFallback(fallbackPath);
                }
            }
        }
        else if (_settings.ActiveWallpaperKind == WallpaperKind.Interactive &&
                 InteractivePresets.FindById(_settings.ActiveInteractivePresetId) is { } savedPreset)
        {
            ApplyInteractivePreset(savedPreset.Id, _settings.ActiveMonitorIndex);
        }
        else if (!string.IsNullOrWhiteSpace(startWallpaper) && File.Exists(startWallpaper))
        {
            var check = WallpaperValidator.ValidateFile(startWallpaper);
            if (check.IsValid && (check.Kind != WallpaperKind.Static || _physicsEnabled))
            {
                LoadWallpaper(startWallpaper, _settings.ActiveMonitorIndex);
            }
            else if (check.IsValid && _settings.PerMonitorStaticWallpapers.Count > 0)
            {
                foreach (var kv in _settings.PerMonitorStaticWallpapers)
                {
                    if (File.Exists(kv.Value))
                        DesktopWallpaperCom.SetStaticWallpaperForMonitor(kv.Key, kv.Value, _settings.FitMode);
                }
            }
        }

        UpdatePlaybackState();
        if (!_settings.ShowDesktopIcons)
            DesktopIconsHelper.SetDesktopIconsVisible(false);
        _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
    }

    private void RebuildOutputs(MultiMonitorMode mode)
    {
        ReleaseWebHosts();

        foreach (var sp in _shaderPresenters)
            sp.Dispose();
        _shaderPresenters.Clear();

        foreach (var eg in _effectGraphs)
            eg.Dispose();
        _effectGraphs.Clear();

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
            case MultiMonitorMode.PrimaryOnly:
            default:
                var primary = Screen.PrimaryScreen ?? Screen.AllScreens.FirstOrDefault();
                if (primary is not null)
                    targets.Add(primary.Bounds);
                break;
        }

        if (targets.Count == 0)
            targets.Add(new Rectangle(0, 0, 1920, 1080));

        _canvasBounds = targets[0];
        _mouseTracker?.UpdateBounds(_canvasBounds);

        foreach (var rect in targets)
        {
            var host = new DesktopHostWindow(rect);
            host.AttachToDesktop(rect);
            var presenter = new D3D11Presenter(host.Handle, rect.Width, rect.Height)
            {
                FitMode = _settings.FitMode
            };
            _outputs.Add((host, presenter));
        }
    }

    private IpcResponse HandleIpcRequest(IpcRequest request)
    {
        if (request.Command == IpcCommandType.GetStatus)
        {
            var isLive = _interactiveActive || _dynamicSceneActive || _webActive || _decoder is { IsStatic: false } || _physicsEnabled;
            var isPaused = _userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused;
            var status = _safeModeStopped
                ? "SafeFallback"
                : !isLive
                    ? "Static"
                    : isPaused
                        ? "Paused"
                        : "Playing";
            return new IpcResponse(true, status);
        }

        if (request.Command == IpcCommandType.GetMonitorCount)
        {
            return new IpcResponse(true, Math.Max(1, Screen.AllScreens.Length).ToString());
        }

        if (request.Command == IpcCommandType.GetDiagnostics)
        {
            using var proc = Process.GetCurrentProcess();
            proc.Refresh();
            var isLive = _interactiveActive || _dynamicSceneActive || _webActive || _decoder is { IsStatic: false } || _physicsEnabled;
            var state = _safeModeStopped
                ? "Error"
                : !isLive
                    ? "Running (Static)"
                    : (_userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused)
                        ? "Paused"
                        : "Running";
            var activeName = _webActive
                ? $"Web ({_activeWebEntry?.Name ?? "HTML5"})"
                : _dynamicSceneActive
                ? $"Dynamic ({_activeDynamicRecipe?.Name ?? "Scene"})"
                : _interactiveActive
                    ? $"Interactive ({_activeShaderKey})"
                    : string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath)
                        ? "None"
                        : Path.GetFileName(_settings.ActiveWallpaperPath);
            var diag = new RendererDiagnostics(
                state,
                Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 1),
                activeName,
                _lastRenderError ?? "None",
                _settings.FpsCap,
                _physicsEnabled);
            return new IpcResponse(true, JsonSerializer.Serialize(diag));
        }

        if (request.Command == IpcCommandType.Shutdown)
        {
            _uiSyncContext.Post(_ => RequestQuit(), null);
            return new IpcResponse(true, "Shutting down.");
        }

        var tcs = new TaskCompletionSource<IpcResponse>();
        _uiSyncContext.Post(_ =>
        {
            try
            {
                switch (request.Command)
                {
                    case IpcCommandType.ApplyWallpaper when !string.IsNullOrWhiteSpace(request.Payload):
                        var (monitorIdx, path) = ParseWallpaperPayload(request.Payload);
                        var error = LoadWallpaper(path, monitorIdx);
                        tcs.SetResult(error is null
                            ? new IpcResponse(true, "Wallpaper applied.")
                            : new IpcResponse(false, error));
                        break;
                    case IpcCommandType.ApplyInteractivePreset when !string.IsNullOrWhiteSpace(request.Payload):
                        var (presetMonitorIdx, presetId) = ParseWallpaperPayload(request.Payload);
                        var presetErr = ApplyInteractivePreset(presetId, presetMonitorIdx);
                        tcs.SetResult(presetErr is null
                            ? new IpcResponse(true, "Interactive preset applied.")
                            : new IpcResponse(false, presetErr));
                        break;
                    case IpcCommandType.UpdateEffectParams when !string.IsNullOrWhiteSpace(request.Payload):
                        var update = JsonSerializer.Deserialize<EffectParamsUpdate>(request.Payload);
                        if (update is not null)
                        {
                            if (update.Speed.HasValue)
                                _settings.InteractiveSpeed = Math.Clamp(update.Speed.Value, 0.2, 2.5);
                            if (update.Intensity.HasValue)
                                _settings.InteractiveIntensity = Math.Clamp(update.Intensity.Value, 0.1, 2.0);
                            if (!string.IsNullOrWhiteSpace(update.AccentHex))
                                _settings.InteractiveAccentHex = update.AccentHex;
                            if (update.CursorReactive.HasValue)
                                _settings.InteractiveCursorReactive = update.CursorReactive.Value;
                            if (update.Difficulty.HasValue)
                                _settings.InteractiveDifficulty = update.Difficulty.Value;
                            if (update.StyleIndex.HasValue)
                                _settings.InteractiveStyleIndex = Math.Clamp(update.StyleIndex.Value, 0, 5);
                            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
                            _settings.Save(_paths);
                            UpdatePlaybackState();
                            if (_webActive && (_activeWebEntry?.Id is "minimal_clock_grid" or "white_dragon"))
                            {
                                for (var i = 0; i < _webHosts.Count; i++)
                                {
                                    if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                                        _ = _webHosts[i].SetInteractiveParamsAsync(_settings.InteractiveSpeed, _settings.InteractiveIntensity, _settings.InteractiveCursorReactive);
                                }
                            }
                        }
                        tcs.SetResult(new IpcResponse(true, "Effect parameters updated."));
                        break;
                    case IpcCommandType.ApplyDynamicScene when !string.IsNullOrWhiteSpace(request.Payload):
                        var (dynMonitorIdx, dynSceneId) = ParseWallpaperPayload(request.Payload);
                        var dynErr = ApplyDynamicScene(dynSceneId, dynMonitorIdx);
                        tcs.SetResult(dynErr is null
                            ? new IpcResponse(true, "Dynamic scene applied.")
                            : new IpcResponse(false, dynErr));
                        break;
                    case IpcCommandType.ApplyWebWallpaper when !string.IsNullOrWhiteSpace(request.Payload):
                        var (webMonitorIdx, webId) = ParseWallpaperPayload(request.Payload);
                        var webErr = ApplyWebWallpaper(webId, webMonitorIdx);
                        tcs.SetResult(webErr is null
                            ? new IpcResponse(true, "Web wallpaper applied.")
                            : new IpcResponse(false, webErr));
                        break;
                    case IpcCommandType.PreviewDynamicSceneParams when !string.IsNullOrWhiteSpace(request.Payload):
                        var previewRecipe = JsonSerializer.Deserialize<DynamicSceneRecipe>(request.Payload);
                        if (previewRecipe is null)
                        {
                            tcs.SetResult(new IpcResponse(false, "Invalid dynamic recipe."));
                            break;
                        }
                        var previewErr = PreviewDynamicScene(previewRecipe);
                        tcs.SetResult(previewErr is null
                            ? new IpcResponse(true, "Dynamic preview updated.")
                            : new IpcResponse(false, previewErr));
                        break;
                    case IpcCommandType.TogglePause:
                        if (!_interactiveActive && !_dynamicSceneActive && !_webActive && _decoder is not { IsStatic: false } && !_physicsEnabled)
                        {
                            tcs.SetResult(new IpcResponse(true, "Static"));
                            break;
                        }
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
                    case IpcCommandType.SetDesktopIconsVisible:
                        var showIcons = string.Equals(request.Payload, "true", StringComparison.OrdinalIgnoreCase);
                        SetDesktopIconsState(showIcons);
                        tcs.SetResult(new IpcResponse(true, showIcons ? "Desktop icons shown." : "Desktop icons hidden."));
                        break;
                    case IpcCommandType.ReloadSettings:
                        ReloadSettingsFromDisk();
                        tcs.SetResult(new IpcResponse(true, "Settings reloaded."));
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

        return tcs.Task.Wait(TimeSpan.FromSeconds(3))
            ? tcs.Task.Result
            : new IpcResponse(false, "Renderer UI thread timed out.");
    }

    private void ReloadSettingsFromDisk()
    {
        var previousMode = _settings.MonitorMode;
        _settings = AppSettings.Load(_paths);
        _physicsEnabled = _settings.DesktopPhysicsEnabled;
        _physicsMenuItem.Text = _physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off";
        _desktopIconsMenuItem.Text = _settings.ShowDesktopIcons ? "Desktop Icons: Shown" : "Desktop Icons: Hidden";
        DesktopIconsHelper.SetDesktopIconsVisible(_settings.ShowDesktopIcons);
        _systemMonitor.SetPauseOnBattery(_settings.PauseOnBattery);
        _folderWatcher.UpdateFolders(_settings.WatchedFolders);
        StartupManager.ApplyStartupSetting(_paths, _settings.StartWithWindows, Environment.ProcessPath ?? string.Empty);
        ConfigurePlaylistTimer();

        foreach (var (_, presenter) in _outputs)
            presenter.FitMode = _settings.FitMode;

        if (_settings.MonitorMode != previousMode)
        {
            RebuildOutputs(_settings.MonitorMode);
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);
            _colliderTracker?.UpdateMonitorBounds(_canvasBounds);
            if (!string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath) && File.Exists(_settings.ActiveWallpaperPath))
                LoadWallpaper(_settings.ActiveWallpaperPath, _settings.ActiveMonitorIndex);
        }

        EnsureColliderTrackerState();
        UpdatePlaybackState();
        if (!_settings.ShowDesktopIcons)
            DesktopIconsHelper.SetDesktopIconsVisible(false);
        _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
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
            LoadWallpaper(next.StoredPath, _settings.ActiveMonitorIndex);
    }

    private static (int MonitorIndex, string Path) ParseWallpaperPayload(string payload)
    {
        var sep = payload.IndexOf('|');
        if (sep > 0 && int.TryParse(payload[..sep], out var idx))
            return (idx, payload[(sep + 1)..]);

        return (-1, payload);
    }

    public string? LoadWallpaper(string filePath, int monitorIndex = -1)
    {
        var validation = WallpaperValidator.ValidateFile(filePath);
        if (!validation.IsValid)
        {
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Blocked: {validation.Reason}", ToolTipIcon.Warning);
            return validation.Reason;
        }

        _targetOutputIndex = monitorIndex;
        _safeModeStopped = false;
        _loadPaused = false;
        _gameStaticApplied = false;
        _interactiveActive = false;
        _dynamicSceneActive = false;
        _activeDynamicRecipe = null;
        _cachedDynamicSourcePath = null;
        _activeShaderKey = null;
        ReleaseWebHosts();
        foreach (var eg in _effectGraphs)
            eg.ReleaseSceneResources();
        _lastRenderError = null;
        _watchdog.Reset();
        _frameTimer.Stop();
        _decoder?.Dispose();
        _decoder = null;

        try
        {
            if (validation.Kind == WallpaperKind.Static && !_physicsEnabled)
            {
                // Static wallpaper without physics: apply per-monitor natively and free all buffers.
                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp")
                {
                    DesktopWallpaperCom.SetStaticWallpaperForMonitor(monitorIndex, filePath, _settings.FitMode);
                }
                else
                {
                    using var staticDec = new StaticImageDecoder(filePath);
                    if (staticDec.TryReadNextFrame(out var frame))
                    {
                        var fallbackPath = SaveFallbackPng(frame);
                        DesktopWallpaperCom.SetStaticWallpaperForMonitor(monitorIndex, fallbackPath, _settings.FitMode);
                    }
                }

                _physicsCompositor.Clear();
                foreach (var (host, presenter) in _outputs)
                {
                    presenter.ReleaseStagingTexture();
                    host.Hide();
                }

                _settings.ActiveWallpaperPath = filePath;
                _settings.ActiveWallpaperKind = WallpaperKind.Static;
                _settings.ActiveMonitorIndex = monitorIndex;
                _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
                _settings.PerMonitorStaticWallpapers[monitorIndex] = filePath;
                _settings.Save(_paths);
                UpdatePlaybackState();
                ResourceWatchdog.TrimProcessMemory();
                return null;
            }

            _decoder = validation.Kind switch
            {
                WallpaperKind.Video => new MfVideoDecoder(filePath),
                WallpaperKind.AnimatedImage => new AnimatedImageDecoder(filePath, _settings.FpsCap),
                _ => new StaticImageDecoder(filePath)
            };

            if (_decoder.TryReadNextFrame(out var firstFrame))
            {
                PresentSafe(firstFrame);
                SaveAndApplyStaticFallback(firstFrame);

                if (_decoder.IsStatic)
                    SetPhysicsBaseFromFrame(firstFrame);
                else
                    _physicsCompositor.Clear();
            }

            if (_decoder.IsStatic)
            {
                _decoder.Dispose();
                _decoder = null;
            }

            _settings.ActiveWallpaperPath = filePath;
            _settings.ActiveWallpaperKind = validation.Kind;
            _settings.ActiveMonitorIndex = monitorIndex;
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            _settings.Save(_paths);

            var fpsCap = Math.Clamp(_settings.FpsCap, 5, 120);
            _frameTimer.Interval = _decoder is null
                ? Math.Max(16, 1000 / fpsCap)
                : Math.Max(1000 / fpsCap, (int)_decoder.FrameDuration.TotalMilliseconds);

            UpdatePlaybackState();
            ResourceWatchdog.TrimProcessMemory();
            return null;
        }
        catch (Exception ex)
        {
            _decoder?.Dispose();
            _decoder = null;
            _lastRenderError = ex.Message;
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Failed to load media: {ex.Message}", ToolTipIcon.Error);
            return ex.Message;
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
        if (!_settings.ShowDesktopIcons)
            DesktopIconsHelper.SetDesktopIconsVisible(false);
        _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
    }

    private void ToggleDesktopIcons()
    {
        SetDesktopIconsState(!_settings.ShowDesktopIcons);
    }

    private void SetDesktopIconsState(bool visible)
    {
        _settings.ShowDesktopIcons = visible;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        _desktopIconsMenuItem.Text = visible ? "Desktop Icons: Shown" : "Desktop Icons: Hidden";
        DesktopIconsHelper.SetDesktopIconsVisible(visible);
    }

    private void TogglePhysics()
    {
        _physicsEnabled = !_physicsEnabled;
        _physicsMenuItem.Text = _physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off";
        _settings.DesktopPhysicsEnabled = _physicsEnabled;
        _settings.Save(_paths);

        if (!_physicsEnabled)
        {
            _physicsCompositor.Clear();
            foreach (var (host, presenter) in _outputs)
            {
                presenter.ReleaseStagingTexture();
                if (_decoder is null)
                    host.Hide();
            }
            ResourceWatchdog.TrimProcessMemory();
        }
        else if (!string.IsNullOrWhiteSpace(_settings.ActiveWallpaperPath) && File.Exists(_settings.ActiveWallpaperPath))
        {
            LoadWallpaper(_settings.ActiveWallpaperPath);
            return;
        }
        else
        {
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);
        }

        EnsureColliderTrackerState();
        UpdatePlaybackState();
        if (!_settings.ShowDesktopIcons)
            DesktopIconsHelper.SetDesktopIconsVisible(false);
        _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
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

    public string? ApplyInteractivePreset(string presetId, int monitorIndex = -1)
    {
        var preset = InteractivePresets.FindById(presetId);
        if (preset is null)
            return "Unknown interactive preset.";

        try
        {
            _decoder?.Dispose();
            _decoder = null;
            _physicsCompositor.Clear();
            _targetOutputIndex = monitorIndex;
            _safeModeStopped = false;
            _gameStaticApplied = false;
            _lastRenderError = null;

            _mouseTracker ??= new DesktopMouseTracker(_canvasBounds);
            _mouseTracker.UpdateBounds(_canvasBounds);

            var bundledFolder = preset.Id.ToLowerInvariant() switch
            {
                "minimal_clock_grid" => "samurai_clock",
                "white_dragon" => "blue_dragon",
                _ => null
            };
            if (bundledFolder is not null && TryApplyBundledWebInteractivePreset(preset, bundledFolder, monitorIndex))
                return null;

            if (_shaderPresenters.Count != _outputs.Count)
            {
                ReleaseWebHosts();

        foreach (var sp in _shaderPresenters)
                    sp.Dispose();
                _shaderPresenters.Clear();
                foreach (var (_, presenter) in _outputs)
                    _shaderPresenters.Add(new ShaderEffectPresenter(presenter));
            }

            ReleaseWebHosts();

            foreach (var sp in _shaderPresenters)
                sp.SetPreset(preset.ShaderKey);

            if (string.Equals(preset.ShaderKey, "white_dragon", StringComparison.OrdinalIgnoreCase))
                _whiteDragon.Reset();

            _interactiveActive = true;
            _dynamicSceneActive = false;
            _activeDynamicRecipe = null;
            _cachedDynamicSourcePath = null;
            ReleaseWebHosts();
            foreach (var eg in _effectGraphs)
                eg.ReleaseSceneResources();
            _activeShaderKey = preset.ShaderKey;

            _settings.ActiveWallpaperKind = WallpaperKind.Interactive;
            _settings.ActiveInteractivePresetId = preset.Id;
            _settings.ActiveMonitorIndex = monitorIndex;
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            _settings.Save(_paths);

            var fpsCap = Math.Clamp(_settings.FpsCap, 5, 120);
            if (_settings.TurboMode)
                fpsCap = Math.Min(fpsCap, 24);
            _frameTimer.Interval = Math.Max(16, 1000 / fpsCap);
            UpdatePlaybackState();
            return null;
        }
        catch (Exception ex)
        {
            _interactiveActive = false;
            _activeShaderKey = null;
            TriggerStaticFallback($"Interactive shader error: {ex.Message}");
            return ex.Message;
        }
    }

    private bool TryApplyBundledWebInteractivePreset(InteractivePreset preset, string folderKey, int monitorIndex)
    {
        var presetDir = Path.Combine(AppContext.BaseDirectory, "WebPresets", folderKey);
        var presetIndex = Path.Combine(presetDir, "index.html");
        if (!File.Exists(presetIndex))
            return false;

        _interactiveActive = false;
        _dynamicSceneActive = false;
        _activeDynamicRecipe = null;
        _cachedDynamicSourcePath = null;
        _activeShaderKey = null;
        foreach (var eg in _effectGraphs)
            eg.ReleaseSceneResources();
        _frameTimer.Stop();

        if (_webHosts.Count != _outputs.Count)
        {
            ReleaseWebHosts();
            foreach (var (host, presenter) in _outputs)
            {
                presenter.ReleaseStagingTexture();
                _webHosts.Add(new WebWallpaperHost(host, _paths));
            }
        }

        _webInputForwarder ??= new DesktopWebInputForwarder(ResolveWebInputTarget);
        _activeWebEntry = new WebWallpaperEntry(
            Id: preset.Id,
            Name: preset.Name,
            RootDir: presetDir,
            EntryFile: "index.html",
            PreviewImagePath: null,
            TotalSizeBytes: new FileInfo(presetIndex).Length,
            FileCount: 1,
            ImportedAtUtc: DateTimeOffset.UtcNow,
            ScanOutcome: AvScanOutcome.Clean,
            ScanNote: preset.Description);
        _webActive = true;

        for (var i = 0; i < _webHosts.Count; i++)
        {
            if (_targetOutputIndex < 0 || _targetOutputIndex == i)
            {
                _ = _webHosts[i].SetInteractiveParamsAsync(_settings.InteractiveSpeed, _settings.InteractiveIntensity, _settings.InteractiveCursorReactive);
                _ = _webHosts[i].LoadAsync(_activeWebEntry);
            }
        }

        _settings.ActiveWallpaperKind = WallpaperKind.Interactive;
        _settings.ActiveInteractivePresetId = preset.Id;
        _settings.ActiveMonitorIndex = monitorIndex;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        UpdatePlaybackState();
        return true;
    }

    public string? ApplyDynamicScene(string sceneId, int monitorIndex = -1)
    {
        _dynamicSceneStore.Load();
        var recipe = _dynamicSceneStore.FindById(sceneId);
        if (recipe is null)
            return "Dynamic scene not found.";

        var err = PreviewDynamicScene(recipe, monitorIndex);
        if (err is not null)
            return err;

        _settings.ActiveWallpaperKind = WallpaperKind.DynamicScene;
        _settings.ActiveDynamicSceneId = recipe.Id;
        _settings.ActiveWallpaperPath = recipe.SourceImagePath;
        _settings.ActiveMonitorIndex = monitorIndex;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        _settings.Save(_paths);
        return null;
    }

    private string? PreviewDynamicScene(DynamicSceneRecipe recipe, int? monitorIndex = null)
    {
        recipe = DynamicSceneStore.Normalize(recipe);
        var validation = WallpaperValidator.ValidateFile(recipe.SourceImagePath);
        if (!validation.IsValid || validation.IsVideo)
            return validation.IsVideo ? "Dynamic scenes require a static image source." : validation.Reason;

        try
        {
            _decoder?.Dispose();
            _decoder = null;
            _physicsCompositor.Clear();
            if (monitorIndex.HasValue)
                _targetOutputIndex = monitorIndex.Value;
            _safeModeStopped = false;
            _interactiveActive = false;
            _activeShaderKey = null;
            ReleaseWebHosts();
            _lastRenderError = null;

            _mouseTracker ??= new DesktopMouseTracker(_canvasBounds);
            _mouseTracker.UpdateBounds(_canvasBounds);

            EnsureEffectGraphs();

            foreach (var eg in _effectGraphs)
                eg.EnsureSceneLoaded(_paths, recipe);

            if (!string.Equals(_cachedDynamicSourcePath, recipe.SourceImagePath, StringComparison.OrdinalIgnoreCase))
            {
                using var staticDec = new StaticImageDecoder(recipe.SourceImagePath);
                if (staticDec.TryReadNextFrame(out var baseFrame))
                    SaveAndApplyStaticFallback(baseFrame);

                _cachedDynamicSourcePath = recipe.SourceImagePath;
            }

            _activeDynamicRecipe = recipe;
            _dynamicSceneActive = true;

            var fpsCap = Math.Clamp(_settings.FpsCap, 5, 120);
            if (_settings.TurboMode)
                fpsCap = Math.Min(fpsCap, 24);
            _frameTimer.Interval = Math.Max(16, 1000 / fpsCap);
            UpdatePlaybackState();
            return null;
        }
        catch (Exception ex)
        {
            _dynamicSceneActive = false;
            _activeDynamicRecipe = null;
            _cachedDynamicSourcePath = null;
            foreach (var eg in _effectGraphs)
                eg.ReleaseSceneResources();
            TriggerStaticFallback($"Dynamic scene error: {ex.Message}");
            return ex.Message;
        }
    }

    private void EnsureEffectGraphs()
    {
        if (_effectGraphs.Count == _outputs.Count)
            return;

        foreach (var eg in _effectGraphs)
            eg.Dispose();
        _effectGraphs.Clear();
        foreach (var (_, presenter) in _outputs)
            _effectGraphs.Add(new EffectsRenderGraph(presenter));
    }

    public string? ApplyWebWallpaper(string webId, int monitorIndex = -1)
    {
        _webWallpaperStore.Load();
        var entry = _webWallpaperStore.FindById(webId) ?? BuiltInWebPresets.ResolveEntry(webId);
        if (entry is null || !Directory.Exists(entry.RootDir))
            return "Web wallpaper not found.";

        try
        {
            _decoder?.Dispose();
            _decoder = null;
            _physicsCompositor.Clear();
            _targetOutputIndex = monitorIndex;
            _safeModeStopped = false;
            _interactiveActive = false;
            _dynamicSceneActive = false;
            _activeDynamicRecipe = null;
            _cachedDynamicSourcePath = null;
            _activeShaderKey = null;
            foreach (var eg in _effectGraphs)
                eg.ReleaseSceneResources();
            _frameTimer.Stop();
            _lastRenderError = null;

            if (_webHosts.Count != _outputs.Count)
            {
                ReleaseWebHosts();
                foreach (var (host, presenter) in _outputs)
                {
                    presenter.ReleaseStagingTexture();
                    _webHosts.Add(new WebWallpaperHost(host, _paths));
                }
            }

            _webInputForwarder ??= new DesktopWebInputForwarder(ResolveWebInputTarget);
            _activeWebEntry = entry;
            _webActive = true;

            for (var i = 0; i < _webHosts.Count; i++)
            {
                if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    _ = _webHosts[i].LoadAsync(entry);
            }

            if (!string.IsNullOrWhiteSpace(entry.PreviewImagePath) && File.Exists(entry.PreviewImagePath))
            {
                using var staticDec = new StaticImageDecoder(entry.PreviewImagePath);
                if (staticDec.TryReadNextFrame(out var previewFrame))
                    SaveAndApplyStaticFallback(previewFrame);
            }

            _settings.ActiveWallpaperKind = WallpaperKind.Web;
            _settings.ActiveWebWallpaperId = entry.Id;
            _settings.ActiveMonitorIndex = monitorIndex;
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            _settings.Save(_paths);

            UpdatePlaybackState();
            return null;
        }
        catch (Exception ex)
        {
            ReleaseWebHosts();
            TriggerStaticFallback($"Web wallpaper error: {ex.Message}");
            return ex.Message;
        }
    }

    private (nint TargetHwnd, Rectangle ScreenBounds) ResolveWebInputTarget(Point pt)
    {
        for (var i = 0; i < _webHosts.Count; i++)
        {
            if (_targetOutputIndex >= 0 && _targetOutputIndex != i)
                continue;

            var bounds = _outputs[i].Host.ScreenBounds;
            if (bounds.Contains(pt))
                return (_webHosts[i].GetInputTargetHwnd(), bounds);
        }

        return (nint.Zero, Rectangle.Empty);
    }

    private void ReleaseWebHosts()
    {
        _webActive = false;
        _activeWebEntry = null;
        _webInputForwarder?.Dispose();
        _webInputForwarder = null;

        foreach (var wh in _webHosts)
            wh.Dispose();
        _webHosts.Clear();
    }

    private void EnsureShaderPresenters()
    {
        if (_shaderPresenters.Count == _outputs.Count)
            return;

        ReleaseWebHosts();

        foreach (var sp in _shaderPresenters)
            sp.Dispose();
        _shaderPresenters.Clear();

        foreach (var eg in _effectGraphs)
            eg.Dispose();
        _effectGraphs.Clear();
        foreach (var (_, presenter) in _outputs)
            _shaderPresenters.Add(new ShaderEffectPresenter(presenter));
    }

    private void TriggerStaticFallback(string reason)
    {
        if (_safeModeStopped)
            return;

        var wasWebOrInteractive = _webActive || _interactiveActive;
        _safeModeStopped = true;
        _interactiveActive = false;
        _dynamicSceneActive = false;
        _activeDynamicRecipe = null;
        _cachedDynamicSourcePath = null;
        ReleaseWebHosts();
        foreach (var eg in _effectGraphs)
            eg.ReleaseSceneResources();
        _lastRenderError = reason;
        _frameTimer.Stop();
        _decoder?.Dispose();
        _decoder = null;
        if (_mouseTracker is not null)
            _mouseTracker.IsPaused = true;

        var fallbackPath = wasWebOrInteractive
            ? (ResolveBestStaticWallpaperPath() ?? Path.Combine(_paths.FallbackDir, "current.png"))
            : Path.Combine(_paths.FallbackDir, "current.png");
        if (!File.Exists(fallbackPath))
            fallbackPath = ResolveBestStaticWallpaperPath() ?? fallbackPath;
        DesktopFallback.ApplyStaticFallback(fallbackPath);
        foreach (var (host, presenter) in _outputs)
        {
            presenter.ReleaseStagingTexture();
            host.Hide();
        }

        UpdatePlaybackState();
        _trayIcon.ShowBalloonTip(4000, AppDefaults.TemporaryName, reason, ToolTipIcon.Warning);
    }

    private void UpdatePlaybackState()
    {
        var anyPause = _userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused || _safeModeStopped;
        var hasVideo = _interactiveActive || _dynamicSceneActive || _decoder is { IsStatic: false };
        var needsPhysicsLoop = (_decoder is null || _decoder.IsStatic) && _physicsEnabled && !_interactiveActive && !_dynamicSceneActive && !_webActive;
        var gameOrLoadPaused = (_occludedPaused || _loadPaused) && (hasVideo || needsPhysicsLoop || _webActive);

        if (gameOrLoadPaused && !_gameStaticApplied)
        {
            _gameStaticApplied = true;
            var bestStatic = ResolveBestStaticWallpaperPath();
            if (!string.IsNullOrWhiteSpace(bestStatic))
                DesktopFallback.ApplyStaticFallback(bestStatic);
        }
        else if (!gameOrLoadPaused && _gameStaticApplied)
        {
            _gameStaticApplied = false;
        }

        if (_webInputForwarder is not null)
            _webInputForwarder.IsPaused = anyPause || !_webActive;

        if (_webActive)
        {
            _frameTimer.Stop();
            for (var i = 0; i < _outputs.Count; i++)
            {
                var shouldShow = !anyPause && (_targetOutputIndex < 0 || _targetOutputIndex == i);
                if (shouldShow && !_outputs[i].Host.Visible)
                    _outputs[i].Host.Show();
                else if (!shouldShow && _outputs[i].Host.Visible)
                    _outputs[i].Host.Hide();

                if (i < _webHosts.Count)
                    _ = _webHosts[i].SetPausedAsync(anyPause || !shouldShow);
            }
        }
        else if (anyPause || (!hasVideo && !needsPhysicsLoop))
        {
            _frameTimer.Stop();
            if (gameOrLoadPaused || (!hasVideo && !needsPhysicsLoop))
            {
                foreach (var eg in _effectGraphs)
                    eg.TrimRenderTargets();

                foreach (var (host, presenter) in _outputs)
                {
                    presenter.ReleaseStagingTexture();
                    host.Hide();
                }
            }
        }
        else
        {
            for (var i = 0; i < _outputs.Count; i++)
            {
                var shouldShow = _targetOutputIndex < 0 || _targetOutputIndex == i;
                if (shouldShow && !_outputs[i].Host.Visible)
                    _outputs[i].Host.Show();
                else if (!shouldShow && _outputs[i].Host.Visible)
                    _outputs[i].Host.Hide();
            }
            _lastFrameTicks = _frameClock.ElapsedTicks;
            _frameTimer.Start();
        }

        if (_mouseTracker is not null && !_webActive)
        {
            var cursorActive = (_interactiveActive && _settings.InteractiveCursorReactive)
                || (_dynamicSceneActive && (_activeDynamicRecipe?.Camera.CursorReactive ?? true));
            _mouseTracker.IsPaused = anyPause || !cursorActive;
        }

        if (anyPause && (DateTimeOffset.UtcNow - _lastTrimUtc).TotalSeconds >= 10)
        {
            _lastTrimUtc = DateTimeOffset.UtcNow;
            _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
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

    private void EnsureColliderTrackerState()
    {
        if (_physicsEnabled)
        {
            if (_colliderTracker is null && _outputs.Count > 0)
            {
                _colliderTracker = new DesktopColliderTracker(_outputs[0].Host.Handle, _canvasBounds);
                _colliderTracker.CollidersUpdated += colliders => _physicsWorld.UpdateColliders(colliders);
                _colliderTracker.RefreshNow(force: true);
            }
        }
        else if (_colliderTracker is not null)
        {
            _colliderTracker.Dispose();
            _colliderTracker = null;
        }
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_dynamicSceneActive && _activeDynamicRecipe is not null && _effectGraphs.Count == _outputs.Count)
        {
            try
            {
                var dynTicks = _frameClock.ElapsedTicks;
                var dynDt = Math.Clamp((float)(dynTicks - _lastFrameTicks) / Stopwatch.Frequency, 0.001f, 0.1f);
                _lastFrameTicks = dynTicks;
                var timeSec = (float)dynTicks / Stopwatch.Frequency;

                var mouse = _mouseTracker is not null
                    ? _mouseTracker.Sample()
                    : (X: 0.5f, Y: 0.5f, ClickX: 0.5f, ClickY: 0.5f, ClickAge: 10f, VelX: 0f, VelY: 0f);

                var effectiveRecipe = _settings.TurboMode
                    ? _activeDynamicRecipe with { QualityProfile = RenderQualityProfile.Turbo }
                    : _activeDynamicRecipe;

                var presentedFirst = false;
                for (var i = 0; i < _effectGraphs.Count; i++)
                {
                    if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    {
                        _effectGraphs[i].RenderFrame(
                            effectiveRecipe,
                            _settings.FitMode,
                            timeSec,
                            dynDt,
                            mouse.X,
                            mouse.Y,
                            mouse.ClickX,
                            mouse.ClickY,
                            mouse.ClickAge,
                            syncVBlank: !presentedFirst);
                        presentedFirst = true;
                    }
                }
            }
            catch (Exception)
            {
                TriggerStaticFallback("Dynamic scene shader error; switched to static fallback.");
            }
            return;
        }

        if (_interactiveActive && _shaderPresenters.Count == _outputs.Count)
        {
            try
            {
                var interactiveTicks = _frameClock.ElapsedTicks;
                var interactiveDt = Math.Clamp((float)(interactiveTicks - _lastFrameTicks) / Stopwatch.Frequency, 0.001f, 0.1f);
                _lastFrameTicks = interactiveTicks;
                var timeSec = (float)interactiveTicks / Stopwatch.Frequency;

                var mouse = _mouseTracker is not null
                    ? _mouseTracker.Sample()
                    : (X: 0.5f, Y: 0.5f, ClickX: 0.5f, ClickY: 0.5f, ClickAge: 10f, VelX: 0f, VelY: 0f);

                System.Numerics.Vector4? customOverride = null;
                System.Numerics.Vector4? extraParams = null;
                Span<System.Numerics.Vector4> dragonJoints = stackalloc System.Numerics.Vector4[8];
                var hasDragon = false;

                if (string.Equals(_activeShaderKey, "white_dragon", StringComparison.OrdinalIgnoreCase))
                {
                    var aspect = _outputs.Count > 0
                        ? (float)_outputs[0].Presenter.TargetWidth / Math.Max(1, _outputs[0].Presenter.TargetHeight)
                        : 16f / 9f;
                    _whiteDragon.Step(interactiveDt, aspect, mouse.X, mouse.Y, (float)_settings.InteractiveSpeed, _settings.InteractiveCursorReactive, dragonJoints);
                    extraParams = new System.Numerics.Vector4(_whiteDragon.FlapPhase, (float)_settings.InteractiveDifficulty, _whiteDragon.LightningAge, _whiteDragon.LightningSeed);
                    hasDragon = true;
                }
                else
                {
                    extraParams = new System.Numerics.Vector4(0f, (float)_settings.InteractiveDifficulty, _settings.InteractiveStyleIndex, 0f);
                }

                var presentedFirst = false;
                for (var i = 0; i < _shaderPresenters.Count; i++)
                {
                    if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    {
                        _shaderPresenters[i].RenderFrame(
                            timeSec,
                            interactiveDt,
                            mouse.X,
                            mouse.Y,
                            mouse.ClickX,
                            mouse.ClickY,
                            mouse.ClickAge,
                            (float)_settings.InteractiveSpeed,
                            (float)_settings.InteractiveIntensity,
                            _settings.InteractiveAccentHex,
                            _settings.InteractiveCursorReactive,
                            syncVBlank: !presentedFirst,
                            customOverride: customOverride,
                            extraParams: extraParams,
                            dragonJoints: hasDragon ? dragonJoints : default);
                        presentedFirst = true;
                    }
                }
            }
            catch (Exception)
            {
                TriggerStaticFallback("Interactive shader error; switched to static fallback.");
            }
            return;
        }

        if (_decoder is { IsStatic: false })
        {
            try
            {
                if (!_decoder.TryReadNextFrame(out var frame))
                {
                    _decoder.SeekToStart();
                    if (!_decoder.TryReadNextFrame(out frame))
                        return;
                }

                PresentSafe(frame);
            }
            catch (Exception)
            {
                TriggerStaticFallback("Video decode error; switched to static fallback.");
            }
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
            var presentedFirst = false;
            for (var i = 0; i < _outputs.Count; i++)
            {
                if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                {
                    _outputs[i].Presenter.PresentFrame(frame, syncVBlank: !presentedFirst);
                    presentedFirst = true;
                }
            }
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

    private string SaveFallbackPng(in DecodedFrame frame)
    {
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
        return fallbackPath;
    }

    private void SaveAndApplyStaticFallback(in DecodedFrame frame)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || frame.BgraPixels.Length == 0)
            return;

        var fallbackPath = SaveFallbackPng(frame);
        DesktopFallback.ApplyStaticFallback(fallbackPath);
    }

    private string? ResolveBestStaticWallpaperPath()
    {
        var monIdx = _targetOutputIndex >= 0 ? _targetOutputIndex : 0;
        if (_settings.PerMonitorStaticWallpapers.TryGetValue(monIdx, out var perMonPath) &&
            IsValidStaticImageFile(perMonPath))
        {
            return perMonPath;
        }

        foreach (var kv in _settings.PerMonitorStaticWallpapers)
        {
            if (IsValidStaticImageFile(kv.Value))
                return kv.Value;
        }

        if (IsValidStaticImageFile(_settings.ActiveWallpaperPath))
            return _settings.ActiveWallpaperPath;

        _libraryStore.Load();
        var bestLibrary = _libraryStore.Entries
            .Where(e => e.Kind == WallpaperKind.Static && IsValidStaticImageFile(e.StoredPath))
            .OrderByDescending(e => (long)e.Width * e.Height)
            .ThenByDescending(e => e.FileSizeBytes)
            .FirstOrDefault();

        if (bestLibrary is not null)
            return bestLibrary.StoredPath;

        var currentFallback = Path.Combine(_paths.FallbackDir, "current.png");
        return File.Exists(currentFallback) ? currentFallback : null;
    }

    private static bool IsValidStaticImageFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".bmp";
    }

    private static Icon CreateMinimalTrayIcon()
    {
        using var stream = typeof(TrayApplicationContext).Assembly.GetManifestResourceStream("ProjectWall.Renderer.Assets.ProjectWall.ico");
        if (stream is not null)
            return new Icon(stream, 16, 16);

        using var bmp = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        using var blue = new SolidBrush(Color.FromArgb(0x25, 0x63, 0xEB));
        g.FillRectangle(blue, 2, 3, 12, 8);
        return Icon.FromHandle(bmp.GetHicon());
    }

    private bool _quitRequested;

    private void RequestQuit()
    {
        if (_quitRequested || _disposed)
            return;

        _quitRequested = true;
        try { _trayIcon.Visible = false; } catch { }
        // Defer ExitThread until ContextMenuStrip finishes closing its Win32 menu loop.
        _uiSyncContext.Post(_ =>
        {
            try { ExitThread(); }
            catch { Application.Exit(); }
        }, null);
    }

    protected override void ExitThreadCore()
    {
        try { _trayIcon.Visible = false; } catch { }
        try
        {
            if (!_settings.ShowDesktopIcons)
                DesktopIconsHelper.SetDesktopIconsVisible(true);
        }
        catch
        {
        }

        try
        {
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            _settings.Save(_paths);
        }
        catch
        {
        }

        try { _crashGuard.MarkCleanExit(); } catch { }
        try { DisposeResources(); } catch { }
        base.ExitThreadCore();
    }

    private void OnTelemetryTick(object? sender, EventArgs e)
    {
        if (_disposed || !_webActive || _webHosts.Count == 0)
            return;

        if (!string.Equals(_activeWebEntry?.Id, "preset_reactor_core", StringComparison.OrdinalIgnoreCase))
            return;

        if (_userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused)
            return;

        var (cpu, gpu, ramPct, ramUsedGb, ramTotalGb, netType) = _watchdog.SampleSystemTelemetry();
        for (var i = 0; i < _webHosts.Count; i++)
        {
            if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                _ = _webHosts[i].UpdateSystemTelemetryAsync(cpu, gpu, ramPct, ramUsedGb, ramTotalGb, netType);
        }
    }

    private void DisposeResources()
    {
        if (_disposed)
            return;

        _disposed = true;
        static void SafeDispose(Action action)
        {
            try { action(); } catch { }
        }

        SafeDispose(() => _ipcServer.Dispose());
        SafeDispose(() => { _telemetryTimer.Stop(); _telemetryTimer.Dispose(); });
        SafeDispose(() => { _playlistTimer.Stop(); _playlistTimer.Dispose(); });
        SafeDispose(() => { _frameTimer.Stop(); _frameTimer.Dispose(); });
        SafeDispose(() => _folderWatcher.Dispose());
        SafeDispose(() => _dynamicSceneStore.Dispose());
        SafeDispose(() => _webWallpaperStore.Dispose());
        SafeDispose(ReleaseWebHosts);
        SafeDispose(() => _watchdog.Dispose());
        SafeDispose(() => _systemMonitor.Dispose());
        SafeDispose(() => _occlusionMonitor.Dispose());
        SafeDispose(() => _colliderTracker?.Dispose());
        SafeDispose(() => _mouseTracker?.Dispose());
        SafeDispose(() => _decoder?.Dispose());

        foreach (var sp in _shaderPresenters)
            SafeDispose(sp.Dispose);
        _shaderPresenters.Clear();

        foreach (var eg in _effectGraphs)
            SafeDispose(eg.Dispose);
        _effectGraphs.Clear();

        foreach (var (host, presenter) in _outputs)
        {
            SafeDispose(presenter.Dispose);
            SafeDispose(host.DetachFromDesktop);
            SafeDispose(host.Dispose);
        }
        _outputs.Clear();

        SafeDispose(() =>
        {
            _trayIcon.Visible = false;
            var trayIcon = _trayIcon.Icon;
            _trayIcon.Icon = null;
            trayIcon?.Dispose();
            _trayIcon.Dispose();
        });
    }
}
