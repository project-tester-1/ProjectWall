using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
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
    private int _hostSeq;
    private bool _initialized;
    private bool _isSuspended;
    private bool _disposed;
    private string? _mappedRootDir;
    private string? _activeVirtualHost;
    private nint _cachedRenderHwnd;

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

        var gen = ++_loadGeneration;
        await EnsureInitializedAsync();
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
        if (_isSuspended)
        {
            _webView.Visible = false;
        }
        else
        {
            _webView.Visible = true;
        }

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
        }
        else
        {
            _webView.Visible = true;
            _cachedRenderHwnd = nint.Zero;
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

    private async Task InitializeCoreAsync()
    {
        var env = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: _paths.WebView2ProfileDir);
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

        core.NewWindowRequested += OnNewWindowRequested;
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += OnWebResourceRequested;
        _initialized = true;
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

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_webView.CoreWebView2 is not null)
        {
            _webView.CoreWebView2.NewWindowRequested -= OnNewWindowRequested;
            _webView.CoreWebView2.WebResourceRequested -= OnWebResourceRequested;
        }

        _hostWindow.Controls.Remove(_webView);
        _webView.Dispose();
    }

    private delegate bool EnumChildProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint hwndParent, EnumChildProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);
}
