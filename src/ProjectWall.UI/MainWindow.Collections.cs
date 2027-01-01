using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;

namespace ProjectWall.UI;

public partial class MainWindow
{
    private static readonly HashSet<string> SupportedWatchedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif", ".mp4", ".m4v", ".mov", ".wmv"
    };

    private sealed record WatchedFolderCardView(
        WatchedFolderConfig Config,
        string DisplayName,
        string FolderPath,
        string StatusText,
        Brush StatusFgBrush,
        Brush StatusBgBrush,
        Brush StatusBorderBrush,
        Brush CardBorderBrush,
        string FilesFoundText,
        string ImportedCountText,
        string PendingCountText,
        string AutoScanBadgeText,
        string SubfoldersBadgeText,
        string AutoScanMenuText,
        string SubfoldersMenuText,
        string LastScanText,
        string ErrorMessage,
        Visibility ErrorVisibility);

    private bool _isScanningWatchedFolders;

    private async Task RefreshCollectionsDashboardAsync(bool recomputeFolderCounts = true)
    {
        _settings = AppSettings.Load(_paths);
        _settings.SyncWatchedFolders();
        _libraryStore.Load();

        var configs = _settings.WatchedFolderConfigs;
        var entries = _libraryStore.Entries;

        if (recomputeFolderCounts)
        {
            await Task.Run(() =>
            {
                foreach (var cfg in configs)
                    EvaluateFolderCounts(cfg, entries);
            });
        }

        var cards = new List<WatchedFolderCardView>();
        var totalPending = 0;

        var successBrush = (Brush)FindResource("SuccessBrush");
        var warningBrush = (Brush)FindResource("WarningBrush");
        var errorBrush = (Brush)FindResource("ErrorBrush");
        var borderBrush = (Brush)FindResource("BorderBrush");
        var dangerBorder = (Brush)FindResource("DangerBorderBrush");

        foreach (var cfg in configs)
        {
            totalPending += Math.Max(0, cfg.PendingCount);
            var hasError = !string.IsNullOrWhiteSpace(cfg.LastError);

            string statusText;
            Brush fg;
            Brush bg;
            Brush sb;
            Brush cb;

            if (hasError)
            {
                statusText = "Error";
                fg = errorBrush;
                bg = (Brush)FindResource("DangerHoverBrush");
                sb = dangerBorder;
                cb = dangerBorder;
            }
            else if (!cfg.AutoScan)
            {
                statusText = "Manual";
                fg = warningBrush;
                bg = (Brush)FindResource("GoldBgBrush");
                sb = (Brush)new BrushConverter().ConvertFromString("#5C4C16")!;
                cb = borderBrush;
            }
            else
            {
                statusText = "Watching";
                fg = successBrush;
                bg = (Brush)new BrushConverter().ConvertFromString("#12261E")!;
                sb = (Brush)new BrushConverter().ConvertFromString("#1F4D37")!;
                cb = borderBrush;
            }

            var lastScan = cfg.LastScanUtc.HasValue
                ? $"Last scan: {cfg.LastScanUtc.Value.ToLocalTime():g}"
                : "Last scan: Never";

            cards.Add(new WatchedFolderCardView(
                Config: cfg,
                DisplayName: string.IsNullOrWhiteSpace(cfg.DisplayName) ? AppSettings.GetDefaultFolderDisplayName(cfg.Path) : cfg.DisplayName,
                FolderPath: cfg.Path,
                StatusText: statusText,
                StatusFgBrush: fg,
                StatusBgBrush: bg,
                StatusBorderBrush: sb,
                CardBorderBrush: cb,
                FilesFoundText: cfg.FilesFound.ToString(),
                ImportedCountText: cfg.ImportedCount.ToString(),
                PendingCountText: cfg.PendingCount.ToString(),
                AutoScanBadgeText: cfg.AutoScan ? "Auto-scan ON" : "Auto-scan OFF",
                SubfoldersBadgeText: cfg.IncludeSubfolders ? "Subfolders ON" : "Subfolders OFF",
                AutoScanMenuText: cfg.AutoScan ? "Disable Auto-Scan" : "Enable Auto-Scan",
                SubfoldersMenuText: cfg.IncludeSubfolders ? "Exclude Subfolders" : "Include Subfolders",
                LastScanText: lastScan,
                ErrorMessage: cfg.LastError ?? string.Empty,
                ErrorVisibility: hasError ? Visibility.Visible : Visibility.Collapsed));
        }

        WatchedFolderCardsList.ItemsSource = cards;
        WatchedFoldersEmptyState.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        WatchedFolderSummaryBadgeText.Text = $"{cards.Count} configured • {configs.Count(c => c.AutoScan && string.IsNullOrWhiteSpace(c.LastError))} watching";

        OverviewWatchedFoldersCount.Text = configs.Count.ToString("00");
        OverviewImportedMediaCount.Text = entries.Count.ToString();
        OverviewPendingFilesCount.Text = totalPending.ToString("00");

        CustomCollectionsList.ItemsSource = _settings.CustomCollections.ToList();
        CustomCollectionsEmptyText.Visibility = _settings.CustomCollections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CollectionsLastUpdatedText.Text = $"Last updated: {DateTimeOffset.Now:HH:mm:ss}";
    }

    private static void EvaluateFolderCounts(WatchedFolderConfig cfg, IReadOnlyList<LibraryEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(cfg.Path) || !Directory.Exists(cfg.Path))
        {
            cfg.FilesFound = 0;
            cfg.ImportedCount = 0;
            cfg.PendingCount = 0;
            cfg.LastError = "Folder does not exist or is currently disconnected. Reconnect the drive or remove this watched entry.";
            return;
        }

        if (WallpaperValidator.HasReparsePointInHierarchy(cfg.Path))
        {
            cfg.FilesFound = 0;
            cfg.ImportedCount = 0;
            cfg.PendingCount = 0;
            cfg.LastError = "Folder path contains a symbolic link or reparse point, which is blocked by security policy.";
            return;
        }

        try
        {
            var option = cfg.IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            var diskFiles = EnumerateSupportedMediaFilesSafe(cfg.Path, option);
            var defaultName = AppSettings.GetDefaultFolderDisplayName(cfg.Path);

            var matchingEntries = entries.Where(e =>
                string.Equals(e.FolderName, cfg.DisplayName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.FolderName, defaultName, StringComparison.OrdinalIgnoreCase)).ToList();

            var importedByNameAndSize = new HashSet<string>(
                entries.Select(e => $"{e.DisplayName}|{e.FileSizeBytes}"),
                StringComparer.OrdinalIgnoreCase);

            var importedOnDisk = 0;
            foreach (var file in diskFiles)
            {
                try
                {
                    var fi = new FileInfo(file);
                    if (importedByNameAndSize.Contains($"{fi.Name}|{fi.Length}"))
                        importedOnDisk++;
                }
                catch
                {
                }
            }

            cfg.FilesFound = diskFiles.Count;
            cfg.ImportedCount = Math.Max(importedOnDisk, matchingEntries.Count);
            cfg.PendingCount = Math.Max(0, diskFiles.Count - importedOnDisk);
            cfg.LastError = null;
        }
        catch (UnauthorizedAccessException)
        {
            cfg.LastError = "Access denied while inspecting this folder. Check Windows folder permissions.";
        }
        catch (Exception ex)
        {
            cfg.LastError = $"Folder inspection failed: {ex.Message}";
        }
    }

    private static List<string> EnumerateSupportedMediaFilesSafe(string rootDir, SearchOption option)
    {
        var results = new List<string>();
        var pendingDirs = new Stack<string>();
        pendingDirs.Push(rootDir);

        while (pendingDirs.Count > 0)
        {
            var dir = pendingDirs.Pop();
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(dir);
            }
            catch
            {
                if (string.Equals(dir, rootDir, StringComparison.OrdinalIgnoreCase))
                    throw;
                continue;
            }

            foreach (var file in files)
            {
                if (SupportedWatchedExtensions.Contains(Path.GetExtension(file)))
                    results.Add(file);
            }

            if (option == SearchOption.AllDirectories)
            {
                try
                {
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0)
                            pendingDirs.Push(sub);
                    }
                }
                catch
                {
                }
            }
        }

        return results;
    }

    private async void OnAddWatchFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select Folder to Watch" };
        if (dialog.ShowDialog() != true)
            return;

        if (_settings.WatchedFolderConfigs.Any(c => string.Equals(c.Path, dialog.FolderName, StringComparison.OrdinalIgnoreCase)))
        {
            ShowToast("Already Watched", "That folder is already in your watched folders list.", ActivitySeverity.Info);
            return;
        }

        var cfg = new WatchedFolderConfig
        {
            Path = dialog.FolderName,
            DisplayName = AppSettings.GetDefaultFolderDisplayName(dialog.FolderName),
            IncludeSubfolders = false,
            AutoScan = true
        };

        _settings.WatchedFolderConfigs.Add(cfg);
        _settings.SyncWatchedFolders();
        _settings.Save(_paths);

        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        await ScanSingleFolderAsync(cfg);
        ShowToast("Watched Folder Added", $"Now watching \"{cfg.DisplayName}\".", ActivitySeverity.Success);
    }

    private async void OnScanAllWatchedFoldersClick(object sender, RoutedEventArgs e)
    {
        if (_isScanningWatchedFolders)
            return;

        _settings = AppSettings.Load(_paths);
        _settings.SyncWatchedFolders();
        if (_settings.WatchedFolderConfigs.Count == 0)
        {
            ShowToast("No Folders", "Add a watched folder first to scan.", ActivitySeverity.Info);
            return;
        }

        await RunWatchedFolderScanAsync(_settings.WatchedFolderConfigs);
    }

    private async void OnFolderScanNowClick(object sender, RoutedEventArgs e)
    {
        if (_isScanningWatchedFolders)
            return;

        if (ExtractFolderCard(sender) is not { } card)
            return;

        await ScanSingleFolderAsync(card.Config);
    }

    private async Task ScanSingleFolderAsync(WatchedFolderConfig cfg)
    {
        var target = _settings.WatchedFolderConfigs.FirstOrDefault(c =>
            string.Equals(c.Path, cfg.Path, StringComparison.OrdinalIgnoreCase)) ?? cfg;
        await RunWatchedFolderScanAsync([target]);
    }

    private async Task RunWatchedFolderScanAsync(IReadOnlyList<WatchedFolderConfig> targets)
    {
        if (_isScanningWatchedFolders || targets.Count == 0)
            return;

        _isScanningWatchedFolders = true;
        ScanAllFoldersBtn.IsEnabled = false;
        CollectionsScanStatusText.Text = targets.Count == 1
            ? $"Scanning \"{targets[0].DisplayName}\"..."
            : $"Scanning {targets.Count} watched folders...";
        CollectionsScanBar.Visibility = Visibility.Visible;

        var totalImported = 0;
        var totalRejected = 0;
        var totalQuarantined = 0;
        var folderErrors = 0;

        try
        {
            var allowUnscanned = _settings.AllowUnscannedImports;
            await Task.Run(() =>
            {
                foreach (var cfg in targets)
                {
                    if (!Directory.Exists(cfg.Path))
                    {
                        cfg.LastError = "Folder is missing or disconnected.";
                        cfg.LastScanUtc = DateTimeOffset.UtcNow;
                        folderErrors++;
                        continue;
                    }

                    if (WallpaperValidator.HasReparsePointInHierarchy(cfg.Path))
                    {
                        cfg.LastError = "Blocked: path contains a symlink or reparse point.";
                        cfg.LastScanUtc = DateTimeOffset.UtcNow;
                        folderErrors++;
                        continue;
                    }

                    try
                    {
                        var option = cfg.IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                        var files = EnumerateSupportedMediaFilesSafe(cfg.Path, option);
                        foreach (var file in files)
                        {
                            var res = WallpaperImporter.ImportFile(
                                file,
                                _paths,
                                _libraryStore,
                                folderName: cfg.DisplayName,
                                allowUnscannedImports: allowUnscanned);
                            if (res.Success)
                                totalImported++;
                            else if (!res.IsDuplicate)
                            {
                                if (res.Message.Contains("quarantined", StringComparison.OrdinalIgnoreCase))
                                    totalQuarantined++;
                                else
                                    totalRejected++;
                            }
                        }

                        cfg.LastScanUtc = DateTimeOffset.UtcNow;
                        cfg.LastError = null;
                        _libraryStore.Load();
                        EvaluateFolderCounts(cfg, _libraryStore.Entries);
                    }
                    catch (Exception ex)
                    {
                        cfg.LastError = $"Scan error: {ex.Message}";
                        cfg.LastScanUtc = DateTimeOffset.UtcNow;
                        folderErrors++;
                    }
                }
            });

            _settings.Save(_paths);
            RefreshLibraryList();
            await RefreshCollectionsDashboardAsync(recomputeFolderCounts: false);

            var summary = $"{totalImported} imported • {totalRejected} rejected • {totalQuarantined} quarantined";
            if (folderErrors > 0)
            {
                RecordActivity("Folder scan completed with errors", $"{folderErrors} folder(s) had access issues ({summary}).", ActivitySeverity.Warning, ActivityTarget.Collections);
                ShowToast("Scan Complete (Warnings)", $"{summary}. Check folder errors.", ActivitySeverity.Warning);
            }
            else
            {
                RecordActivity("Folder scan completed", summary, totalQuarantined > 0 ? ActivitySeverity.Warning : ActivitySeverity.Success, totalQuarantined > 0 ? ActivityTarget.Quarantine : ActivityTarget.Collections);
                ShowToast("Scan Complete", summary, ActivitySeverity.Success);
            }
        }
        finally
        {
            CollectionsScanBar.Visibility = Visibility.Collapsed;
            ScanAllFoldersBtn.IsEnabled = true;
            _isScanningWatchedFolders = false;
        }
    }

    private async void OnFolderRenameClick(object sender, RoutedEventArgs e)
    {
        if (ExtractFolderCard(sender) is not { } card)
            return;

        var newName = AppDialogs.PromptText(
            this,
            "Rename Display Name",
            $"Enter a display name for:\n{card.FolderPath}",
            card.DisplayName,
            "Rename");

        if (string.IsNullOrWhiteSpace(newName) || string.Equals(newName, card.DisplayName, StringComparison.Ordinal))
            return;

        var cfg = _settings.WatchedFolderConfigs.FirstOrDefault(c =>
            string.Equals(c.Path, card.FolderPath, StringComparison.OrdinalIgnoreCase));
        if (cfg is null)
            return;

        cfg.DisplayName = newName;
        _settings.Save(_paths);
        await RefreshCollectionsDashboardAsync(recomputeFolderCounts: false);
        ShowToast("Folder Renamed", $"Display name updated to \"{newName}\".", ActivitySeverity.Info);
    }

    private async void OnFolderToggleAutoScanClick(object sender, RoutedEventArgs e)
    {
        if (ExtractFolderCard(sender) is { } card)
            await ToggleFolderAutoScanAsync(card.Config);
    }

    private async void OnFolderToggleAutoScanBadgeClick(object sender, MouseButtonEventArgs e)
    {
        if (ExtractFolderCard(sender) is { } card)
            await ToggleFolderAutoScanAsync(card.Config);
    }

    private async Task ToggleFolderAutoScanAsync(WatchedFolderConfig sourceCfg)
    {
        var cfg = _settings.WatchedFolderConfigs.FirstOrDefault(c =>
            string.Equals(c.Path, sourceCfg.Path, StringComparison.OrdinalIgnoreCase));
        if (cfg is null)
            return;

        cfg.AutoScan = !cfg.AutoScan;
        _settings.Save(_paths);
        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        await RefreshCollectionsDashboardAsync(recomputeFolderCounts: false);
        ShowToast("Auto-Scan Updated", $"\"{cfg.DisplayName}\" auto-scan is now {(cfg.AutoScan ? "ON" : "OFF")}.", ActivitySeverity.Info);
    }

    private async void OnFolderToggleSubfoldersClick(object sender, RoutedEventArgs e)
    {
        if (ExtractFolderCard(sender) is { } card)
            await ToggleFolderSubfoldersAsync(card.Config);
    }

    private async void OnFolderToggleSubfoldersBadgeClick(object sender, MouseButtonEventArgs e)
    {
        if (ExtractFolderCard(sender) is { } card)
            await ToggleFolderSubfoldersAsync(card.Config);
    }

    private async Task ToggleFolderSubfoldersAsync(WatchedFolderConfig sourceCfg)
    {
        var cfg = _settings.WatchedFolderConfigs.FirstOrDefault(c =>
            string.Equals(c.Path, sourceCfg.Path, StringComparison.OrdinalIgnoreCase));
        if (cfg is null)
            return;

        cfg.IncludeSubfolders = !cfg.IncludeSubfolders;
        _settings.Save(_paths);
        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        await RefreshCollectionsDashboardAsync(recomputeFolderCounts: true);
        ShowToast("Subfolder Scope Updated", $"\"{cfg.DisplayName}\" {(cfg.IncludeSubfolders ? "now includes" : "now excludes")} subfolders.", ActivitySeverity.Info);
    }

    private void OnFolderOpenExplorerClick(object sender, RoutedEventArgs e)
    {
        if (ExtractFolderCard(sender) is not { } card)
            return;

        if (!Directory.Exists(card.FolderPath))
        {
            ShowToast("Folder Unavailable", "This folder path does not exist or is disconnected.", ActivitySeverity.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo { FileName = card.FolderPath, UseShellExecute = true });
    }

    private async void OnFolderRemoveClick(object sender, RoutedEventArgs e)
    {
        if (ExtractFolderCard(sender) is not { } card)
            return;

        var confirmed = AppDialogs.Confirm(
            this,
            "Remove Watched Folder",
            $"Stop watching \"{card.DisplayName}\"?\n\nPath: {card.FolderPath}\n\nWallpapers already imported into your library will be kept.",
            "Stop Watching",
            isDanger: true);

        if (!confirmed)
            return;

        _settings.WatchedFolderConfigs.RemoveAll(c => string.Equals(c.Path, card.FolderPath, StringComparison.OrdinalIgnoreCase));
        _settings.WatchedFolders.RemoveAll(p => string.Equals(p, card.FolderPath, StringComparison.OrdinalIgnoreCase));
        _settings.Save(_paths);

        await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        await RefreshCollectionsDashboardAsync(recomputeFolderCounts: false);
        RecordActivity("Stopped watching folder", card.DisplayName, ActivitySeverity.Info, ActivityTarget.Collections);
        ShowToast("Folder Removed", $"Stopped watching \"{card.DisplayName}\".", ActivitySeverity.Info);
    }

    private static WatchedFolderCardView? ExtractFolderCard(object sender) =>
        (sender as FrameworkElement)?.Tag as WatchedFolderCardView;
}
