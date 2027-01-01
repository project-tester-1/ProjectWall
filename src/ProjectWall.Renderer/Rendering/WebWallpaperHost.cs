using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using ProjectWall.Core;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Optimization;
using ProjectWall.Renderer.Win32;

namespace ProjectWall.Renderer.Rendering;

internal sealed class WebWallpaperHost : IDisposable
{
    private const string VirtualHostSuffix = ".projectwall.local";

    private readonly DesktopHostWindow _hostWindow;
    private readonly AppPaths _paths;
    private readonly WebView2 _webView;
    private Task? _initTask;
    private int _loadGeneration;
    private int _pauseGeneration;
    private int _hostSeq;
    private int _fpsCap = AppDefaults.FpsCap;
    private bool _turboMode;
    private bool _initialized;
    private bool _isSuspended;
    private bool _disposed;
    private string? _mappedRootDir;
    private string? _activeVirtualHost;
    private WebWallpaperEntry? _lastEntry;
    private nint _cachedRenderHwnd;
    private (double Speed, double Intensity, bool CursorReactive)? _pendingInteractiveParams;

    public DesktopHostWindow HostWindow => _hostWindow;

    public WebWallpaperHost(DesktopHostWindow hostWindow, AppPaths paths)
    {
        _hostWindow = hostWindow;
        _paths = paths;
        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.Black
        };
        _hostWindow.Controls.Add(_webView);
        _webView.BringToFront();
    }

    public async Task LoadAsync(WebWallpaperEntry entry)
    {
        if (_disposed)
            return;

        _lastEntry = entry;
        var gen = ++_loadGeneration;
        try
        {
            await EnsureInitializedAsync();
        }
        catch
        {
            _initTask = null;
            return;
        }

        if (_disposed || _webView.CoreWebView2 is null || gen != _loadGeneration)
            return;

        var core = _webView.CoreWebView2;
        if (!string.Equals(_mappedRootDir, entry.RootDir, StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(_activeVirtualHost))
        {
            if (!string.IsNullOrEmpty(_activeVirtualHost))
                core.ClearVirtualHostNameToFolderMapping(_activeVirtualHost);

            _activeVirtualHost = $"bundle-{++_hostSeq}{VirtualHostSuffix}";
            core.SetVirtualHostNameToFolderMapping(
                _activeVirtualHost,
                entry.RootDir,
                CoreWebView2HostResourceAccessKind.DenyCors);
            _mappedRootDir = entry.RootDir;
        }

        _cachedRenderHwnd = nint.Zero;
        _webView.Visible = !_isSuspended;

        var rel = entry.EntryFile.TrimStart('/');
        core.Navigate($"https://{_activeVirtualHost}/{rel}");

        if (_isSuspended)
        {
            try
            {
                await core.TrySuspendAsync();
            }
            catch
            {
            }
        }
    }

    public async Task SetPausedAsync(bool paused)
    {
        if (_disposed || paused == _isSuspended)
            return;

        _isSuspended = paused;
        var pauseGen = ++_pauseGeneration;
        if (!_initialized || _webView.CoreWebView2 is null)
            return;

        if (paused)
        {
            _webView.Visible = false;
            try
            {
                await _webView.CoreWebView2.TrySuspendAsync();
            }
            catch
            {
            }

            _ = Task.Run(ResourceWatchdog.TrimProcessMemory);

            // If resumed while TrySuspendAsync was in flight, reload so WebView2 never stays stuck suspended.
            if (!_disposed && !_isSuspended && pauseGen != _pauseGeneration && _lastEntry is not null)
                await LoadAsync(_lastEntry);
        }
        else
        {
            _webView.Visible = true;
            _cachedRenderHwnd = nint.Zero;
            if (_webView.CoreWebView2.IsSuspended && _lastEntry is not null)
            {
                await LoadAsync(_lastEntry);
            }
            else
            {
                try
                {
                    await _webView.CoreWebView2.ExecuteScriptAsync("window.__pwResumeCheck && window.__pwResumeCheck();");
                }
                catch
                {
                }
            }
        }
    }

    public nint GetInputTargetHwnd()
    {
        if (_disposed || !_initialized || !_webView.Visible)
            return nint.Zero;

        if (_cachedRenderHwnd != nint.Zero && IsWindow(_cachedRenderHwnd))
            return _cachedRenderHwnd;

        nint renderHwnd = nint.Zero;
        nint widgetFallback = nint.Zero;
        EnumChildWindows(_webView.Handle, (hwnd, _) =>
        {
            var sb = new StringBuilder(64);
            _ = GetClassName(hwnd, sb, sb.Capacity);
            var cls = sb.ToString();
            if (cls.Contains("Chrome_RenderWidgetHostHWND", StringComparison.Ordinal))
            {
                renderHwnd = hwnd;
                return false;
            }
            if (widgetFallback == nint.Zero && cls.Contains("Chrome_WidgetWin_1", StringComparison.Ordinal))
                widgetFallback = hwnd;
            return true;
        }, nint.Zero);

        if (renderHwnd != nint.Zero)
        {
            _cachedRenderHwnd = renderHwnd;
            return renderHwnd;
        }

        // Do not cache fallback/wrapper handles so subsequent events upgrade once Chrome_RenderWidgetHostHWND exists.
        return widgetFallback;
    }

    private Task EnsureInitializedAsync()
    {
        if (_initialized || _disposed)
            return Task.CompletedTask;

        return _initTask ??= InitializeCoreAsync();
    }

    public async Task SetPerformanceConfigAsync(int fpsCap, bool turboMode)
    {
        _fpsCap = Math.Clamp(fpsCap, 5, 120);
        _turboMode = turboMode;
        if (_disposed || !_initialized || _isSuspended || _webView.CoreWebView2 is null)
            return;

        try
        {
            var script = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"window.__pwSetPerf && window.__pwSetPerf({_fpsCap},{(_turboMode ? "true" : "false")});");
            await _webView.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
        }
    }

    public async Task SetInteractiveParamsAsync(double speed, double intensity, bool cursorReactive)
    {
        _pendingInteractiveParams = (speed, intensity, cursorReactive);
        if (_disposed || !_initialized || _isSuspended || _webView.CoreWebView2 is null)
            return;

        try
        {
            var script = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"window.__pwInteractive && window.__pwInteractive({speed:F2},{intensity:F2},{(cursorReactive ? "true" : "false")});");
            await _webView.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
        }
    }

    public async Task DispatchGameKeyAsync(string key, string? code = null)
    {
        if (_disposed || !_initialized || _isSuspended || _webView.CoreWebView2 is null)
            return;

        try
        {
            var keyJson = System.Text.Json.JsonSerializer.Serialize(key);
            var codeJson = System.Text.Json.JsonSerializer.Serialize(code ?? key);
            var script = $"window.dispatchEvent(new KeyboardEvent('keydown',{{key:{keyJson},code:{codeJson},bubbles:true}}));";
            await _webView.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
        }
    }

    public async Task UpdateSystemTelemetryAsync(
        double cpuPercent,
        double gpuPercent,
        double ramPercent,
        double ramUsedGb,
        double ramTotalGb,
        string networkType)
    {
        if (_disposed || !_initialized || _isSuspended || _webView.CoreWebView2 is null)
            return;

        try
        {
            var netJson = System.Text.Json.JsonSerializer.Serialize(networkType);
            var script = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"window.__pwTelemetry && window.__pwTelemetry({cpuPercent:F1},{gpuPercent:F1},{ramPercent:F1},{ramUsedGb:F1},{ramTotalGb:F1},{netJson});");
            await _webView.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
        }
    }

    private async Task InitializeCoreAsync()
    {
        const string browserArgs =
            "--autoplay-policy=no-user-gesture-required " +
            "--disable-background-networking " +
            "--disable-component-update " +
            "--disable-sync " +
            "--disable-domain-reliability " +
            "--no-pings " +
            "--disable-features=msSmartScreenProtection,Translate,OptimizationHints,MediaRouter,InterestFeedContentSuggestions " +
            "--disk-cache-size=10485760 " +
            "--media-cache-size=10485760 " +
            "--js-flags=--max-old-space-size=128";

        var options = new CoreWebView2EnvironmentOptions(browserArgs);
        var env = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: _paths.WebView2ProfileDir,
            options: options);
        await _webView.EnsureCoreWebView2Async(env);
        if (_disposed || _webView.CoreWebView2 is null)
            return;

        var core = _webView.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsBuiltInErrorPageEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsSwipeNavigationEnabled = false;
        core.Settings.IsPinchZoomEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;

        await core.AddScriptToExecuteOnDocumentCreatedAsync(BuildPerfBootstrapScript(_fpsCap, _turboMode));
        if (_disposed || _webView.CoreWebView2 is null)
            return;

        core.NewWindowRequested += OnNewWindowRequested;
        core.NavigationCompleted += OnNavigationCompleted;
        core.ProcessFailed += OnProcessFailed;
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += OnWebResourceRequested;
        _initialized = true;
    }

    private static string BuildPerfBootstrapScript(int fpsCap, bool turboMode)
    {
        var cap = Math.Clamp(fpsCap, 5, 120);
        var turbo = turboMode ? "true" : "false";
        return $$"""
            (() => {
              if (window.__pwPerfInstalled) return;
              window.__pwPerfInstalled = true;
              const nativeDpr = window.devicePixelRatio || 1;
              let fpsCap = {{cap}};
              let turbo = {{turbo}};
              function effectiveDpr() {
                return Math.min(nativeDpr, turbo ? 0.85 : 1.25);
              }
              try {
                Object.defineProperty(window, 'devicePixelRatio', {
                  configurable: true,
                  get() { return effectiveDpr(); }
                });
              } catch {}
              const origRaf = window.requestAnimationFrame.bind(window);
              let nextId = 1;
              let queue = [];
              let timerId = 0;
              let rafScheduled = false;
              let lastTick = 0;
              function scheduleNext(remainingMs) {
                if (rafScheduled || timerId || queue.length === 0) return;
                if (remainingMs > 12) {
                  timerId = setTimeout(() => {
                    timerId = 0;
                    if (!rafScheduled && queue.length > 0) {
                      rafScheduled = true;
                      origRaf(flush);
                    }
                  }, Math.floor(remainingMs - 6));
                } else {
                  rafScheduled = true;
                  origRaf(flush);
                }
              }
              function flush(now) {
                rafScheduled = false;
                const capNow = turbo ? Math.min(fpsCap, 24) : fpsCap;
                const minMs = capNow > 0 ? (1000 / capNow) : 0;
                const elapsed = now - lastTick;
                if (minMs > 0 && lastTick > 0 && elapsed < minMs - 1.5) {
                  scheduleNext(minMs - elapsed);
                  return;
                }
                lastTick = now;
                const batch = queue;
                queue = [];
                for (let i = 0; i < batch.length; i++) {
                  const item = batch[i];
                  if (!item.cancelled) {
                    try { item.fn(now); } catch {}
                  }
                }
              }
              window.requestAnimationFrame = function(fn) {
                const id = nextId++;
                queue.push({ id, fn, cancelled: false });
                const capNow = turbo ? Math.min(fpsCap, 24) : fpsCap;
                const minMs = capNow > 0 ? (1000 / capNow) : 0;
                const elapsed = performance.now() - lastTick;
                scheduleNext(lastTick > 0 && minMs > elapsed ? (minMs - elapsed) : 0);
                return id;
              };
              window.cancelAnimationFrame = function(id) {
                for (let i = 0; i < queue.length; i++) {
                  if (queue[i].id === id) {
                    queue[i].cancelled = true;
                    break;
                  }
                }
              };
              window.__pwSetPerf = function(newCap, newTurbo) {
                const prevTurbo = turbo;
                if (typeof newCap === 'number' && newCap >= 5 && newCap <= 120) fpsCap = newCap;
                if (typeof newTurbo === 'boolean') turbo = newTurbo;
                if (prevTurbo !== turbo) {
                  try { window.dispatchEvent(new Event('resize')); } catch {}
                }
              };
            })();
            """;
    }

    private async void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (_disposed || _lastEntry is null)
            return;

        try
        {
            await Task.Delay(250);
            if (!_disposed && _lastEntry is not null)
                await LoadAsync(_lastEntry);
        }
        catch
        {
        }
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
            return;

        await SetPerformanceConfigAsync(_fpsCap, _turboMode);
        if (_pendingInteractiveParams is { } p)
            await SetInteractiveParamsAsync(p.Speed, p.Intensity, p.CursorReactive);
    }

    private static void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
        => e.Handled = true;

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var uri = e.Request.Uri ?? string.Empty;
        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
            uri.StartsWith("blob:", StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(_activeVirtualHost) &&
             uri.StartsWith($"https://{_activeVirtualHost}/", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        if (_webView.CoreWebView2 is not null)
        {
            e.Response = _webView.CoreWebView2.Environment.CreateWebResourceResponse(
                Content: null,
                StatusCode: 403,
                ReasonPhrase: "Blocked by ProjectWall Offline Sandbox",
                Headers: string.Empty);
        }
    }

    public void DetachFromHost()
    {
        try
        {
            if (!_webView.IsDisposed)
                _webView.Visible = false;
            if (!_hostWindow.IsDisposed && _hostWindow.Controls.Contains(_webView))
                _hostWindow.Controls.Remove(_webView);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try
        {
            var core = _webView.IsDisposed ? null : _webView.CoreWebView2;
            if (core is not null)
            {
                core.NewWindowRequested -= OnNewWindowRequested;
                core.NavigationCompleted -= OnNavigationCompleted;
                core.ProcessFailed -= OnProcessFailed;
                core.WebResourceRequested -= OnWebResourceRequested;
            }
        }
        catch
        {
        }

        try
        {
            if (!_hostWindow.IsDisposed && _hostWindow.Controls.Contains(_webView))
                _hostWindow.Controls.Remove(_webView);
        }
        catch
        {
        }

        try
        {
            if (!_webView.IsDisposed)
                _webView.Dispose();
        }
        catch
        {
        }
    }

    private delegate bool EnumChildProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint hwndParent, EnumChildProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);
}
