using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ProjectWall.UI;

public partial class MainWindow
{
    private const int MaxAnimatedPreviewFrames = 240;
    private const long MaxAnimatedPreviewFileBytes = 64L * 1024 * 1024;

    private DispatcherTimer? _animPreviewTimer;
    private List<(BitmapSource Frame, int DelayMs)>? _animPreviewFrames;
    private int _animPreviewIndex;
    private int _detailPreviewLoadGen;
    private bool _isDetailPreviewPlaying;
    private bool _isDetailPreviewMuted = true;

    private bool SupportsInAppLivePlayback(LibraryCardView card) =>
        card.IsVideo ||
        (card.IsLive && !card.IsInteractive && !card.IsDynamic && !card.Id.StartsWith("web:", StringComparison.Ordinal));

    private void StartDetailLivePreview(LibraryCardView card)
    {
        var gen = ++_detailPreviewLoadGen;
        StopDetailLivePreview(suspendWeb: true);

        DetailLivePlayIcon.Source = (ImageSource)FindResource("IconPlay");
        DetailMuteBtn.Visibility = Visibility.Collapsed;

        if (card.IsVideo)
        {
            if (string.IsNullOrWhiteSpace(card.StoredPath) || !File.Exists(card.StoredPath))
            {
                UpdateDetailLiveUiState(isPlaying: false, canPlayInApp: false);
                return;
            }

            DetailPlaceholder.Text = string.Empty;
            DetailMediaElement.IsMuted = _isDetailPreviewMuted;
            DetailMediaElement.Visibility = Visibility.Visible;
            DetailMediaElement.Source = new Uri(card.StoredPath, UriKind.Absolute);
            DetailMediaElement.Position = TimeSpan.Zero;
            DetailMediaElement.Play();

            DetailMuteBtn.Visibility = Visibility.Visible;
            DetailMuteBtn.Content = _isDetailPreviewMuted ? "Unmute" : "Mute";
            UpdateDetailLiveUiState(isPlaying: true, canPlayInApp: true);
            return;
        }

        if (SupportsInAppLivePlayback(card) && !string.IsNullOrWhiteSpace(card.StoredPath) && File.Exists(card.StoredPath))
        {
            DetailPlaceholder.Text = string.Empty;
            UpdateDetailLiveUiState(isPlaying: true, canPlayInApp: true);
            _ = LoadAnimatedImagePreviewAsync(card.StoredPath, gen);
            return;
        }

        UpdateDetailLiveUiState(isPlaying: false, canPlayInApp: false);
    }

    private void StopDetailLivePreview(bool suspendWeb)
    {
        _ = suspendWeb;
        _isDetailPreviewPlaying = false;

        try
        {
            DetailMediaElement.Stop();
            DetailMediaElement.Close();
            DetailMediaElement.Source = null;
        }
        catch
        {
        }
        DetailMediaElement.Visibility = Visibility.Collapsed;

        _animPreviewTimer?.Stop();
        _animPreviewFrames = null;
        _animPreviewIndex = 0;

        DetailThumbnail.Visibility = Visibility.Visible;
    }

    private void UpdateDetailLiveUiState(bool isPlaying, bool canPlayInApp)
    {
        _isDetailPreviewPlaying = isPlaying;

        if (!canPlayInApp)
        {
            DetailLivePlayBtn.Visibility = _detailCard?.IsLive == true ? Visibility.Visible : Visibility.Collapsed;
            DetailLivePlayIcon.Source = (ImageSource)FindResource("IconPlay");
            DetailPlayPauseBtn.Content = "Apply / Preview";
            return;
        }

        DetailLivePlayBtn.Visibility = isPlaying ? Visibility.Collapsed : Visibility.Visible;
        DetailLivePlayIcon.Source = (ImageSource)FindResource("IconPlay");
        DetailPlayPauseBtn.Content = isPlaying ? "Pause Preview" : "Play Preview";
    }

    private async Task LoadAnimatedImagePreviewAsync(string filePath, int gen)
    {
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists || info.Length <= 0 || info.Length > MaxAnimatedPreviewFileBytes)
                return;

            var frames = await Task.Run(() => DecodeAnimatedFramesForUi(filePath));
            if (frames.Count <= 1 || gen != _detailPreviewLoadGen || DetailView.Visibility != Visibility.Visible)
                return;

            _animPreviewFrames = frames;
            _animPreviewIndex = 0;
            DetailThumbnail.Source = frames[0].Frame;

            _animPreviewTimer ??= new DispatcherTimer();
            _animPreviewTimer.Tick -= OnAnimPreviewTick;
            _animPreviewTimer.Tick += OnAnimPreviewTick;
            _animPreviewTimer.Interval = TimeSpan.FromMilliseconds(frames[0].DelayMs);
            if (_isDetailPreviewPlaying)
                _animPreviewTimer.Start();
        }
        catch
        {
        }
    }

    private void OnAnimPreviewTick(object? sender, EventArgs e)
    {
        if (_animPreviewFrames is null || _animPreviewFrames.Count == 0 || !_isDetailPreviewPlaying)
        {
            _animPreviewTimer?.Stop();
            return;
        }

        _animPreviewIndex = (_animPreviewIndex + 1) % _animPreviewFrames.Count;
        var current = _animPreviewFrames[_animPreviewIndex];
        DetailThumbnail.Source = current.Frame;
        if (_animPreviewTimer is not null)
            _animPreviewTimer.Interval = TimeSpan.FromMilliseconds(current.DelayMs);
    }

    private static List<(BitmapSource Frame, int DelayMs)> DecodeAnimatedFramesForUi(string filePath)
    {
        var result = new List<(BitmapSource Frame, int DelayMs)>();
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count <= 1)
            return result;

        var first = decoder.Frames[0];
        var canvasW = Math.Clamp(first.PixelWidth, 1, 4096);
        var canvasH = Math.Clamp(first.PixelHeight, 1, 4096);
        if (decoder is GifBitmapDecoder && first.Metadata is BitmapMetadata rootMeta)
        {
            if (TryGetMetaUInt(rootMeta, "/logscrdesc/Width", out var lw) && lw > 0 && lw <= 4096)
                canvasW = lw;
            if (TryGetMetaUInt(rootMeta, "/logscrdesc/Height", out var lh) && lh > 0 && lh <= 4096)
                canvasH = lh;
        }

        var stride = canvasW * 4;
        var canvas = new byte[stride * canvasH];
        byte[]? prevCanvas = null;

        var count = Math.Min(decoder.Frames.Count, MaxAnimatedPreviewFrames);
        for (var i = 0; i < count; i++)
        {
            var raw = decoder.Frames[i];
            var delayMs = 50;
            var left = 0;
            var top = 0;
            var disposal = 0;

            if (raw.Metadata is BitmapMetadata meta)
            {
                if (TryGetMetaUInt(meta, "/grctlext/Delay", out var d10))
                    delayMs = Math.Clamp(d10 * 10, 20, 2000);
                if (TryGetMetaUInt(meta, "/imgdesc/Left", out var l))
                    left = l;
                if (TryGetMetaUInt(meta, "/imgdesc/Top", out var t))
                    top = t;
                if (TryGetMetaUInt(meta, "/grctlext/Disposal", out var disp))
                    disposal = disp;
            }

            if (disposal == 3)
                prevCanvas = (byte[])canvas.Clone();

            var converted = new FormatConvertedBitmap(raw, PixelFormats.Bgra32, null, 0);
            var fw = converted.PixelWidth;
            var fh = converted.PixelHeight;
            var fStride = fw * 4;
            var frameBytes = new byte[fStride * fh];
            converted.CopyPixels(frameBytes, fStride, 0);

            CompositeBgraFrame(canvas, canvasW, canvasH, frameBytes, fw, fh, left, top);

            var bmp = BitmapSource.Create(canvasW, canvasH, 96, 96, PixelFormats.Bgra32, null, canvas, stride);
            bmp.Freeze();
            result.Add((bmp, delayMs));

            if (disposal == 2)
                ClearBgraRect(canvas, canvasW, canvasH, left, top, fw, fh);
            else if (disposal == 3 && prevCanvas is not null)
                Buffer.BlockCopy(prevCanvas, 0, canvas, 0, canvas.Length);
        }

        return result;
    }

    private static bool TryGetMetaUInt(BitmapMetadata meta, string query, out int value)
    {
        value = 0;
        try
        {
            if (meta.ContainsQuery(query))
            {
                var raw = meta.GetQuery(query);
                if (raw is not null)
                {
                    value = Convert.ToInt32(raw);
                    return true;
                }
            }
        }
        catch
        {
        }
        return false;
    }

    private static void CompositeBgraFrame(byte[] dst, int dstW, int dstH, byte[] src, int srcW, int srcH, int offsetX, int offsetY)
    {
        for (var y = 0; y < srcH; y++)
        {
            var dy = offsetY + y;
            if (dy < 0 || dy >= dstH) continue;

            for (var x = 0; x < srcW; x++)
            {
                var dx = offsetX + x;
                if (dx < 0 || dx >= dstW) continue;

                var si = (y * srcW + x) * 4;
                var a = src[si + 3];
                if (a == 0) continue;

                var di = (dy * dstW + dx) * 4;
                if (a == 255)
                {
                    dst[di] = src[si];
                    dst[di + 1] = src[si + 1];
                    dst[di + 2] = src[si + 2];
                    dst[di + 3] = 255;
                }
                else
                {
                    var invA = 255 - a;
                    dst[di] = (byte)((src[si] * a + dst[di] * invA) / 255);
                    dst[di + 1] = (byte)((src[si + 1] * a + dst[di + 1] * invA) / 255);
                    dst[di + 2] = (byte)((src[si + 2] * a + dst[di + 2] * invA) / 255);
                    dst[di + 3] = 255;
                }
            }
        }
    }

    private static void ClearBgraRect(byte[] dst, int dstW, int dstH, int offsetX, int offsetY, int w, int h)
    {
        for (var y = 0; y < h; y++)
        {
            var dy = offsetY + y;
            if (dy < 0 || dy >= dstH) continue;

            for (var x = 0; x < w; x++)
            {
                var dx = offsetX + x;
                if (dx < 0 || dx >= dstW) continue;

                var di = (dy * dstW + dx) * 4;
                dst[di] = 0;
                dst[di + 1] = 0;
                dst[di + 2] = 0;
                dst[di + 3] = 0;
            }
        }
    }

    private void ToggleDetailLivePlayback()
    {
        if (_detailCard is null)
            return;

        if (_detailCard.IsVideo)
        {
            if (_isDetailPreviewPlaying)
            {
                DetailMediaElement.Pause();
                UpdateDetailLiveUiState(isPlaying: false, canPlayInApp: true);
            }
            else
            {
                DetailMediaElement.Visibility = Visibility.Visible;
                DetailMediaElement.Play();
                UpdateDetailLiveUiState(isPlaying: true, canPlayInApp: true);
            }
            return;
        }

        if (_animPreviewFrames is { Count: > 1 })
        {
            if (_isDetailPreviewPlaying)
            {
                _animPreviewTimer?.Stop();
                UpdateDetailLiveUiState(isPlaying: false, canPlayInApp: true);
            }
            else
            {
                UpdateDetailLiveUiState(isPlaying: true, canPlayInApp: true);
                _animPreviewTimer?.Start();
            }
        }
    }

    private void OnDetailPreviewSurfaceClick(object sender, MouseButtonEventArgs e)
    {
        if (_detailCard is null || e.OriginalSource is DependencyObject dep && FindAncestor<Button>(dep) is not null)
            return;

        if (_detailCard.IsVideo || _animPreviewFrames is { Count: > 1 })
            ToggleDetailLivePlayback();
    }

    private async void OnDetailLivePlayPauseClick(object sender, RoutedEventArgs e)
    {
        if (_detailCard is null)
            return;

        if (SupportsInAppLivePlayback(_detailCard))
        {
            ToggleDetailLivePlayback();
            return;
        }

        await ApplyCardAsync(_detailCard);
    }

    private void OnDetailMuteClick(object sender, RoutedEventArgs e)
    {
        _isDetailPreviewMuted = !_isDetailPreviewMuted;
        DetailMediaElement.IsMuted = _isDetailPreviewMuted;
        DetailMuteBtn.Content = _isDetailPreviewMuted ? "Unmute" : "Mute";
    }

    private void OnDetailMediaOpened(object sender, RoutedEventArgs e)
    {
        DetailPlaceholder.Text = string.Empty;
        DetailThumbnail.Visibility = Visibility.Collapsed;
    }

    private void OnDetailMediaEnded(object sender, RoutedEventArgs e)
    {
        if (_detailCard is { IsVideo: true } && _isDetailPreviewPlaying)
        {
            DetailMediaElement.Position = TimeSpan.Zero;
            DetailMediaElement.Play();
        }
    }

    private void OnDetailMediaFailed(object? sender, ExceptionRoutedEventArgs e)
    {
        DetailMediaElement.Visibility = Visibility.Collapsed;
        DetailThumbnail.Visibility = Visibility.Visible;
        if (DetailThumbnail.Source is null)
            DetailPlaceholder.Text = "Video preview unavailable in UI";
        UpdateDetailLiveUiState(isPlaying: false, canPlayInApp: false);
    }

    private void DisposeDetailWebPreview()
    {
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
