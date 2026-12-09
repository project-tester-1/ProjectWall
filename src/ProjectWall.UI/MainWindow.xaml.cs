using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ProjectWall.Core;
using ProjectWall.Core.Ipc;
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
        DateOldest,
        SizeLargest,
        SizeSmallest
    }

    private readonly AppPaths _paths;
    private readonly LibraryStore _libraryStore;
    private AppSettings _settings;
    private string? _currentFolder;
    private SortMode _sortMode = SortMode.NameAsc;

    public MainWindow()
    {
        InitializeComponent();
        _paths = new AppPaths();
        _paths.EnsureDirectoriesExist();
        _libraryStore = new LibraryStore(_paths);
        _settings = AppSettings.Load(_paths);

        MonitorModeCombo.ItemsSource = Enum.GetValues<MultiMonitorMode>();
        SortModeCombo.ItemsSource = new[]
        {
            "Name (A–Z)",
            "Name (Z–A)",
            "Date (Newest)",
            "Date (Oldest)",
            "Size (Largest)",
            "Size (Smallest)"
        };
        SortModeCombo.SelectedIndex = 0;

        BindSettingsToUi();
        RefreshLibraryList();
        Loaded += async (_, _) => await EnsureRendererRunningOnStartupAsync();
    }

    private async Task EnsureRendererRunningOnStartupAsync()
    {
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus));
        if (!resp.Ok)
            await StartRendererAndWaitAsync();
        else
            UpdateRendererStatusUi(resp);
    }

    private async Task StartRendererAndWaitAsync()
    {
        var rendererExe = FindCompanionExe("ProjectWall.Renderer", "ProjectWall.Renderer.exe");
        if (rendererExe is null)
        {
            StatusSubtitle.Text = "RENDERER // EXECUTABLE NOT FOUND";
            FooterMessageText.Text = "ProjectWall.Renderer.exe not found. Build both projects first.";
            return;
        }

        StatusSubtitle.Text = "RENDERER // STARTING...";
        Process.Start(new ProcessStartInfo { FileName = rendererExe, UseShellExecute = false });

        for (var attempt = 0; attempt < 12; attempt++)
        {
            await Task.Delay(350);
            var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus));
            if (resp.Ok)
            {
                UpdateRendererStatusUi(resp);
                return;
            }
        }

        StatusSubtitle.Text = "RENDERER // NOT RESPONDING";
        StartRendererBtn.IsEnabled = true;
    }

    private void UpdateRendererStatusUi(IpcResponse resp)
    {
        StatusSubtitle.Text = resp.Ok
            ? $"100% OFFLINE // RENDERER: {resp.Message.ToUpperInvariant()}"
            : "100% OFFLINE // RENDERER NOT RUNNING";
        StartRendererBtn.IsEnabled = !resp.Ok;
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
        PauseOnBatteryBox.IsChecked = _settings.PauseOnBattery;
        StartWithWindowsBox.IsChecked = _settings.StartWithWindows;
        MonitorModeCombo.SelectedItem = _settings.MonitorMode;
        PlaylistEnabledBox.IsChecked = _settings.PlaylistEnabled;
        PlaylistShuffleBox.IsChecked = _settings.PlaylistShuffle;
        PlaylistIntervalBox.Text = _settings.PlaylistIntervalMinutes.ToString();
        WatchedFoldersList.ItemsSource = _settings.WatchedFolders.ToList();

        StorageModeText.Text = _paths.IsPortable
            ? "Mode: Portable (./data/ — zero registry writes)"
            : "Mode: Per-User (%LOCALAPPDATA%\\ProjectWall)";
    }

    private void RefreshLibraryList()
    {
        _libraryStore.Load();
        var borderBrush = (Brush)FindResource("BorderBrush");
        var accentBrush = (Brush)FindResource("AccentBrush");

        if (_currentFolder is not null)
        {
            BackToRootBtn.Visibility = Visibility.Visible;
            LibraryHeaderLabel.Text = $"FOLDER // {_currentFolder.ToUpperInvariant()}";

            var items = _libraryStore.Entries
                .Where(e => string.Equals(e.FolderName, _currentFolder, StringComparison.OrdinalIgnoreCase))
                .Select(e => CreateFileCard(e, borderBrush));

            LibraryItemsControl.ItemsSource = SortCards(items).ToList();
            return;
        }

        BackToRootBtn.Visibility = Visibility.Collapsed;
        LibraryHeaderLabel.Text = "DROP LOCAL IMAGES OR VIDEOS HERE // VALIDATED & DEFENDER-SCANNED LOCALLY";

        var folderCards = _libraryStore.Entries
            .Where(e => !string.IsNullOrWhiteSpace(e.FolderName))
            .GroupBy(e => e.FolderName!, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var totalSize = g.Sum(x => ResolveSizeBytes(x));
                var latest = g.Max(x => x.ImportedAtUtc);
                return new LibraryCardView(
                    IsFolder: true,
                    Id: g.Key,
                    DisplayName: g.Key,
                    StoredPath: string.Empty,
                    IsVideo: false,
                    FileSizeBytes: totalSize,
                    ImportedAtUtc: latest,
                    BadgeText: $"FOLDER • {g.Count()} ITEM(S) • {FormatBytes(totalSize)}",
                    PrimaryActionText: "OPEN FOLDER",
                    PlaceholderLabel: $"FOLDER // {g.Count()}",
                    CardBorderBrush: accentBrush,
                    Thumbnail: null);
            });

        var looseCards = _libraryStore.Entries
            .Where(e => string.IsNullOrWhiteSpace(e.FolderName))
            .Select(e => CreateFileCard(e, borderBrush));

        LibraryItemsControl.ItemsSource = SortCards(folderCards)
            .Concat(SortCards(looseCards))
            .ToList();
    }

    private LibraryCardView CreateFileCard(LibraryEntry e, Brush borderBrush)
    {
        var sizeBytes = ResolveSizeBytes(e);
        var kind = e.IsVideo ? "VIDEO" : "IMAGE";
        var scan = e.ScanOutcome switch
        {
            AvScanOutcome.Clean => "CLEAN",
            AvScanOutcome.ThreatQuarantined => "QUARANTINED",
            _ => "UNSCANNED"
        };

        return new LibraryCardView(
            IsFolder: false,
            Id: e.Id,
            DisplayName: e.DisplayName,
            StoredPath: e.StoredPath,
            IsVideo: e.IsVideo,
            FileSizeBytes: sizeBytes,
            ImportedAtUtc: e.ImportedAtUtc,
            BadgeText: $"{kind} • {scan} • {FormatBytes(sizeBytes)}",
            PrimaryActionText: "APPLY",
            PlaceholderLabel: e.IsVideo ? "VIDEO // HW DECODE" : string.Empty,
            CardBorderBrush: borderBrush,
            Thumbnail: LoadThumbnail(e.StoredPath, e.IsVideo));
    }

    private IEnumerable<LibraryCardView> SortCards(IEnumerable<LibraryCardView> cards) => _sortMode switch
    {
        SortMode.NameDesc => cards.OrderByDescending(c => c.DisplayName, StringComparer.OrdinalIgnoreCase),
        SortMode.DateNewest => cards.OrderByDescending(c => c.ImportedAtUtc),
        SortMode.DateOldest => cards.OrderBy(c => c.ImportedAtUtc),
        SortMode.SizeLargest => cards.OrderByDescending(c => c.FileSizeBytes),
        SortMode.SizeSmallest => cards.OrderBy(c => c.FileSizeBytes),
        _ => cards.OrderBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
    };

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

    private static BitmapImage? LoadThumbnail(string storedPath, bool isVideo)
    {
        if (isVideo || !File.Exists(storedPath))
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 280;
            bmp.UriSource = new Uri(storedPath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void OnSortModeChanged(object sender, SelectionChangedEventArgs e)
    {
        _sortMode = SortModeCombo.SelectedIndex switch
        {
            1 => SortMode.NameDesc,
            2 => SortMode.DateNewest,
            3 => SortMode.DateOldest,
            4 => SortMode.SizeLargest,
            5 => SortMode.SizeSmallest,
            _ => SortMode.NameAsc
        };

        if (IsLoaded)
            RefreshLibraryList();
    }

    private void OnBackToRootClick(object sender, RoutedEventArgs e)
    {
        _currentFolder = null;
        RefreshLibraryList();
    }

    private async void OnStartRendererClick(object sender, RoutedEventArgs e)
    {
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
        FooterMessageText.Text = resp.Message;
        UpdateRendererStatusUi(await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus)));
    }

    private void OnImportFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import Local Wallpapers",
            Multiselect = true,
            Filter = "Supported Media|*.mp4;*.m4v;*.mov;*.wmv;*.png;*.jpg;*.jpeg;*.bmp;*.webp"
        };

        if (dialog.ShowDialog() == true)
            ImportPaths(dialog.FileNames, _currentFolder);
    }

    private void OnImportFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Import Wallpapers From Local Folder" };
        if (dialog.ShowDialog() != true)
            return;

        var folderName = Path.GetFileName(dialog.FolderName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(folderName))
            folderName = "Imported Folder";

        var files = Directory.EnumerateFiles(dialog.FolderName, "*.*", SearchOption.TopDirectoryOnly).ToArray();
        ImportPaths(files, folderName);
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;

        var looseFiles = new List<string>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                var folderName = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var files = Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly);
                ImportPaths(files, folderName);
            }
            else
            {
                looseFiles.Add(path);
            }
        }

        if (looseFiles.Count > 0)
            ImportPaths(looseFiles, _currentFolder);
    }

    private void ImportPaths(IEnumerable<string> paths, string? folderName)
    {
        var imported = 0;
        var lastMessage = string.Empty;

        foreach (var path in paths)
        {
            if (Directory.Exists(path))
                continue;

            var result = WallpaperImporter.ImportFile(path, _paths, _libraryStore, folderName: folderName);
            lastMessage = result.Message;
            if (result.Success)
                imported++;
        }

        RefreshLibraryList();
        FooterMessageText.Text = imported > 0
            ? $"Imported {imported} file(s). {lastMessage}"
            : $"Import blocked/failed: {lastMessage}";
    }

    private async void OnPrimaryCardActionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not LibraryCardView card)
            return;

        if (card.IsFolder)
        {
            _currentFolder = card.DisplayName;
            RefreshLibraryList();
            return;
        }

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ApplyWallpaper, card.StoredPath));
        FooterMessageText.Text = resp.Ok ? $"Applied: {card.DisplayName}" : resp.Message;
        UpdateRendererStatusUi(await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetStatus)));
    }

    private void OnRemoveCardClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not LibraryCardView card)
            return;

        if (card.IsFolder)
        {
            _libraryStore.RemoveFolder(card.DisplayName);
            FooterMessageText.Text = $"Removed folder '{card.DisplayName}' from library (original files preserved).";
        }
        else
        {
            _libraryStore.Remove(card.Id);
            FooterMessageText.Text = $"Removed '{card.DisplayName}' from library (original file preserved).";
        }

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
            WatchedFoldersList.ItemsSource = _settings.WatchedFolders.ToList();
            await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
            FooterMessageText.Text = "Watched folder added and synced.";
        }
    }

    private async void OnRemoveWatchFolderClick(object sender, RoutedEventArgs e)
    {
        if (WatchedFoldersList.SelectedItem is not string selected)
            return;

        _settings.WatchedFolders.Remove(selected);
        _settings.Save(_paths);
        WatchedFoldersList.ItemsSource = _settings.WatchedFolders.ToList();
        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        FooterMessageText.Text = "Watched folder removed.";
    }

    private async void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(FpsCapBox.Text, out var fps)) _settings.FpsCap = Math.Clamp(fps, 5, 120);
        if (int.TryParse(RamLimitBox.Text, out var ram)) _settings.WatchdogRamLimitMb = Math.Clamp(ram, 100, 4096);
        if (double.TryParse(CpuPauseBox.Text, out var cp)) _settings.CpuPausePercent = Math.Clamp(cp, 20, 99);
        if (double.TryParse(CpuResumeBox.Text, out var cr)) _settings.CpuResumePercent = Math.Clamp(cr, 10, _settings.CpuPausePercent - 5);
        if (double.TryParse(GpuPauseBox.Text, out var gp)) _settings.GpuPausePercent = Math.Clamp(gp, 20, 99);
        if (double.TryParse(GpuResumeBox.Text, out var gr)) _settings.GpuResumePercent = Math.Clamp(gr, 10, _settings.GpuPausePercent - 5);
        if (int.TryParse(PlaylistIntervalBox.Text, out var interval)) _settings.PlaylistIntervalMinutes = Math.Clamp(interval, 1, 1440);

        _settings.DesktopPhysicsEnabled = PhysicsEnabledBox.IsChecked == true;
        _settings.PauseOnBattery = PauseOnBatteryBox.IsChecked == true;
        _settings.StartWithWindows = StartWithWindowsBox.IsChecked == true;
        _settings.PlaylistEnabled = PlaylistEnabledBox.IsChecked == true;
        _settings.PlaylistShuffle = PlaylistShuffleBox.IsChecked == true;
        if (MonitorModeCombo.SelectedItem is MultiMonitorMode mode)
            _settings.MonitorMode = mode;

        _settings.Save(_paths);
        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        FooterMessageText.Text = resp.Ok ? "Settings saved and applied to renderer." : "Settings saved locally (start renderer to apply live).";
    }

    private sealed record LibraryCardView(
        bool IsFolder,
        string Id,
        string DisplayName,
        string StoredPath,
        bool IsVideo,
        long FileSizeBytes,
        DateTimeOffset ImportedAtUtc,
        string BadgeText,
        string PrimaryActionText,
        string PlaceholderLabel,
        Brush CardBorderBrush,
        BitmapImage? Thumbnail);
}
