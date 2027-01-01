using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace ProjectWall.UI;

public partial class PreviewWindow : Window
{
    private readonly Action _applyAction;

    public PreviewWindow(string title, string filePath, bool isVideo, string metaSummary, Action applyAction)
    {
        InitializeComponent();
        _applyAction = applyAction;
        Title = $"Preview — {title}";
        FileNameText.Text = title;
        MetaText.Text = metaSummary;

        if (isVideo && File.Exists(filePath))
        {
            PreviewVideo.Source = new Uri(filePath, UriKind.Absolute);
            PreviewVideo.Visibility = Visibility.Visible;
            PreviewVideo.Play();
        }
        else if (File.Exists(filePath))
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(filePath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            PreviewImage.Source = bmp;
            PreviewImage.Visibility = Visibility.Visible;
        }
    }

    private void OnVideoEnded(object sender, RoutedEventArgs e)
    {
        PreviewVideo.Position = TimeSpan.Zero;
        PreviewVideo.Play();
    }

    private void OnVideoFailed(object? sender, ExceptionRoutedEventArgs e)
    {
        PreviewVideo.Visibility = Visibility.Collapsed;
        PreviewFallbackText.Visibility = Visibility.Visible;
    }

    private void OnSetWallpaperClick(object sender, RoutedEventArgs e)
    {
        _applyAction();
        Close();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape || e.Key == Key.BrowserBack)
        {
            Close();
            e.Handled = true;
        }
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.XButton1)
        {
            e.Handled = true;
            Close();
            return;
        }
        base.OnPreviewMouseUp(e);
    }
}
