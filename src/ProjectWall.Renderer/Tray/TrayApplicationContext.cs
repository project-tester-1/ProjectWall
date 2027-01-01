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
    private readonly EventWaitHandle _uiShutdownEvent;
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
    private readonly Dictionary<int, IMediaDecoder> _slotDecoders = [];
    private readonly Dictionary<int, string> _slotShaderKeys = [];
    private readonly Dictionary<int, DynamicSceneRecipe> _slotDynamicRecipes = [];
    private readonly Dictionary<int, WebWallpaperEntry> _slotWebEntries = [];
    private readonly Dictionary<int, DateTimeOffset> _slotNextSlideUtc = [];
    private readonly Dictionary<int, int> _slotSlideIndex = [];
    private readonly HashSet<int> _staticMonitors = [];
    private readonly DateTimeOffset _startedAtUtc = DateTimeOffset.UtcNow;
    private readonly List<string> _errorHistory = [];
    private long _fpsSampleTicks;
    private int _fpsFrameCount;
    private double _measuredFps;
    private bool _powerStaticApplied;
    private bool _startedOnBatteryDeferred;
    private bool _disposed;
    private bool _appliedShowDesktopIcons;
    private bool _appliedStartWithWindows;
    private string _appliedWatchedFoldersKey = string.Empty;
    private int _fallbackSeq;
    private readonly SemaphoreSlim _fallbackGate = new(1, 1);

    public TrayApplicationContext(AppPaths paths, string? initialWallpaperPath = null)
    {
        _paths = paths;
        _paths.EnsureDirectoriesExist();
        _settings = AppSettings.Load(_paths);
        if (string.IsNullOrWhiteSpace(_settings.OriginalWindowsWallpaperPath))
        {
            var currentWin = DesktopFallback.GetCurrentWindowsWallpaperPath();
            if (!string.IsNullOrWhiteSpace(currentWin))
            {
                _settings.OriginalWindowsWallpaperPath = currentWin;
                _settings.Save(_paths);
            }
        }
        _physicsEnabled = _settings.DesktopPhysicsEnabled;

        _crashGuard = new CrashLoopGuard(_paths.LogsDir);
        _safeModeStopped = _crashGuard.RecordStartupAndCheckSafeMode();

        _libraryStore = new LibraryStore(_paths);
        _dynamicSceneStore = new DynamicSceneStore(_paths);
        _webWallpaperStore = new WebWallpaperStore(_paths);
        _folderWatcher = new FolderWatcherService(_paths, _libraryStore);
        _folderWatcher.UpdateFolders(_settings.WatchedFolderConfigs);
        _appliedWatchedFoldersKey = BuildWatchedFoldersKey(_settings.WatchedFolderConfigs);

        StartupManager.ApplyStartupSetting(_paths, _settings.StartWithWindows, Environment.ProcessPath ?? string.Empty);
        _appliedStartWithWindows = _settings.StartWithWindows;
        _appliedShowDesktopIcons = _settings.ShowDesktopIcons;

        RebuildOutputs(_settings.MonitorMode);
        _uiSyncContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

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
        var exitItem = new ToolStripMenuItem("Quit ProjectWall", null, (_, _) => RequestQuit(notifyUi: true));

        _uiShutdownEvent = new EventWaitHandle(false, EventResetMode.ManualReset, IpcProtocol.GetUiShutdownEventName());
        try { _uiShutdownEvent.Reset(); } catch { }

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
        _occlusionMonitor.UpdateMonitorTargets(
            _outputs.Select(o => o.Host.Handle),
            _outputs.Select(o => o.Host.ScreenBounds).ToList());
        _occlusionMonitor.OcclusionChanged += occluded =>
        {
            _occludedPaused = occluded;
            UpdatePlaybackState();
        };
        _occlusionMonitor.PerMonitorOcclusionChanged += UpdatePlaybackState;

        _systemMonitor = new SystemStateMonitor(_settings.PauseOnBattery);
        _systemMonitor.StateChanged += () =>
        {
            var prevRestricted = _powerOrLockPaused;
            _powerOrLockPaused = _systemMonitor.IsSessionLocked || _systemMonitor.IsPowerRestricted;
            if (prevRestricted && !_powerOrLockPaused && (_powerStaticApplied || _startedOnBatteryDeferred))
            {
                if (_settings.AutoResumeFromBattery)
                {
                    _powerStaticApplied = false;
                    _startedOnBatteryDeferred = false;
                    RestoreSavedWallpapers();
                    return;
                }
            }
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

        if (_safeModeStopped)
        {
            RecordRenderError("Safe Static Mode activated after repeated unexpected renderer restarts.");
            var fallbackPath = ResolvePowerStaticFallbackPath() ?? Path.Combine(_paths.FallbackDir, "current.png");
            DesktopFallback.ApplyStaticFallback(fallbackPath);
            _trayIcon.ShowBalloonTip(4000, AppDefaults.TemporaryName, "Safe Static Mode active after repeated restarts.", ToolTipIcon.Warning);
        }
        else if (_systemMonitor.IsPowerRestricted)
        {
            _startedOnBatteryDeferred = true;
            ApplyPowerStaticFallback();
        }
        else if (!string.IsNullOrWhiteSpace(initialWallpaperPath) && File.Exists(initialWallpaperPath))
        {
            LoadWallpaper(initialWallpaperPath, _settings.ActiveMonitorIndex);
        }
        else
        {
            RestoreSavedWallpapers();
        }

        UpdatePlaybackState();
        if (!_settings.ShowDesktopIcons)
            DesktopIconsHelper.SetDesktopIconsVisible(false);
        _ipcServer = new IpcServer(HandleIpcRequest);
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
            case MultiMonitorMode.PerDisplay:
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

        for (var i = 0; i < targets.Count; i++)
        {
            var rect = targets[i];
            var host = new DesktopHostWindow(rect);
            host.AttachToDesktop(rect);
            var slot = _settings.MonitorSlots.TryGetValue(i, out var s) ? s : null;
            var fit = mode == MultiMonitorMode.Span ? WallpaperFitMode.Span : (slot?.FitMode ?? _settings.FitMode);
            var presenter = new D3D11Presenter(host.Handle, rect.Width, rect.Height)
            {
                FitMode = fit,
                OffsetX = slot?.OffsetX ?? _settings.WallpaperOffsetX,
                OffsetY = slot?.OffsetY ?? _settings.WallpaperOffsetY
            };
            _outputs.Add((host, presenter));
        }

        _occlusionMonitor?.UpdateMonitorTargets(
            _outputs.Select(o => o.Host.Handle),
            _outputs.Select(o => o.Host.ScreenBounds).ToList());
    }

    private IpcResponse HandleIpcRequest(IpcRequest request)
    {
        if (request.Command == IpcCommandType.GetStatus)
        {
            var isLive = _interactiveActive || _dynamicSceneActive || _webActive || _decoder is { IsStatic: false } || _physicsEnabled
                || _slotDecoders.Count > 0 || _slotShaderKeys.Count > 0 || _slotDynamicRecipes.Count > 0 || _slotWebEntries.Count > 0;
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
            var isLive = _interactiveActive || _dynamicSceneActive || _webActive || _decoder is { IsStatic: false } || _physicsEnabled
                || _slotDecoders.Count > 0 || _slotShaderKeys.Count > 0 || _slotDynamicRecipes.Count > 0 || _slotWebEntries.Count > 0;
            var state = _safeModeStopped
                ? "Error"
                : !isLive
                    ? "Running (Static)"
                    : (_userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused)
                        ? "Paused"
                        : "Running";
            var pauseReason = _safeModeStopped
                ? "UnexpectedFailure: Safe fallback activated"
                : !isLive
                    ? "None"
                    : _userPaused
                        ? "Intentional: Paused by user"
                        : _powerOrLockPaused
                            ? (_systemMonitor.IsSessionLocked ? "Intentional: Windows session locked" : "Intentional: Battery power saving")
                            : _occludedPaused
                                ? "Intentional: Fullscreen or occluded window"
                                : _loadPaused
                                    ? "Intentional: CPU/GPU load threshold"
                                    : "None";
            var engine = _safeModeStopped
                ? "Safe Static Fallback"
                : (_webActive || _slotWebEntries.Count > 0)
                    ? "Sandboxed HTML5 Engine"
                    : (_dynamicSceneActive || _slotDynamicRecipes.Count > 0)
                        ? "Direct3D 11 + Effects Graph"
                        : (_interactiveActive || _slotShaderKeys.Count > 0)
                            ? "Direct3D 11 + HLSL Shader"
                            : (_decoder is { IsStatic: false } || _slotDecoders.Count > 0)
                                ? "Direct3D 11 + Media Foundation"
                                : "Windows IDesktopWallpaper (Static)";
            var effectiveCap = _settings.TurboMode ? Math.Min(_settings.FpsCap, 24) : _settings.FpsCap;
            var currentFps = state == "Running"
                ? ((_webActive || _slotWebEntries.Count > 0) && _measuredFps <= 0.1 ? effectiveCap : Math.Round(_measuredFps, 1))
                : 0.0;
            var uptimeSeconds = (long)Math.Max(0, (DateTimeOffset.UtcNow - _startedAtUtc).TotalSeconds);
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
                Math.Round(ResourceWatchdog.SampleProcessTreeMemoryMb(), 1),
                activeName,
                _lastRenderError ?? "None",
                effectiveCap,
                _physicsEnabled,
                CurrentFps: currentFps,
                UptimeSeconds: uptimeSeconds,
                Engine: engine,
                PauseReason: pauseReason,
                LastRestartUtc: _startedAtUtc,
                ErrorHistory: _errorHistory.ToList());
            return new IpcResponse(true, JsonSerializer.Serialize(diag));
        }

        if (request.Command == IpcCommandType.Shutdown)
        {
            try { _crashGuard.MarkCleanExit(); } catch { }
            _uiSyncContext.Post(_ => RequestQuit(notifyUi: false), null);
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
                            if (_webActive || _slotWebEntries.Count > 0)
                            {
                                for (var i = 0; i < _webHosts.Count; i++)
                                {
                                    if ((_webActive && (_targetOutputIndex < 0 || _targetOutputIndex == i)) || _slotWebEntries.ContainsKey(i))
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
                        if (!_interactiveActive && !_dynamicSceneActive && !_webActive && _decoder is not { IsStatic: false } && !_physicsEnabled
                            && _slotDecoders.Count == 0 && _slotShaderKeys.Count == 0 && _slotDynamicRecipes.Count == 0 && _slotWebEntries.Count == 0)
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

        return tcs.Task.Wait(TimeSpan.FromSeconds(10))
            ? tcs.Task.Result
            : new IpcResponse(false, "Renderer UI thread timed out.");
    }

    private void ReloadSettingsFromDisk()
    {
        var previousMode = _settings.MonitorMode;
        _settings = AppSettings.Load(_paths);
        if (string.IsNullOrWhiteSpace(_settings.OriginalWindowsWallpaperPath))
        {
            var currentWin = DesktopFallback.GetCurrentWindowsWallpaperPath();
            if (!string.IsNullOrWhiteSpace(currentWin))
            {
                _settings.OriginalWindowsWallpaperPath = currentWin;
                _settings.Save(_paths);
            }
        }
        _physicsEnabled = _settings.DesktopPhysicsEnabled;
        _physicsMenuItem.Text = _physicsEnabled ? "Desktop Physics: On" : "Desktop Physics: Off";
        _desktopIconsMenuItem.Text = _settings.ShowDesktopIcons ? "Desktop Icons: Shown" : "Desktop Icons: Hidden";
        if (_appliedShowDesktopIcons != _settings.ShowDesktopIcons)
        {
            DesktopIconsHelper.SetDesktopIconsVisible(_settings.ShowDesktopIcons);
            _appliedShowDesktopIcons = _settings.ShowDesktopIcons;
        }
        _systemMonitor.SetPauseOnBattery(_settings.PauseOnBattery);
        _watchdog.UpdatePolicy(new WatchdogPolicy
        {
            RamSoftWarningMb = (int)(_settings.WatchdogRamLimitMb * 0.8),
            RamHardLimitMb = _settings.WatchdogRamLimitMb,
            CpuPausePercent = _settings.CpuPausePercent,
            CpuResumePercent = _settings.CpuResumePercent,
            GpuPausePercent = _settings.GpuPausePercent,
            GpuResumePercent = _settings.GpuResumePercent
        });

        var watchedKey = BuildWatchedFoldersKey(_settings.WatchedFolderConfigs);
        if (!string.Equals(_appliedWatchedFoldersKey, watchedKey, StringComparison.Ordinal))
        {
            _folderWatcher.UpdateFolders(_settings.WatchedFolderConfigs);
            _appliedWatchedFoldersKey = watchedKey;
        }

        if (_appliedStartWithWindows != _settings.StartWithWindows)
        {
            StartupManager.ApplyStartupSetting(_paths, _settings.StartWithWindows, Environment.ProcessPath ?? string.Empty);
            _appliedStartWithWindows = _settings.StartWithWindows;
        }
        ConfigurePlaylistTimer();

        for (var i = 0; i < _outputs.Count; i++)
        {
            var slot = _settings.MonitorSlots.TryGetValue(i, out var s) ? s : null;
            _outputs[i].Presenter.FitMode = _settings.MonitorMode == MultiMonitorMode.Span
                ? WallpaperFitMode.Span
                : (slot?.FitMode ?? _settings.FitMode);
            _outputs[i].Presenter.OffsetX = slot?.OffsetX ?? _settings.WallpaperOffsetX;
            _outputs[i].Presenter.OffsetY = slot?.OffsetY ?? _settings.WallpaperOffsetY;
        }

        if (_settings.MonitorMode != previousMode)
        {
            RebuildOutputs(_settings.MonitorMode);
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);
            _colliderTracker?.UpdateMonitorBounds(_canvasBounds);
            if (_systemMonitor.IsPowerRestricted)
                ApplyPowerStaticFallback();
            else
                RestoreSavedWallpapers();
        }
        else if (_staticMonitors.Count > 0 || _settings.ActiveWallpaperKind == WallpaperKind.Static)
        {
            foreach (var monIdx in _staticMonitors.ToList())
            {
                if (_settings.MonitorSlots.TryGetValue(monIdx, out var s) &&
                    s.Kind == WallpaperKind.Static &&
                    IsValidStaticImageFile(s.TargetIdOrPath))
                {
                    DesktopWallpaperCom.SetStaticWallpaperForMonitor(monIdx, s.TargetIdOrPath!, s.FitMode);
                }
            }
        }

        EnsureColliderTrackerState();
        UpdatePlaybackState();
        if (_webActive || _slotWebEntries.Count > 0)
        {
            for (var i = 0; i < _webHosts.Count; i++)
            {
                if (_targetOutputIndex < 0 || _targetOutputIndex == i || _slotWebEntries.ContainsKey(i))
                    _ = _webHosts[i].SetPerformanceConfigAsync(_settings.FpsCap, _settings.TurboMode);
            }
        }
        _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
    }

    private void ConfigurePlaylistTimer()
    {
        _playlistTimer.Stop();
        var hasPerSlot = _settings.MonitorSlots.Any(kv => kv.Value.SlideshowEnabled);
        if (_settings.PlaylistEnabled || hasPerSlot)
        {
            var now = DateTimeOffset.UtcNow;
            if (_settings.PlaylistEnabled && !_slotNextSlideUtc.ContainsKey(-1))
                _slotNextSlideUtc[-1] = now.AddMinutes(Math.Clamp(_settings.PlaylistIntervalMinutes, 1, 1440));

            foreach (var kv in _settings.MonitorSlots)
            {
                if (kv.Value.SlideshowEnabled && !_slotNextSlideUtc.ContainsKey(kv.Key))
                    _slotNextSlideUtc[kv.Key] = now.AddMinutes(Math.Clamp(kv.Value.SlideshowIntervalMinutes, 1, 1440));
            }

            _playlistTimer.Interval = 5000;
            _playlistTimer.Start();
        }
    }

    private void AdvancePlaylist()
    {
        var now = DateTimeOffset.UtcNow;
        var hasPerSlot = _settings.MonitorSlots.Any(kv => kv.Value.SlideshowEnabled);
        if (hasPerSlot)
        {
            foreach (var kv in _settings.MonitorSlots.ToList())
            {
                if (!kv.Value.SlideshowEnabled)
                    continue;

                if (!_slotNextSlideUtc.TryGetValue(kv.Key, out var due) || now < due)
                    continue;

                var interval = Math.Clamp(kv.Value.SlideshowIntervalMinutes, 1, 1440);
                _slotNextSlideUtc[kv.Key] = now.AddMinutes(interval);
                AdvanceSlotSlideshow(kv.Key, kv.Value.SlideshowShuffle, kv.Value.SlideshowFilter);
            }
            return;
        }

        if (!_settings.PlaylistEnabled)
            return;

        if (_slotNextSlideUtc.TryGetValue(-1, out var globalDue) && now < globalDue)
            return;

        _slotNextSlideUtc[-1] = now.AddMinutes(Math.Clamp(_settings.PlaylistIntervalMinutes, 1, 1440));
        AdvanceSlotSlideshow(_settings.ActiveMonitorIndex, _settings.PlaylistShuffle, null);
    }

    private void AdvanceSlotSlideshow(int monitorIndex, bool shuffle, string? filter)
    {
        _libraryStore.Load();
        var candidates = _libraryStore.Entries.Where(e => File.Exists(e.StoredPath));
        if (!string.IsNullOrWhiteSpace(filter) && !string.Equals(filter, "All", StringComparison.OrdinalIgnoreCase))
        {
            candidates = candidates.Where(e =>
            {
                var meta = _settings.ItemMetadata.TryGetValue(e.Id, out var m) ? m : null;
                if (string.Equals(filter, "Favorites", StringComparison.OrdinalIgnoreCase))
                    return meta?.IsFavorite == true;
                if (string.Equals(filter, "Static", StringComparison.OrdinalIgnoreCase))
                    return !e.IsVideo && e.Kind == WallpaperKind.Static;
                if (string.Equals(filter, "Video", StringComparison.OrdinalIgnoreCase))
                    return e.IsVideo;
                return (meta?.Tags?.Contains(filter, StringComparer.OrdinalIgnoreCase) ?? false) ||
                       (meta?.Collections?.Contains(filter, StringComparer.OrdinalIgnoreCase) ?? false) ||
                       string.Equals(e.FolderName, filter, StringComparison.OrdinalIgnoreCase);
            });
        }

        var list = candidates.ToList();
        if (list.Count == 0)
            return;

        var currentIdx = _slotSlideIndex.TryGetValue(monitorIndex, out var prevIdx) ? prevIdx : _playlistIndex;
        var nextIdx = shuffle ? _playlistRng.Next(list.Count) : (currentIdx + 1) % list.Count;
        _slotSlideIndex[monitorIndex] = nextIdx;
        _playlistIndex = nextIdx;

        LoadWallpaper(list[nextIdx].StoredPath, monitorIndex);
    }

    private static (int MonitorIndex, string Path) ParseWallpaperPayload(string payload)
    {
        var sep = payload.IndexOf('|');
        if (sep > 0 && int.TryParse(payload[..sep], out var idx))
            return (idx, payload[(sep + 1)..]);

        return (-1, payload);
    }

    private void EnsureOutputsForTarget(int monitorIndex)
    {
        if (monitorIndex > 0 && _settings.MonitorMode == MultiMonitorMode.PrimaryOnly && Screen.AllScreens.Length > 1)
        {
            _settings.MonitorMode = MultiMonitorMode.PerDisplay;
            RebuildOutputs(MultiMonitorMode.PerDisplay);
            _physicsCompositor.SetBaseCanvas(_canvasBounds.Width, _canvasBounds.Height);
            _colliderTracker?.UpdateMonitorBounds(_canvasBounds);
        }
    }

    private void RecordMonitorSlot(int monitorIndex, WallpaperKind kind, string targetIdOrPath)
    {
        var count = Math.Max(1, Screen.AllScreens.Length);
        if (monitorIndex < 0)
        {
            for (var i = 0; i < count; i++)
            {
                var slot = _settings.MonitorSlots.TryGetValue(i, out var existing) ? existing : new MonitorSlotConfig { FitMode = _settings.FitMode };
                slot.Kind = kind;
                slot.TargetIdOrPath = targetIdOrPath;
                _settings.MonitorSlots[i] = slot;
            }
        }
        else
        {
            var slot = _settings.MonitorSlots.TryGetValue(monitorIndex, out var existing) ? existing : new MonitorSlotConfig { FitMode = _settings.FitMode };
            slot.Kind = kind;
            slot.TargetIdOrPath = targetIdOrPath;
            _settings.MonitorSlots[monitorIndex] = slot;
        }
    }

    private void ClearPerSlotMedia(int monitorIndex)
    {
        if (monitorIndex < 0)
        {
            foreach (var dec in _slotDecoders.Values)
                dec.Dispose();
            _slotDecoders.Clear();
            _slotShaderKeys.Clear();
            _slotDynamicRecipes.Clear();
            _slotWebEntries.Clear();
            _staticMonitors.Clear();
            return;
        }

        if (_slotDecoders.Remove(monitorIndex, out var oldDec))
            oldDec.Dispose();
        _slotShaderKeys.Remove(monitorIndex);
        _slotDynamicRecipes.Remove(monitorIndex);
        _slotWebEntries.Remove(monitorIndex);
        _staticMonitors.Remove(monitorIndex);
    }

    private void RestoreSavedWallpapers()
    {
        if (_settings.MonitorMode == MultiMonitorMode.PerDisplay && _settings.MonitorSlots.Count > 0)
        {
            var maxScreens = Math.Max(1, Screen.AllScreens.Length);
            var appliedAny = false;
            foreach (var kv in _settings.MonitorSlots.OrderBy(k => k.Key))
            {
                if (kv.Key < 0 || kv.Key >= maxScreens || string.IsNullOrWhiteSpace(kv.Value.TargetIdOrPath))
                    continue;

                appliedAny = true;
                switch (kv.Value.Kind)
                {
                    case WallpaperKind.DynamicScene:
                        ApplyDynamicScene(kv.Value.TargetIdOrPath, kv.Key);
                        break;
                    case WallpaperKind.Web:
                        ApplyWebWallpaper(kv.Value.TargetIdOrPath, kv.Key);
                        break;
                    case WallpaperKind.Interactive:
                        ApplyInteractivePreset(kv.Value.TargetIdOrPath, kv.Key);
                        break;
                    default:
                        if (File.Exists(kv.Value.TargetIdOrPath))
                            LoadWallpaper(kv.Value.TargetIdOrPath, kv.Key);
                        break;
                }
            }

            if (appliedAny)
                return;
        }

        var startWallpaper = _settings.ActiveWallpaperPath;
        if (_settings.ActiveWallpaperKind == WallpaperKind.DynamicScene &&
            !string.IsNullOrWhiteSpace(_settings.ActiveDynamicSceneId))
        {
            ApplyDynamicScene(_settings.ActiveDynamicSceneId, _settings.ActiveMonitorIndex);
        }
        else if (_settings.ActiveWallpaperKind == WallpaperKind.Web &&
                 !string.IsNullOrWhiteSpace(_settings.ActiveWebWallpaperId))
        {
            var webErr = ApplyWebWallpaper(_settings.ActiveWebWallpaperId, _settings.ActiveMonitorIndex);
            if (webErr is not null)
                ApplyPowerStaticFallback();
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
                LoadWallpaper(startWallpaper, _settings.ActiveMonitorIndex);
            else if (check.IsValid)
                LoadWallpaper(startWallpaper, _settings.ActiveMonitorIndex);
        }
    }

    private string? ResolvePowerStaticFallbackPath()
    {
        if (IsValidStaticImageFile(_settings.LastSavedStaticWallpaperPath))
            return _settings.LastSavedStaticWallpaperPath;

        var best = ResolveBestStaticWallpaperPath();
        if (!string.IsNullOrWhiteSpace(best))
            return best;

        if (IsValidStaticImageFile(_settings.OriginalWindowsWallpaperPath))
            return _settings.OriginalWindowsWallpaperPath;

        return DesktopFallback.GetWindowsDefaultWallpaperPath();
    }

    private void ApplyPowerStaticFallback()
    {
        _powerStaticApplied = true;
        var appliedPerMonitor = false;
        if (_settings.PerMonitorStaticWallpapers.Count > 0)
        {
            foreach (var kv in _settings.PerMonitorStaticWallpapers)
            {
                if (IsValidStaticImageFile(kv.Value))
                {
                    DesktopWallpaperCom.SetStaticWallpaperForMonitor(kv.Key, kv.Value, _settings.FitMode);
                    appliedPerMonitor = true;
                }
            }
        }

        if (!appliedPerMonitor)
        {
            var fallback = ResolvePowerStaticFallbackPath();
            if (!string.IsNullOrWhiteSpace(fallback))
                DesktopWallpaperCom.SetStaticWallpaperForMonitor(-1, fallback, _settings.FitMode);
        }
    }

    public string? LoadWallpaper(string filePath, int monitorIndex = -1)
    {
        var validation = WallpaperValidator.ValidateFile(filePath);
        if (!validation.IsValid)
        {
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Blocked: {validation.Reason}", ToolTipIcon.Warning);
            return validation.Reason;
        }

        EnsureOutputsForTarget(monitorIndex);
        var isPerSlotOnly = _settings.MonitorMode == MultiMonitorMode.PerDisplay && monitorIndex >= 0 && monitorIndex < _outputs.Count;

        _targetOutputIndex = isPerSlotOnly ? -1 : monitorIndex;
        _userPaused = false;
        _pauseMenuItem.Text = "Pause";
        _safeModeStopped = false;
        _loadPaused = false;
        _gameStaticApplied = false;
        _powerStaticApplied = false;
        _lastRenderError = null;
        _watchdog.Reset();

        if (!isPerSlotOnly)
        {
            _interactiveActive = false;
            _dynamicSceneActive = false;
            _activeDynamicRecipe = null;
            _cachedDynamicSourcePath = null;
            _activeShaderKey = null;
            ReleaseWebHosts(deferDispose: true);
            foreach (var eg in _effectGraphs)
                eg.ReleaseSceneResources();
            _frameTimer.Stop();
            _decoder?.Dispose();
            _decoder = null;
            ClearPerSlotMedia(-1);
        }
        else
        {
            ClearPerSlotMedia(monitorIndex);
            if (_webHosts.Count > monitorIndex)
                _ = _webHosts[monitorIndex].SetPausedAsync(true);
        }

        try
        {
            if (validation.Kind == WallpaperKind.Static && !_physicsEnabled)
            {
                var slotFit = monitorIndex >= 0 && _settings.MonitorSlots.TryGetValue(monitorIndex, out var slotCfg)
                    ? slotCfg.FitMode
                    : (_settings.MonitorMode == MultiMonitorMode.Span ? WallpaperFitMode.Span : _settings.FitMode);

                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp")
                {
                    DesktopWallpaperCom.SetStaticWallpaperForMonitor(monitorIndex, filePath, slotFit);
                }
                else
                {
                    using var staticDec = new StaticImageDecoder(filePath);
                    if (staticDec.TryReadNextFrame(out var frame))
                    {
                        var fallbackPath = SaveFallbackPng(frame);
                        DesktopWallpaperCom.SetStaticWallpaperForMonitor(monitorIndex, fallbackPath, slotFit);
                    }
                }

                if (!isPerSlotOnly)
                {
                    _physicsCompositor.Clear();
                    for (var i = 0; i < _outputs.Count; i++)
                    {
                        _outputs[i].Presenter.ReleaseStagingTexture();
                        _outputs[i].Host.Hide();
                        _staticMonitors.Add(i);
                    }
                }
                else
                {
                    _outputs[monitorIndex].Presenter.ReleaseStagingTexture();
                    _outputs[monitorIndex].Host.Hide();
                    _staticMonitors.Add(monitorIndex);
                }

                _settings.ActiveWallpaperPath = filePath;
                _settings.ActiveWallpaperKind = WallpaperKind.Static;
                _settings.LastSavedStaticWallpaperPath = filePath;
                _settings.ActiveMonitorIndex = monitorIndex;
                _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
                _settings.PerMonitorStaticWallpapers[monitorIndex] = filePath;
                RecordMonitorSlot(monitorIndex, WallpaperKind.Static, filePath);
                _settings.Save(_paths);
                UpdatePlaybackState();
                _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
                return null;
            }

            IMediaDecoder newDecoder = validation.Kind switch
            {
                WallpaperKind.Video => new MfVideoDecoder(filePath),
                WallpaperKind.AnimatedImage => new AnimatedImageDecoder(filePath, _settings.FpsCap),
                _ => new StaticImageDecoder(filePath)
            };

            if (newDecoder.TryReadNextFrame(out var firstFrame))
            {
                if (isPerSlotOnly)
                    _outputs[monitorIndex].Presenter.PresentFrame(firstFrame, syncVBlank: true);
                else
                    PresentSafe(firstFrame);

                QueueStaticFallback(firstFrame);

                if (newDecoder.IsStatic)
                    SetPhysicsBaseFromFrame(firstFrame);
                else
                    _physicsCompositor.Clear();
            }

            if (newDecoder.IsStatic)
            {
                newDecoder.Dispose();
            }
            else if (isPerSlotOnly)
            {
                _slotDecoders[monitorIndex] = newDecoder;
            }
            else
            {
                _decoder = newDecoder;
            }

            _settings.ActiveWallpaperPath = filePath;
            _settings.ActiveWallpaperKind = validation.Kind;
            _settings.ActiveMonitorIndex = monitorIndex;
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            RecordMonitorSlot(monitorIndex, validation.Kind, filePath);
            _settings.Save(_paths);

            var fpsCap = Math.Clamp(_settings.FpsCap, 5, 120);
            var activeDecoder = isPerSlotOnly ? (_slotDecoders.TryGetValue(monitorIndex, out var sd) ? sd : null) : _decoder;
            _frameTimer.Interval = activeDecoder is null
                ? Math.Max(16, 1000 / fpsCap)
                : Math.Max(1000 / fpsCap, (int)activeDecoder.FrameDuration.TotalMilliseconds);

            UpdatePlaybackState();
            _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
            return null;
        }
        catch (Exception ex)
        {
            if (!isPerSlotOnly)
            {
                _decoder?.Dispose();
                _decoder = null;
            }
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
            _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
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
        if (_webActive)
        {
            for (var i = 0; i < _webHosts.Count; i++)
            {
                if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    _ = _webHosts[i].SetPerformanceConfigAsync(_settings.FpsCap, _settings.TurboMode);
            }
        }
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
                if ((_webActive || _slotWebEntries.Count > 0) &&
                    ramMb < Math.Max(_settings.WatchdogRamLimitMb * 4.0, 2048.0))
                {
                    _watchdog.Reset();
                    _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
                    break;
                }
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
            EnsureOutputsForTarget(monitorIndex);
            var isPerSlotOnly = _settings.MonitorMode == MultiMonitorMode.PerDisplay && monitorIndex >= 0 && monitorIndex < _outputs.Count;

            _physicsCompositor.Clear();
            _targetOutputIndex = isPerSlotOnly ? -1 : monitorIndex;
            _userPaused = false;
            _pauseMenuItem.Text = "Pause";
            _loadPaused = false;
            _safeModeStopped = false;
            _gameStaticApplied = false;
            _powerStaticApplied = false;
            _lastRenderError = null;
            _watchdog.Reset();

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

            if (!isPerSlotOnly)
            {
                _decoder?.Dispose();
                _decoder = null;
                ClearPerSlotMedia(-1);
                ReleaseWebHosts(deferDispose: true);
                _dynamicSceneActive = false;
                _activeDynamicRecipe = null;
                _cachedDynamicSourcePath = null;
                foreach (var eg in _effectGraphs)
                    eg.ReleaseSceneResources();
            }
            else
            {
                ClearPerSlotMedia(monitorIndex);
                if (_webHosts.Count > monitorIndex)
                    _ = _webHosts[monitorIndex].SetPausedAsync(true);
            }

            if (_shaderPresenters.Count != _outputs.Count)
            {
                foreach (var sp in _shaderPresenters)
                    sp.Dispose();
                _shaderPresenters.Clear();
                foreach (var (_, presenter) in _outputs)
                    _shaderPresenters.Add(new ShaderEffectPresenter(presenter));
            }

            if (isPerSlotOnly)
            {
                _shaderPresenters[monitorIndex].SetPreset(preset.ShaderKey);
                _slotShaderKeys[monitorIndex] = preset.ShaderKey;
            }
            else
            {
                foreach (var sp in _shaderPresenters)
                    sp.SetPreset(preset.ShaderKey);
                _interactiveActive = true;
                _activeShaderKey = preset.ShaderKey;
            }

            if (string.Equals(preset.ShaderKey, "white_dragon", StringComparison.OrdinalIgnoreCase))
                _whiteDragon.Reset();

            _settings.ActiveWallpaperKind = WallpaperKind.Interactive;
            _settings.ActiveInteractivePresetId = preset.Id;
            _settings.ActiveMonitorIndex = monitorIndex;
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            RecordMonitorSlot(monitorIndex, WallpaperKind.Interactive, preset.Id);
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

        var isPerSlotOnly = _settings.MonitorMode == MultiMonitorMode.PerDisplay && monitorIndex >= 0 && monitorIndex < _outputs.Count;
        if (!isPerSlotOnly)
        {
            _decoder?.Dispose();
            _decoder = null;
            ClearPerSlotMedia(-1);
            _interactiveActive = false;
            _dynamicSceneActive = false;
            _activeDynamicRecipe = null;
            _cachedDynamicSourcePath = null;
            _activeShaderKey = null;
            foreach (var eg in _effectGraphs)
                eg.ReleaseSceneResources();
            _frameTimer.Stop();
        }
        else
        {
            ClearPerSlotMedia(monitorIndex);
        }

        if (_webHosts.Count != _outputs.Count)
        {
            ReleaseWebHosts();
            foreach (var (host, presenter) in _outputs)
            {
                presenter.ReleaseStagingTexture();
                _webHosts.Add(new WebWallpaperHost(host, _paths));
            }
        }

        _webInputForwarder ??= new DesktopWebInputForwarder(ResolveWebInputTarget, DispatchWebGameKey);
        var entry = new WebWallpaperEntry(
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

        if (isPerSlotOnly)
        {
            _slotWebEntries[monitorIndex] = entry;
            _ = _webHosts[monitorIndex].SetPerformanceConfigAsync(_settings.FpsCap, _settings.TurboMode);
            _ = _webHosts[monitorIndex].SetInteractiveParamsAsync(_settings.InteractiveSpeed, _settings.InteractiveIntensity, _settings.InteractiveCursorReactive);
            _ = _webHosts[monitorIndex].LoadAsync(entry);
        }
        else
        {
            _activeWebEntry = entry;
            _webActive = true;
            for (var i = 0; i < _webHosts.Count; i++)
            {
                if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                {
                    _ = _webHosts[i].SetPerformanceConfigAsync(_settings.FpsCap, _settings.TurboMode);
                    _ = _webHosts[i].SetInteractiveParamsAsync(_settings.InteractiveSpeed, _settings.InteractiveIntensity, _settings.InteractiveCursorReactive);
                    _ = _webHosts[i].LoadAsync(entry);
                }
            }
        }

        _settings.ActiveWallpaperKind = WallpaperKind.Interactive;
        _settings.ActiveInteractivePresetId = preset.Id;
        _settings.ActiveMonitorIndex = monitorIndex;
        _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
        RecordMonitorSlot(monitorIndex, WallpaperKind.Interactive, preset.Id);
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
        RecordMonitorSlot(monitorIndex, WallpaperKind.DynamicScene, recipe.Id);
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
            if (monitorIndex.HasValue)
                EnsureOutputsForTarget(monitorIndex.Value);

            var monIdx = monitorIndex ?? _targetOutputIndex;
            var isPerSlotOnly = _settings.MonitorMode == MultiMonitorMode.PerDisplay && monIdx >= 0 && monIdx < _outputs.Count;

            _physicsCompositor.Clear();
            if (monitorIndex.HasValue)
                _targetOutputIndex = isPerSlotOnly ? -1 : monitorIndex.Value;
            _userPaused = false;
            _pauseMenuItem.Text = "Pause";
            _loadPaused = false;
            _gameStaticApplied = false;
            _safeModeStopped = false;
            _powerStaticApplied = false;
            _lastRenderError = null;
            _watchdog.Reset();

            _mouseTracker ??= new DesktopMouseTracker(_canvasBounds);
            _mouseTracker.UpdateBounds(_canvasBounds);

            EnsureEffectGraphs();

            if (!isPerSlotOnly)
            {
                _decoder?.Dispose();
                _decoder = null;
                ClearPerSlotMedia(-1);
                _interactiveActive = false;
                _activeShaderKey = null;
                ReleaseWebHosts(deferDispose: true);
                foreach (var eg in _effectGraphs)
                    eg.EnsureSceneLoaded(_paths, recipe);
                _activeDynamicRecipe = recipe;
                _dynamicSceneActive = true;
            }
            else
            {
                ClearPerSlotMedia(monIdx);
                if (_webHosts.Count > monIdx)
                    _ = _webHosts[monIdx].SetPausedAsync(true);
                _effectGraphs[monIdx].EnsureSceneLoaded(_paths, recipe);
                _slotDynamicRecipes[monIdx] = recipe;
            }

            if (!string.Equals(_cachedDynamicSourcePath, recipe.SourceImagePath, StringComparison.OrdinalIgnoreCase))
            {
                QueueStaticFallbackFromFile(recipe.SourceImagePath);
                _cachedDynamicSourcePath = recipe.SourceImagePath;
            }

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
            EnsureOutputsForTarget(monitorIndex);
            var isPerSlotOnly = _settings.MonitorMode == MultiMonitorMode.PerDisplay && monitorIndex >= 0 && monitorIndex < _outputs.Count;

            _physicsCompositor.Clear();
            _targetOutputIndex = isPerSlotOnly ? -1 : monitorIndex;
            _userPaused = false;
            _pauseMenuItem.Text = "Pause";
            _loadPaused = false;
            _gameStaticApplied = false;
            _safeModeStopped = false;
            _powerStaticApplied = false;
            _lastRenderError = null;
            _watchdog.Reset();

            if (!isPerSlotOnly)
            {
                _decoder?.Dispose();
                _decoder = null;
                ClearPerSlotMedia(-1);
                _interactiveActive = false;
                _dynamicSceneActive = false;
                _activeDynamicRecipe = null;
                _cachedDynamicSourcePath = null;
                _activeShaderKey = null;
                foreach (var eg in _effectGraphs)
                    eg.ReleaseSceneResources();
                _frameTimer.Stop();
            }
            else
            {
                ClearPerSlotMedia(monitorIndex);
            }

            if (_webHosts.Count != _outputs.Count)
            {
                ReleaseWebHosts();
                foreach (var (host, presenter) in _outputs)
                {
                    presenter.ReleaseStagingTexture();
                    _webHosts.Add(new WebWallpaperHost(host, _paths));
                }
            }

            _webInputForwarder ??= new DesktopWebInputForwarder(ResolveWebInputTarget, DispatchWebGameKey);
            if (isPerSlotOnly)
            {
                _slotWebEntries[monitorIndex] = entry;
                _ = _webHosts[monitorIndex].SetPerformanceConfigAsync(_settings.FpsCap, _settings.TurboMode);
                _ = _webHosts[monitorIndex].SetInteractiveParamsAsync(_settings.InteractiveSpeed, _settings.InteractiveIntensity, _settings.InteractiveCursorReactive);
                _ = _webHosts[monitorIndex].LoadAsync(entry);
            }
            else
            {
                _activeWebEntry = entry;
                _webActive = true;

                for (var i = 0; i < _webHosts.Count; i++)
                {
                    if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    {
                        _ = _webHosts[i].SetPerformanceConfigAsync(_settings.FpsCap, _settings.TurboMode);
                        _ = _webHosts[i].SetInteractiveParamsAsync(_settings.InteractiveSpeed, _settings.InteractiveIntensity, _settings.InteractiveCursorReactive);
                        _ = _webHosts[i].LoadAsync(entry);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(entry.PreviewImagePath) && File.Exists(entry.PreviewImagePath))
                QueueStaticFallbackFromFile(entry.PreviewImagePath);

            _settings.ActiveWallpaperKind = WallpaperKind.Web;
            _settings.ActiveWebWallpaperId = entry.Id;
            _settings.ActiveMonitorIndex = monitorIndex;
            _settings.LastModifiedUtc = DateTimeOffset.UtcNow;
            RecordMonitorSlot(monitorIndex, WallpaperKind.Web, entry.Id);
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
            var isSlotWeb = _slotWebEntries.ContainsKey(i);
            if (!_webActive && !isSlotWeb)
                continue;

            if (_webActive && _targetOutputIndex >= 0 && _targetOutputIndex != i && !isSlotWeb)
                continue;

            var bounds = _outputs[i].Host.ScreenBounds;
            if (bounds.Contains(pt))
                return (_webHosts[i].GetInputTargetHwnd(), bounds);
        }

        return (nint.Zero, Rectangle.Empty);
    }

    private void DispatchWebGameKey(Point pt, string key, string code)
    {
        WebWallpaperHost? targetHost = null;
        DesktopHostWindow? targetForm = null;

        for (var i = 0; i < _webHosts.Count; i++)
        {
            var isSlotWeb = _slotWebEntries.ContainsKey(i);
            if (!_webActive && !isSlotWeb)
                continue;

            if (_webActive && _targetOutputIndex >= 0 && _targetOutputIndex != i && !isSlotWeb)
                continue;

            targetHost ??= _webHosts[i];
            targetForm ??= _outputs[i].Host;
            if (_outputs[i].Host.ScreenBounds.Contains(pt))
            {
                targetHost = _webHosts[i];
                targetForm = _outputs[i].Host;
                break;
            }
        }

        if (targetHost is null || targetForm is null || targetForm.IsDisposed || !targetForm.IsHandleCreated)
            return;

        targetForm.BeginInvoke(() => _ = targetHost.DispatchGameKeyAsync(key, code));
    }

    private void ReleaseWebHosts() => ReleaseWebHosts(deferDispose: false);

    private void ReleaseWebHosts(bool deferDispose)
    {
        _webActive = false;
        _activeWebEntry = null;
        _webInputForwarder?.Dispose();
        _webInputForwarder = null;

        if (_webHosts.Count == 0)
            return;

        if (deferDispose)
        {
            var oldHosts = _webHosts.ToList();
            _webHosts.Clear();
            foreach (var wh in oldHosts)
                wh.DetachFromHost();

            _uiSyncContext.Post(_ =>
            {
                foreach (var wh in oldHosts)
                {
                    try { wh.Dispose(); } catch { }
                }
            }, null);
            return;
        }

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
        RecordRenderError(reason);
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
        var globalPause = _userPaused || _powerOrLockPaused || _loadPaused || _safeModeStopped;
        var hasGlobalFrame = _interactiveActive || _dynamicSceneActive || _decoder is { IsStatic: false };
        var hasPerSlotFrame = _slotShaderKeys.Count > 0 || _slotDynamicRecipes.Count > 0 || _slotDecoders.Count > 0;
        var hasAnyWeb = _webActive || _slotWebEntries.Count > 0;
        var needsPhysicsLoop = (_decoder is null || _decoder.IsStatic) && _physicsEnabled && !_interactiveActive && !_dynamicSceneActive && !_webActive && !hasPerSlotFrame;
        var anyLiveOverall = hasGlobalFrame || hasPerSlotFrame || hasAnyWeb || needsPhysicsLoop;

        if (_systemMonitor.IsPowerRestricted && !_powerStaticApplied && anyLiveOverall)
        {
            _powerStaticApplied = true;
            var fallback = ResolvePowerStaticFallbackPath();
            if (!string.IsNullOrWhiteSpace(fallback))
                QueueStaticFallbackFromFile(fallback);
        }
        else if (!_systemMonitor.IsPowerRestricted && _powerStaticApplied)
        {
            _powerStaticApplied = false;
        }

        var gameOrLoadPaused = (_occludedPaused || _loadPaused) && anyLiveOverall;
        if (gameOrLoadPaused && !_gameStaticApplied && !_systemMonitor.IsPowerRestricted)
        {
            _gameStaticApplied = true;
            var bestStatic = ResolveBestStaticWallpaperPath();
            if (!string.IsNullOrWhiteSpace(bestStatic))
                QueueStaticFallbackFromFile(bestStatic);
        }
        else if (!gameOrLoadPaused && _gameStaticApplied)
        {
            _gameStaticApplied = false;
        }

        if (_webInputForwarder is not null)
            _webInputForwarder.IsPaused = globalPause || _occludedPaused || !hasAnyWeb;

        var anyFrameOutputActive = false;
        for (var i = 0; i < _outputs.Count; i++)
        {
            var monOccluded = _occlusionMonitor.IsMonitorOccluded(i);
            var isStaticSlot = _staticMonitors.Contains(i);
            var isSlotWeb = _slotWebEntries.ContainsKey(i) || (_webActive && (_targetOutputIndex < 0 || _targetOutputIndex == i));
            var isSlotFrame = _slotDynamicRecipes.ContainsKey(i)
                || _slotShaderKeys.ContainsKey(i)
                || _slotDecoders.ContainsKey(i)
                || ((hasGlobalFrame || needsPhysicsLoop) && !isStaticSlot && (_targetOutputIndex < 0 || _targetOutputIndex == i));

            var slotPaused = globalPause || monOccluded || isStaticSlot;

            if (isSlotWeb && !isStaticSlot)
            {
                var showWeb = !slotPaused;
                if (showWeb && !_outputs[i].Host.Visible)
                    _outputs[i].Host.Show();
                else if (!showWeb && _outputs[i].Host.Visible)
                    _outputs[i].Host.Hide();

                if (i < _webHosts.Count)
                    _ = _webHosts[i].SetPausedAsync(!showWeb);
            }
            else
            {
                if (i < _webHosts.Count)
                    _ = _webHosts[i].SetPausedAsync(true);

                var showFrame = !slotPaused && isSlotFrame;
                if (showFrame)
                {
                    anyFrameOutputActive = true;
                    if (!_outputs[i].Host.Visible)
                        _outputs[i].Host.Show();
                }
                else
                {
                    _outputs[i].Presenter.ReleaseStagingTexture();
                    if (_outputs[i].Host.Visible)
                        _outputs[i].Host.Hide();
                }
            }
        }

        if (anyFrameOutputActive)
        {
            _lastFrameTicks = _frameClock.ElapsedTicks;
            _frameTimer.Start();
        }
        else
        {
            _frameTimer.Stop();
            if (globalPause || _occludedPaused)
            {
                foreach (var eg in _effectGraphs)
                    eg.TrimRenderTargets();
            }
        }

        if (_mouseTracker is not null && !hasAnyWeb)
        {
            var cursorActive = (_interactiveActive || _slotShaderKeys.Count > 0) && _settings.InteractiveCursorReactive
                || ((_dynamicSceneActive || _slotDynamicRecipes.Count > 0) && (_activeDynamicRecipe?.Camera.CursorReactive ?? true));
            _mouseTracker.IsPaused = globalPause || _occludedPaused || !cursorActive;
        }

        if ((globalPause || _occludedPaused) && (DateTimeOffset.UtcNow - _lastTrimUtc).TotalSeconds >= 10)
        {
            _lastTrimUtc = DateTimeOffset.UtcNow;
            _ = Task.Run(ResourceWatchdog.TrimProcessMemory);
        }

        _trayIcon.Text = _safeModeStopped
            ? $"{AppDefaults.TemporaryName} (Safe Fallback)"
            : (globalPause || _occludedPaused)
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

    private void RecordRenderError(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return;
        var stamped = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} — {reason}";
        _errorHistory.Insert(0, stamped);
        if (_errorHistory.Count > 30)
            _errorHistory.RemoveRange(30, _errorHistory.Count - 30);
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        var nowTicks = _frameClock.ElapsedTicks;
        var dt = Math.Clamp((float)(nowTicks - _lastFrameTicks) / Stopwatch.Frequency, 0.001f, 0.1f);
        _lastFrameTicks = nowTicks;
        var timeSec = (float)nowTicks / Stopwatch.Frequency;

        if (_fpsSampleTicks == 0)
            _fpsSampleTicks = nowTicks;
        _fpsFrameCount++;
        var elapsedSampleSec = (double)(nowTicks - _fpsSampleTicks) / Stopwatch.Frequency;
        if (elapsedSampleSec >= 0.8)
        {
            _measuredFps = _fpsFrameCount / elapsedSampleSec;
            _fpsFrameCount = 0;
            _fpsSampleTicks = nowTicks;
        }

        var needsMouse = _dynamicSceneActive || _interactiveActive || _slotDynamicRecipes.Count > 0 || _slotShaderKeys.Count > 0;
        var mouse = needsMouse && _mouseTracker is not null
            ? _mouseTracker.Sample()
            : (X: 0.5f, Y: 0.5f, ClickX: 0.5f, ClickY: 0.5f, ClickAge: 10f, VelX: 0f, VelY: 0f);

        var presentedFirst = false;

        if (_slotDynamicRecipes.Count > 0 && _effectGraphs.Count == _outputs.Count)
        {
            foreach (var kv in _slotDynamicRecipes)
            {
                var i = kv.Key;
                if (i < 0 || i >= _effectGraphs.Count || _occlusionMonitor.IsMonitorOccluded(i))
                    continue;

                var recipe = _settings.TurboMode ? kv.Value with { QualityProfile = RenderQualityProfile.Turbo } : kv.Value;
                var fit = _outputs[i].Presenter.FitMode;
                _effectGraphs[i].RenderFrame(recipe, fit, timeSec, dt, mouse.X, mouse.Y, mouse.ClickX, mouse.ClickY, mouse.ClickAge, syncVBlank: !presentedFirst);
                presentedFirst = true;
            }
        }

        if (_slotShaderKeys.Count > 0 && _shaderPresenters.Count == _outputs.Count)
        {
            foreach (var kv in _slotShaderKeys)
            {
                var i = kv.Key;
                if (i < 0 || i >= _shaderPresenters.Count || _occlusionMonitor.IsMonitorOccluded(i))
                    continue;

                var extra = new System.Numerics.Vector4(0f, (float)_settings.InteractiveDifficulty, _settings.InteractiveStyleIndex, 0f);
                _shaderPresenters[i].RenderFrame(
                    timeSec, dt, mouse.X, mouse.Y, mouse.ClickX, mouse.ClickY, mouse.ClickAge,
                    (float)_settings.InteractiveSpeed, (float)_settings.InteractiveIntensity,
                    _settings.InteractiveAccentHex, _settings.InteractiveCursorReactive,
                    syncVBlank: !presentedFirst, extraParams: extra);
                presentedFirst = true;
            }
        }

        foreach (var kv in _slotDecoders)
        {
            var i = kv.Key;
            if (i < 0 || i >= _outputs.Count || _occlusionMonitor.IsMonitorOccluded(i))
                continue;

            try
            {
                if (!kv.Value.TryReadNextFrame(out var frame))
                {
                    kv.Value.SeekToStart();
                    if (!kv.Value.TryReadNextFrame(out frame))
                        continue;
                }
                _outputs[i].Presenter.PresentFrame(frame, syncVBlank: !presentedFirst);
                presentedFirst = true;
            }
            catch
            {
            }
        }

        if (_dynamicSceneActive && _activeDynamicRecipe is not null && _effectGraphs.Count == _outputs.Count)
        {
            try
            {
                var effectiveRecipe = _settings.TurboMode
                    ? _activeDynamicRecipe with { QualityProfile = RenderQualityProfile.Turbo }
                    : _activeDynamicRecipe;

                for (var i = 0; i < _effectGraphs.Count; i++)
                {
                    if (_staticMonitors.Contains(i) || _occlusionMonitor.IsMonitorOccluded(i))
                        continue;
                    if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    {
                        _effectGraphs[i].RenderFrame(
                            effectiveRecipe,
                            _outputs[i].Presenter.FitMode,
                            timeSec,
                            dt,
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
                System.Numerics.Vector4? customOverride = null;
                System.Numerics.Vector4? extraParams = null;
                Span<System.Numerics.Vector4> dragonJoints = stackalloc System.Numerics.Vector4[8];
                var hasDragon = false;

                if (string.Equals(_activeShaderKey, "white_dragon", StringComparison.OrdinalIgnoreCase))
                {
                    var aspect = _outputs.Count > 0
                        ? (float)_outputs[0].Presenter.TargetWidth / Math.Max(1, _outputs[0].Presenter.TargetHeight)
                        : 16f / 9f;
                    _whiteDragon.Step(dt, aspect, mouse.X, mouse.Y, (float)_settings.InteractiveSpeed, _settings.InteractiveCursorReactive, dragonJoints);
                    extraParams = new System.Numerics.Vector4(_whiteDragon.FlapPhase, (float)_settings.InteractiveDifficulty, _whiteDragon.LightningAge, _whiteDragon.LightningSeed);
                    hasDragon = true;
                }
                else
                {
                    extraParams = new System.Numerics.Vector4(0f, (float)_settings.InteractiveDifficulty, _settings.InteractiveStyleIndex, 0f);
                }

                for (var i = 0; i < _shaderPresenters.Count; i++)
                {
                    if (_staticMonitors.Contains(i) || _occlusionMonitor.IsMonitorOccluded(i))
                        continue;
                    if (_targetOutputIndex < 0 || _targetOutputIndex == i)
                    {
                        _shaderPresenters[i].RenderFrame(
                            timeSec,
                            dt,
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

                PresentSafe(frame, presentedFirst);
            }
            catch (Exception)
            {
                TriggerStaticFallback("Video decode error; switched to static fallback.");
            }
            return;
        }

        if (!_physicsEnabled)
            return;

        var cursor = Cursor.Position;
        _physicsWorld.Step(
            dt,
            _canvasBounds.Width,
            _canvasBounds.Height,
            cursor.X - _canvasBounds.Left,
            cursor.Y - _canvasBounds.Top);

        var composed = _physicsCompositor.Compose(_physicsWorld.Particles);
        PresentSafe(composed, presentedFirst);
    }

    private void PresentSafe(in DecodedFrame frame, bool presentedFirst = false)
    {
        try
        {
            for (var i = 0; i < _outputs.Count; i++)
            {
                if (_staticMonitors.Contains(i) || _occlusionMonitor.IsMonitorOccluded(i))
                    continue;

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

    private static string BuildWatchedFoldersKey(IEnumerable<WatchedFolderConfig> configs) =>
        string.Join(";", configs.Select(c => $"{c.Path}|{c.AutoScan}|{c.IncludeSubfolders}"));

    private string SaveFallbackPng(in DecodedFrame frame)
    {
        return SaveFallbackPng(_paths.FallbackDir, frame.BgraPixels, frame.Width, frame.Height);
    }

    private static string SaveFallbackPng(string fallbackDir, byte[] bgraPixels, int width, int height)
    {
        Directory.CreateDirectory(fallbackDir);
        var fallbackPath = Path.Combine(fallbackDir, "current.png");
        var tempPath = Path.Combine(fallbackDir, $"current.{Guid.NewGuid():N}.tmp.png");
        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(bgraPixels, 0, data.Scan0, Math.Min(bgraPixels.Length, Math.Abs(data.Stride) * height));
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        bmp.Save(tempPath, ImageFormat.Png);
        File.Move(tempPath, fallbackPath, overwrite: true);
        return fallbackPath;
    }

    private void QueueStaticFallback(in DecodedFrame frame)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || frame.BgraPixels.Length == 0)
            return;

        var pixels = (byte[])frame.BgraPixels.Clone();
        var w = frame.Width;
        var h = frame.Height;
        var fallbackDir = _paths.FallbackDir;
        var seq = Interlocked.Increment(ref _fallbackSeq);

        _ = Task.Run(async () =>
        {
            try
            {
                await _fallbackGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (_disposed || seq != Volatile.Read(ref _fallbackSeq))
                        return;

                    var fallbackPath = SaveFallbackPng(fallbackDir, pixels, w, h);
                    if (_disposed || seq != Volatile.Read(ref _fallbackSeq))
                        return;

                    DesktopFallback.ApplyStaticFallback(fallbackPath);
                }
                finally
                {
                    _fallbackGate.Release();
                }
            }
            catch
            {
            }
        });
    }

    private void QueueStaticFallbackFromFile(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            return;

        var seq = Interlocked.Increment(ref _fallbackSeq);
        var fullPath = Path.GetFullPath(imagePath);

        _ = Task.Run(async () =>
        {
            try
            {
                await _fallbackGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (_disposed || seq != Volatile.Read(ref _fallbackSeq))
                        return;

                    if (IsValidStaticImageFile(fullPath))
                    {
                        DesktopFallback.ApplyStaticFallback(fullPath);
                        return;
                    }

                    using var staticDec = new StaticImageDecoder(fullPath);
                    if (staticDec.TryReadNextFrame(out var frame) && !_disposed && seq == Volatile.Read(ref _fallbackSeq))
                    {
                        var fallbackPath = SaveFallbackPng(_paths.FallbackDir, frame.BgraPixels, frame.Width, frame.Height);
                        if (!_disposed && seq == Volatile.Read(ref _fallbackSeq))
                            DesktopFallback.ApplyStaticFallback(fallbackPath);
                    }
                }
                finally
                {
                    _fallbackGate.Release();
                }
            }
            catch
            {
            }
        });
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

    private void RequestQuit(bool notifyUi = false)
    {
        if (_quitRequested || _disposed)
            return;

        _quitRequested = true;
        try { _trayIcon.Visible = false; } catch { }
        if (notifyUi)
        {
            try { _uiShutdownEvent.Set(); } catch { }
        }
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
        if (_disposed || _webHosts.Count == 0)
            return;

        if (_userPaused || _occludedPaused || _powerOrLockPaused || _loadPaused)
            return;

        var globalReactor = _webActive && string.Equals(_activeWebEntry?.Id, "preset_reactor_core", StringComparison.OrdinalIgnoreCase);
        var hasSlotReactor = _slotWebEntries.Any(kv => string.Equals(kv.Value.Id, "preset_reactor_core", StringComparison.OrdinalIgnoreCase));
        if (!globalReactor && !hasSlotReactor)
            return;

        var (cpu, gpu, ramPct, ramUsedGb, ramTotalGb, netType) = _watchdog.SampleSystemTelemetry();
        for (var i = 0; i < _webHosts.Count; i++)
        {
            if (_occlusionMonitor.IsMonitorOccluded(i))
                continue;
            var isSlotReactor = _slotWebEntries.TryGetValue(i, out var se) && string.Equals(se.Id, "preset_reactor_core", StringComparison.OrdinalIgnoreCase);
            if (isSlotReactor || (globalReactor && (_targetOutputIndex < 0 || _targetOutputIndex == i)))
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
        SafeDispose(() => _uiShutdownEvent.Dispose());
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
        SafeDispose(() => _fallbackGate.Dispose());
        SafeDispose(() => _colliderTracker?.Dispose());
        SafeDispose(() => _mouseTracker?.Dispose());
        SafeDispose(() => _decoder?.Dispose());
        foreach (var dec in _slotDecoders.Values)
            SafeDispose(dec.Dispose);
        _slotDecoders.Clear();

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
