using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ProjectWall.Core;
using ProjectWall.Core.Desktop;
using ProjectWall.Core.Media;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Media;
using ProjectWall.Renderer.Rendering;
using ProjectWall.Renderer.Win32;

namespace ProjectWall.Renderer.Tray;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppPaths _paths;
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _pauseMenuItem;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly DesktopHostWindow _hostWindow;
    private readonly D3D11Presenter _presenter;

    private IMediaDecoder? _decoder;
    private bool _isPaused;
    private bool _disposed;

    public TrayApplicationContext(AppPaths paths, string? initialWallpaperPath = null)
    {
        _paths = paths;
        _paths.EnsureDirectoriesExist();

        var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        _hostWindow = new DesktopHostWindow(bounds);
        _hostWindow.AttachToDesktop(bounds);
        _presenter = new D3D11Presenter(_hostWindow.Handle, bounds.Width, bounds.Height);

        _pauseMenuItem = new ToolStripMenuItem("Pause", null, (_, _) => TogglePause());
        var openItem = new ToolStripMenuItem("Open Local Wallpaper...", null, (_, _) => PromptOpenWallpaper());
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitThread());

        var menu = new ContextMenuStrip();
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(openItem);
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

        _frameTimer = new System.Windows.Forms.Timer
        {
            Interval = Math.Max(16, 1000 / AppDefaults.FpsCap)
        };
        _frameTimer.Tick += OnFrameTick;

        if (!string.IsNullOrWhiteSpace(initialWallpaperPath))
            LoadWallpaper(initialWallpaperPath);
    }

    public void LoadWallpaper(string filePath)
    {
        var validation = WallpaperValidator.ValidateFile(filePath);
        if (!validation.IsValid)
        {
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Blocked: {validation.Reason}", ToolTipIcon.Warning);
            return;
        }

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
                _presenter.PresentFrame(firstFrame);
                SaveAndApplyStaticFallback(firstFrame);
            }

            if (!_decoder.IsStatic && !_isPaused)
            {
                var targetMs = Math.Max(1000 / AppDefaults.FpsCap, (int)_decoder.FrameDuration.TotalMilliseconds);
                _frameTimer.Interval = targetMs;
                _frameTimer.Start();
            }
        }
        catch (Exception ex)
        {
            _decoder?.Dispose();
            _decoder = null;
            _trayIcon.ShowBalloonTip(3000, AppDefaults.TemporaryName, $"Failed to load media: {ex.Message}", ToolTipIcon.Error);
        }
    }

    public void TogglePause()
    {
        _isPaused = !_isPaused;
        _pauseMenuItem.Text = _isPaused ? "Resume" : "Pause";
        _trayIcon.Text = _isPaused ? $"{AppDefaults.TemporaryName} (Paused)" : AppDefaults.TemporaryName;

        if (_isPaused)
        {
            _frameTimer.Stop();
        }
        else if (_decoder is { IsStatic: false })
        {
            _frameTimer.Start();
        }
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Middle)
            TogglePause();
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
            LoadWallpaper(dialog.FileName);
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_isPaused || _decoder is null || _decoder.IsStatic)
            return;

        if (!_decoder.TryReadNextFrame(out var frame))
        {
            _decoder.SeekToStart();
            if (!_decoder.TryReadNextFrame(out frame))
                return;
        }

        _presenter.PresentFrame(frame);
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
        DisposeResources();
        base.ExitThreadCore();
    }

    private void DisposeResources()
    {
        if (_disposed)
            return;

        _disposed = true;
        _frameTimer.Stop();
        _frameTimer.Dispose();
        _decoder?.Dispose();
        _presenter.Dispose();
        _hostWindow.DetachFromDesktop();
        _hostWindow.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }
}
