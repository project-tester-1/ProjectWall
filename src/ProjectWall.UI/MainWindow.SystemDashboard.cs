using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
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
    private sealed record ValidationEventRowView(
        ValidationEventRecord Record,
        string FileName,
        string ResultText,
        string ScanDateText,
        string ReasonText,
        Visibility ReasonVisibility,
        Brush BadgeBgBrush,
        Brush BadgeFgBrush);

    private sealed record QuarantineItemView(
        QuarantineFileInfo Info,
        string OriginalFileName,
        string MetaSummary,
        string Reason);

    private sealed record SecurityWarningView(
        SecurityWarningRecord Record,
        string HeaderText,
        string Message);

    private sealed record VisualMonitorPreview(
        int MonitorIndex,
        string Label,
        string Resolution,
        double PreviewWidth,
        double PreviewHeight,
        Brush FillBrush,
        Brush BorderBrush,
        string TooltipText);

    private readonly List<double> _fpsSamples = [];
    private readonly List<double> _memSamples = [];
    private string _validationFilter = "All";
    private bool _isRefreshingDashboard;
    private bool _suppressSettingsDirtyTracking;

    private async void OnRefreshDashboardClick(object sender, RoutedEventArgs e)
    {
        await RefreshSystemDashboardAsync(showLoadingIndicator: true);
    }

    private void OnJumpToDiagnosticsSectionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string tag)
            ScrollToDiagnosticsSection(tag);
    }

    private void OnOpenLogsFolderClick(object sender, RoutedEventArgs e)
    {
        _paths.EnsureDirectoriesExist();
        Process.Start(new ProcessStartInfo { FileName = _paths.LogsDir, UseShellExecute = true });
    }

    private void OnOpenConfigFolderClick(object sender, RoutedEventArgs e)
    {
        _paths.EnsureDirectoriesExist();
        Process.Start(new ProcessStartInfo { FileName = _paths.ConfigDir, UseShellExecute = true });
    }

    private async Task RefreshSystemDashboardAsync(bool showLoadingIndicator = false)
    {
        if (_isRefreshingDashboard)
            return;

        _isRefreshingDashboard = true;
        if (showLoadingIndicator)
            DiagnosticsLoadingBar.Visibility = Visibility.Visible;

        try
        {
            var ownProcs = FindOwnRendererProcesses();
            var isProcessRunning = ownProcs.Count > 0;
            foreach (var p in ownProcs) p.Dispose();

            var diagResp = isProcessRunning
                ? await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetDiagnostics))
                : new IpcResponse(false, "Stopped");

            UpdateRendererDiagnosticsUi(isProcessRunning, diagResp);
            RefreshMediaValidationAndSecurityUi();
            await RefreshApplicationStorageUiAsync();
            DashboardLastUpdatedText.Text = $"Last updated: {DateTimeOffset.Now:HH:mm:ss}";
        }
        finally
        {
            if (showLoadingIndicator)
                DiagnosticsLoadingBar.Visibility = Visibility.Collapsed;
            _isRefreshingDashboard = false;
        }
    }

    private void UpdateRendererDiagnosticsUi(bool isProcessRunning, IpcResponse diagResp)
    {
        var successBrush = (Brush)FindResource("SuccessBrush");
        var warningBrush = (Brush)FindResource("WarningBrush");
        var errorBrush = (Brush)FindResource("ErrorBrush");
        var secondaryBrush = (Brush)FindResource("SecondaryTextBrush");
        var borderBrush = (Brush)FindResource("BorderBrush");

        if (_isStartingRenderer)
        {
            DashRendererStateBadge.Text = "Starting";
            DashRendererStateBadge.Foreground = warningBrush;
            DashRendererPauseReasonBanner.Visibility = Visibility.Collapsed;
            return;
        }

        if (!isProcessRunning)
        {
            DashRendererStateBadge.Text = "Stopped";
            DashRendererStateBadge.Foreground = secondaryBrush;
            DashActiveWallpaperText.Text = "Active wallpaper: None";
            DashFpsMetricText.Text = $"0 / {_settings.FpsCap}";
            DashMemoryMetricText.Text = "0.0 MB";
            DashUptimeMetricText.Text = "0s";
            DashPlaybackStateMetricText.Text = "Stopped";
            DashEngineMetricText.Text = "None";
            DashLastRestartMetricText.Text = "—";
            DashRendererPauseReasonBanner.Visibility = Visibility.Visible;
            DashRendererPauseReasonBanner.Background = (Brush)FindResource("InputBrush");
            DashRendererPauseReasonBanner.BorderBrush = borderBrush;
            DashRendererPauseReasonText.Foreground = secondaryBrush;
            DashRendererPauseReasonText.Text = "Renderer process is stopped intentionally or not yet started. Click Start to launch live rendering.";
            DashStartBtn.IsEnabled = true;
            DashStopBtn.IsEnabled = false;
            DashPauseBtn.IsEnabled = false;
            PushPerformanceSample(0, 0);
            return;
        }

        if (!diagResp.Ok)
        {
            DashRendererStateBadge.Text = "Unresponsive";
            DashRendererStateBadge.Foreground = errorBrush;
            DashPlaybackStateMetricText.Text = "Unexpected failure";
            DashRendererPauseReasonBanner.Visibility = Visibility.Visible;
            DashRendererPauseReasonBanner.Background = (Brush)FindResource("DangerHoverBrush");
            DashRendererPauseReasonBanner.BorderBrush = (Brush)FindResource("DangerBorderBrush");
            DashRendererPauseReasonText.Foreground = (Brush)new BrushConverter().ConvertFromString("#FCA5A5")!;
            DashRendererPauseReasonText.Text = $"Unexpected renderer failure: {diagResp.Message}. Stop and restart the renderer if the pipe remains unresponsive.";
            DashStartBtn.IsEnabled = false;
            DashStopBtn.IsEnabled = true;
            DashPauseBtn.IsEnabled = false;
            return;
        }

        var diag = JsonSerializer.Deserialize<RendererDiagnostics>(diagResp.Message);
        if (diag is null)
            return;

        DashRendererStateBadge.Text = diag.State;
        DashRendererStateBadge.Foreground = diag.State switch
        {
            "Error" => errorBrush,
            "Paused" => warningBrush,
            _ => successBrush
        };

        DashActiveWallpaperText.Text = $"Active wallpaper: {diag.ActiveWallpaper}";
        DashFpsMetricText.Text = $"{diag.CurrentFps:0.#} / {diag.FpsCap}";
        DashMemoryMetricText.Text = $"{diag.WorkingSetMb:0.0} MB";
        DashUptimeMetricText.Text = FormatUptime(diag.UptimeSeconds);
        DashEngineMetricText.Text = string.IsNullOrWhiteSpace(diag.Engine) ? "None" : diag.Engine;
        DashLastRestartMetricText.Text = diag.LastRestartUtc.HasValue
            ? diag.LastRestartUtc.Value.ToLocalTime().ToString("HH:mm:ss")
            : "—";

        var pauseReason = diag.PauseReason ?? "None";
        if (diag.State == "Error" || pauseReason.StartsWith("Unexpected", StringComparison.OrdinalIgnoreCase))
        {
            DashPlaybackStateMetricText.Text = "Failed unexpectedly";
            DashRendererPauseReasonBanner.Visibility = Visibility.Visible;
            DashRendererPauseReasonBanner.Background = (Brush)FindResource("DangerHoverBrush");
            DashRendererPauseReasonBanner.BorderBrush = (Brush)FindResource("DangerBorderBrush");
            DashRendererPauseReasonText.Foreground = (Brush)new BrushConverter().ConvertFromString("#FCA5A5")!;
            DashRendererPauseReasonText.Text = $"Unexpected failure: {diag.LastError} ({pauseReason}). Live playback fell back to static wallpaper to keep the desktop stable.";
        }
        else if (diag.State == "Paused" || pauseReason.StartsWith("Intentional", StringComparison.OrdinalIgnoreCase))
        {
            DashPlaybackStateMetricText.Text = "Paused intentionally";
            DashRendererPauseReasonBanner.Visibility = Visibility.Visible;
            DashRendererPauseReasonBanner.Background = (Brush)FindResource("GoldBgBrush");
            DashRendererPauseReasonBanner.BorderBrush = (Brush)new BrushConverter().ConvertFromString("#5C4C16")!;
            DashRendererPauseReasonText.Foreground = warningBrush;
            DashRendererPauseReasonText.Text = $"Intentional pause active — {pauseReason.Replace("Intentional:", string.Empty, StringComparison.OrdinalIgnoreCase).Trim()}. Renderer will resume automatically when the condition clears.";
        }
        else
        {
            DashPlaybackStateMetricText.Text = diag.State;
            DashRendererPauseReasonBanner.Visibility = Visibility.Collapsed;
        }

        DashStartBtn.IsEnabled = false;
        DashStopBtn.IsEnabled = true;
        DashPauseBtn.IsEnabled = diag.State is "Running" or "Paused";
        DashPauseBtn.Content = diag.State == "Paused" ? "Resume" : "Pause";

        var history = diag.ErrorHistory?.Where(x => !string.IsNullOrWhiteSpace(x)).ToList() ?? [];
        if (history.Count == 0 && !string.IsNullOrWhiteSpace(diag.LastError) && !string.Equals(diag.LastError, "None", StringComparison.OrdinalIgnoreCase))
            history.Add(diag.LastError);

        DashRendererErrorHistoryList.ItemsSource = history;
        DashRendererErrorEmptyText.Visibility = history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        PushPerformanceSample(diag.CurrentFps, diag.WorkingSetMb);
    }

    private void PushPerformanceSample(double fps, double memMb)
    {
        _fpsSamples.Add(Math.Max(0, fps));
        _memSamples.Add(Math.Max(0, memMb));
        while (_fpsSamples.Count > 40) _fpsSamples.RemoveAt(0);
        while (_memSamples.Count > 40) _memSamples.RemoveAt(0);
        RedrawPerformanceCharts();
    }

    private void OnPerformanceChartsSizeChanged(object sender, SizeChangedEventArgs e) => RedrawPerformanceCharts();

    private void RedrawPerformanceCharts()
    {
        PlotSparkline(FpsSparklineCanvas, FpsSparklinePoly, _fpsSamples, Math.Max(30, _settings.FpsCap));
        PlotSparkline(MemSparklineCanvas, MemSparklinePoly, _memSamples, Math.Max(64, _settings.WatchdogRamLimitMb * 0.6));

        var peakFps = _fpsSamples.Count > 0 ? _fpsSamples.Max() : 0;
        var peakMem = _memSamples.Count > 0 ? _memSamples.Max() : 0;
        DashFpsChartPeakText.Text = $"Peak: {peakFps:0.#} FPS";
        DashMemChartPeakText.Text = $"Peak: {peakMem:0.0} MB";
    }

    private static void PlotSparkline(Canvas canvas, System.Windows.Shapes.Polyline poly, IReadOnlyList<double> samples, double minScaleMax)
    {
        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width <= 4 || height <= 4 || samples.Count == 0)
        {
            poly.Points.Clear();
            return;
        }

        var maxVal = Math.Max(minScaleMax, samples.Max() * 1.15);
        var pts = new PointCollection(samples.Count);
        var denom = Math.Max(1, samples.Count - 1);
        for (var i = 0; i < samples.Count; i++)
        {
            var x = samples.Count == 1 ? width : (i * width) / denom;
            var norm = Math.Clamp(samples[i] / maxVal, 0, 1);
            var y = height - 4 - (norm * (height - 8));
            pts.Add(new Point(x, y));
        }

        poly.Points = pts;
    }

    private void RefreshMediaValidationAndSecurityUi()
    {
        _libraryStore.Load();
        using var histStore = new ValidationHistoryStore(_paths);
        var events = histStore.GetValidationEvents();
        var warnings = histStore.GetWarnings(includeAcknowledged: false);
        var quarantinedFiles = histStore.ListQuarantinedFiles();

        var cleanEvents = events.Count(e => e.Result == ValidationResultKind.Clean);
        var rejectedEvents = events.Count(e => e.Result == ValidationResultKind.Rejected);
        var quarantinedEvents = Math.Max(quarantinedFiles.Count, events.Count(e => e.Result == ValidationResultKind.Quarantined));
        var totalScanned = Math.Max(_libraryStore.Entries.Count, cleanEvents + rejectedEvents + quarantinedEvents);
        var pendingCount = _settings.WatchedFolderConfigs.Sum(c => Math.Max(0, c.PendingCount));

        ValTotalScannedText.Text = totalScanned.ToString();
        ValCleanCountText.Text = Math.Max(cleanEvents, _libraryStore.Entries.Count(e => e.ScanOutcome == AvScanOutcome.Clean)).ToString();
        ValRejectedCountText.Text = rejectedEvents.ToString();
        ValQuarantinedCountText.Text = quarantinedFiles.Count.ToString();
        ValPendingCountText.Text = pendingCount.ToString();

        var filtered = events.Where(ev => _validationFilter switch
        {
            "Clean" => ev.Result == ValidationResultKind.Clean,
            "Rejected" => ev.Result == ValidationResultKind.Rejected,
            "Quarantined" => ev.Result == ValidationResultKind.Quarantined,
            _ => true
        }).Take(100).ToList();

        var successBrush = (Brush)FindResource("SuccessBrush");
        var warningBrush = (Brush)FindResource("WarningBrush");
        var dangerBrush = (Brush)FindResource("DangerTextBrush");
        var cardBrush = (Brush)FindResource("CardBrush");

        var rows = filtered.Select(ev =>
        {
            var (fg, bg) = ev.Result switch
            {
                ValidationResultKind.Clean => (successBrush, (Brush)new BrushConverter().ConvertFromString("#12261E")!),
                ValidationResultKind.Quarantined => (dangerBrush, (Brush)FindResource("DangerHoverBrush")),
                _ => (warningBrush, (Brush)FindResource("GoldBgBrush"))
            };
            var showReason = ev.Result != ValidationResultKind.Clean && !string.IsNullOrWhiteSpace(ev.Reason);
            return new ValidationEventRowView(
                ev,
                ev.FileName,
                ev.Result.ToString(),
                ev.ScanDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                ev.Reason,
                showReason ? Visibility.Visible : Visibility.Collapsed,
                bg,
                fg);
        }).ToList();

        var prevSelectedId = (ValidationActivityList.SelectedItem as ValidationEventRowView)?.Record.Id;
        ValidationActivityList.ItemsSource = rows;
        ValidationEmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (rows.Count > 0)
        {
            var match = rows.FirstOrDefault(r => r.Record.Id == prevSelectedId) ?? rows[0];
            ValidationActivityList.SelectedItem = match;
        }
        else
        {
            ClearValidationDetailsPanel();
        }

        // Quarantine viewer
        var qViews = quarantinedFiles.Select(q => new QuarantineItemView(
            q,
            q.OriginalFileName,
            $"{FormatBytes(q.SizeBytes)} • Quarantined {q.QuarantinedAtUtc.ToLocalTime():g} • SHA-256: {q.Sha256[..12]}…",
            q.Reason)).ToList();
        QuarantineFilesList.ItemsSource = qViews;
        QuarantineViewerCountText.Text = $"{qViews.Count} isolated";
        QuarantineEmptyState.Visibility = qViews.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // D. Security 5-part section
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var defenderPath = Path.Combine(programFiles, "Windows Defender", "MpCmdRun.exe");
        var defenderAvailable = File.Exists(defenderPath);

        if (defenderAvailable)
        {
            SecAvStatusText.Text = "Available — Windows Defender CLI (MpCmdRun.exe) active for local staged scans.";
            SecAvExplanationText.Visibility = Visibility.Collapsed;
        }
        else
        {
            SecAvStatusText.Text = "Unavailable — Windows Defender CLI was not found on this system.";
            SecAvExplanationText.Text = "Explanation: MpCmdRun.exe is missing or disabled by policy/third-party AV. ProjectWall still enforces strict extension allowlists, magic-byte file header checks, reparse-point blocking, and executable rejection. Enable Windows Defender or keep 'Allow unscanned imports' turned off to block unverified files.";
            SecAvExplanationText.Visibility = Visibility.Visible;
        }

        var lastCleanScan = histStore.GetLastSuccessfulScanUtc();
        SecLastScanText.Text = lastCleanScan.HasValue
            ? lastCleanScan.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
            : "No clean Defender scans recorded yet.";

        if (quarantinedFiles.Count > 0 || warnings.Any(w => w.Severity is "Critical" or "High"))
        {
            SecPostureBadgeText.Text = "Attention Needed";
            SecPostureBadgeText.Foreground = dangerBrush;
            SecPostureBadge.Background = (Brush)FindResource("DangerHoverBrush");
            SecPostureBadge.BorderBrush = (Brush)FindResource("DangerBorderBrush");
            SecCurrentStatusText.Text = $"{quarantinedFiles.Count} quarantined file(s), {warnings.Count} active warning(s).";
        }
        else if (!defenderAvailable || _settings.AllowUnscannedImports)
        {
            SecPostureBadgeText.Text = "Reduced Coverage";
            SecPostureBadgeText.Foreground = warningBrush;
            SecPostureBadge.Background = (Brush)FindResource("GoldBgBrush");
            SecPostureBadge.BorderBrush = (Brush)new BrushConverter().ConvertFromString("#5C4C16")!;
            SecCurrentStatusText.Text = _settings.AllowUnscannedImports
                ? "Unscanned imports enabled; signature checks active."
                : "Antivirus unavailable; unverified imports blocked.";
        }
        else
        {
            SecPostureBadgeText.Text = "Protected";
            SecPostureBadgeText.Foreground = successBrush;
            SecPostureBadge.Background = (Brush)new BrushConverter().ConvertFromString("#12261E")!;
            SecPostureBadge.BorderBrush = (Brush)new BrushConverter().ConvertFromString("#1F4D37")!;
            SecCurrentStatusText.Text = "Signature validation & local Defender scanning active.";
        }

        var rejectedLines = events
            .Where(e => e.Result is ValidationResultKind.Rejected or ValidationResultKind.Quarantined)
            .Take(20)
            .Select(e => $"{e.ScanDateUtc.ToLocalTime():MM-dd HH:mm} [{e.Result}] {e.FileName} — {e.Reason}")
            .ToList();
        SecRejectedHistoryList.ItemsSource = rejectedLines;
        SecRejectedEmptyText.Visibility = rejectedLines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Persistent security warnings (remain across screen refreshes!)
        var warningViews = warnings.Select(w => new SecurityWarningView(
            w,
            $"[{w.Severity}] {w.Title} ({w.CreatedAtUtc.ToLocalTime():g})",
            w.Message)).ToList();
        SecWarningsList.ItemsSource = warningViews;
        SecWarningsEmptyText.Visibility = warningViews.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ClearValidationDetailsPanel()
    {
        ValDetailFileNameText.Text = "Select an entry to inspect details.";
        ValDetailResultText.Text = "Result: —";
        ValDetailDateText.Text = "Scan date: —";
        ValDetailReasonText.Text = "Reason: —";
        ValDetailHashBox.Text = "—";
    }

    private void OnValidationFilterClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string filter)
            return;

        _validationFilter = filter;
        var active = (Style)FindResource("PillFilterActiveButtonStyle");
        var normal = (Style)FindResource("PillFilterButtonStyle");
        ValFilterAllBtn.Style = filter == "All" ? active : normal;
        ValFilterCleanBtn.Style = filter == "Clean" ? active : normal;
        ValFilterRejectedBtn.Style = filter == "Rejected" ? active : normal;
        ValFilterQuarantinedBtn.Style = filter == "Quarantined" ? active : normal;

        RefreshMediaValidationAndSecurityUi();
    }

    private void OnValidationActivitySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ValidationActivityList.SelectedItem is not ValidationEventRowView row)
        {
            ClearValidationDetailsPanel();
            return;
        }

        ValDetailFileNameText.Text = $"{row.Record.FileName} ({row.Record.SourceKind})";
        ValDetailResultText.Text = $"Result: {row.Record.Result} (AV: {row.Record.ScanOutcome?.ToString() ?? "Not Run"})";
        ValDetailDateText.Text = $"Scan date: {row.Record.ScanDateUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}";
        ValDetailReasonText.Text = $"Reason: {row.Record.Reason}";
        ValDetailHashBox.Text = string.IsNullOrWhiteSpace(row.Record.Sha256) ? "(hash unavailable)" : row.Record.Sha256;
    }

    private void OnCopySelectedValidationHashClick(object sender, RoutedEventArgs e)
    {
        var hash = ValDetailHashBox.Text;
        if (string.IsNullOrWhiteSpace(hash) || hash == "—" || hash.StartsWith("(", StringComparison.Ordinal))
        {
            ShowToast("No Hash Selected", "Select a validation event with a SHA-256 hash first.", ActivitySeverity.Info);
            return;
        }

        Clipboard.SetText(hash);
        ShowToast("Hash Copied", "SHA-256 hash copied to clipboard.", ActivitySeverity.Success);
    }

    private void OnCopySelectedLogEntryClick(object sender, RoutedEventArgs e)
    {
        var tag = (sender as MenuItem)?.Tag as string;
        string? text = tag switch
        {
            "RendererError" => DashRendererErrorHistoryList.SelectedItem as string,
            "Rejected" => SecRejectedHistoryList.SelectedItem as string,
            "Validation" => (ValidationActivityList.SelectedItem as ValidationEventRowView) is { } v
                ? $"{v.ScanDateText} | {v.FileName} | {v.ResultText} | {v.Record.Reason} | SHA256={v.Record.Sha256}"
                : null,
            _ => null
        };

        if (string.IsNullOrWhiteSpace(text))
            return;

        Clipboard.SetText(text);
        ShowToast("Copied", "Log entry copied to clipboard.", ActivitySeverity.Info);
    }

    private void OnInspectQuarantineClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not QuarantineItemView item)
            return;

        using var store = new ValidationHistoryStore(_paths);
        var inspect = store.InspectQuarantinedFile(item.Info.Sha256);
        if (!inspect.Ok)
        {
            ShowToast("Inspection Failed", inspect.Message, ActivitySeverity.Warning);
            return;
        }

        AppDialogs.ShowDetails(
            this,
            "Quarantined File Inspection",
            [
                ("Original Filename", inspect.OriginalFileName),
                ("Quarantined At", inspect.QuarantinedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")),
                ("File Size", FormatBytes(inspect.SizeBytes)),
                ("SHA-256", inspect.Sha256),
                ("Integrity Check", inspect.HashVerified ? "Matches quarantine record" : "Hash mismatch"),
                ("Reason", inspect.Reason),
                ("Header Bytes (Read-Only Hex)", inspect.HeaderHexPreview)
            ],
            "Inspected strictly as passive bytes without executing or decoding the file.");
    }

    private async void OnRestoreQuarantineClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not QuarantineItemView item)
            return;

        var confirmed = AppDialogs.Confirm(
            this,
            "Restore Quarantined File",
            $"Re-validate and restore \"{item.OriginalFileName}\" to your wallpaper library?\n\nProjectWall will verify file signatures and re-run Windows Defender before restoring.",
            "Re-Scan & Restore");

        if (!confirmed)
            return;

        var allowUnscanned = _settings.AllowUnscannedImports;
        var sha = item.Info.Sha256;
        var result = await Task.Run(() =>
        {
            using var store = new ValidationHistoryStore(_paths);
            return store.RestoreQuarantinedFile(sha, _libraryStore, allowUnscanned: allowUnscanned);
        });

        RefreshLibraryList();
        RefreshMediaValidationAndSecurityUi();

        if (result.Ok)
        {
            RecordActivity("Quarantined file restored", result.Message, ActivitySeverity.Success, ActivityTarget.Validation);
            ShowToast("File Restored", result.Message, ActivitySeverity.Success);
        }
        else
        {
            RecordActivity("Quarantine restore blocked", result.Message, ActivitySeverity.Warning, ActivityTarget.Quarantine);
            ShowToast("Restore Blocked", result.Message, ActivitySeverity.Warning);
        }
    }

    private void OnDeleteQuarantineClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not QuarantineItemView item)
            return;

        var confirmed = AppDialogs.Confirm(
            this,
            "Permanently Delete Quarantined File",
            $"Permanently delete \"{item.OriginalFileName}\" from quarantine?\n\nThis cannot be undone.",
            "Delete Permanently",
            isDanger: true);

        if (!confirmed)
            return;

        using var store = new ValidationHistoryStore(_paths);
        var res = store.DeleteQuarantinedFile(item.Info.Sha256);
        RefreshMediaValidationAndSecurityUi();
        ShowToast(res.Ok ? "Quarantine Deleted" : "Delete Failed", res.Message, res.Ok ? ActivitySeverity.Info : ActivitySeverity.Error);
    }

    private void OnAcknowledgeWarningClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not SecurityWarningView w)
            return;

        using var store = new ValidationHistoryStore(_paths);
        store.AcknowledgeWarning(w.Record.Id);
        RefreshMediaValidationAndSecurityUi();
    }

    private void OnAcknowledgeAllWarningsClick(object sender, RoutedEventArgs e)
    {
        using var store = new ValidationHistoryStore(_paths);
        store.ClearAllWarnings();
        RefreshMediaValidationAndSecurityUi();
        ShowToast("Warnings Acknowledged", "Active security warnings cleared.", ActivitySeverity.Info);
    }

    private async Task RefreshApplicationStorageUiAsync()
    {
        var asm = Assembly.GetExecutingAssembly();
        var ver = asm.GetName().Version?.ToString(3) ?? "1.0.0";
        var arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        var fx = RuntimeInformation.FrameworkDescription;

        DashAppVersionText.Text = $"Version: {ver}";
        DashBuildInfoText.Text = $"Build: {fx} ({arch}) • Offline-First";
        StorageModeText.Text = _paths.IsPortable
            ? "Installation type: Portable (./data/ — zero registry writes)"
            : "Installation type: Per-user (%LOCALAPPDATA%\\ProjectWall)";
        DashStoragePathText.Text = $"Data folder: {_paths.DataRoot}";
        DashLogsPathText.Text = $"Logs folder: {_paths.LogsDir}";

        var (libBytes, cacheBytes, qBytes, logBytes, webBytes) = await Task.Run(() => (
            GetDirectorySizeBytes(_paths.LibraryDir),
            GetDirectorySizeBytes(_paths.ThumbnailsDir) + GetDirectorySizeBytes(_paths.StagingDir),
            GetDirectorySizeBytes(_paths.QuarantineDir),
            GetDirectorySizeBytes(_paths.LogsDir),
            GetDirectorySizeBytes(_paths.WebWallpapersDir)
        ));

        var totalBytes = libBytes + cacheBytes + qBytes + logBytes + webBytes;
        DashStorageUsageText.Text =
            $"Storage: {FormatBytes(totalBytes)} total (Library {FormatBytes(libBytes)} • Cache {FormatBytes(cacheBytes)} • Web {FormatBytes(webBytes)} • Logs {FormatBytes(logBytes)})";
    }

    private void OnCheckForUpdatesClick(object sender, RoutedEventArgs e)
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        var rendererPresent = FindCompanionExe("ProjectWall.Renderer", "ProjectWall.Renderer.exe") is not null;
        AppUpdateBanner.Visibility = Visibility.Visible;
        AppUpdateStatusText.Text =
            $"Running ProjectWall v{ver} (offline-first mode: automatic network update checks are disabled to guarantee zero outbound telemetry). Local companion binaries: {(rendererPresent ? "Verified" : "Renderer executable missing")}.";
        ShowToast("Offline Update Policy", $"ProjectWall v{ver} verified locally (zero network traffic).", ActivitySeverity.Info);
    }

    private async void OnClearCacheClick(object sender, RoutedEventArgs e)
    {
        var cacheBytes = GetDirectorySizeBytes(_paths.ThumbnailsDir) + GetDirectorySizeBytes(_paths.StagingDir);
        var confirmed = AppDialogs.Confirm(
            this,
            "Clear Thumbnail & Staging Cache",
            $"Clear {FormatBytes(cacheBytes)} of temporary thumbnails and staging files?\n\nYour imported wallpapers and settings will not be affected.",
            "Clear Cache");

        if (!confirmed)
            return;

        _thumbCache.Clear();
        await Task.Run(() =>
        {
            ClearFilesInDirectory(_paths.StagingDir);
            ClearFilesInDirectory(_paths.ThumbnailsDir);
        });

        RefreshLibraryList();
        await RefreshApplicationStorageUiAsync();
        RecordActivity("Cache cleared", $"Reclaimed {FormatBytes(cacheBytes)} of cache storage.", ActivitySeverity.Success, ActivityTarget.Application);
        ShowToast("Cache Cleared", $"Reclaimed {FormatBytes(cacheBytes)}.", ActivitySeverity.Success);
    }

    private async void OnExportDiagnosticReportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Sanitized Diagnostic Report",
            Filter = "Diagnostic Archive (*.zip)|*.zip",
            FileName = $"projectwall-diagnostics-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.zip"
        };
        if (dialog.ShowDialog() != true)
            return;

        DiagnosticsLoadingText.Text = "Exporting sanitized diagnostic report (excluding personal wallpaper files)...";
        DiagnosticsLoadingBar.Visibility = Visibility.Visible;

        try
        {
            var diagResp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetDiagnostics));
            var systemSummary = BuildSanitizedSystemInfo(diagResp.Ok ? diagResp.Message : diagResp.Message);

            await Task.Run(() =>
            {
                var tempBundleDir = Path.Combine(_paths.StagingDir, $"diag_{Guid.NewGuid():N}");
                Directory.CreateDirectory(tempBundleDir);
                try
                {
                    File.WriteAllText(Path.Combine(tempBundleDir, "system_summary.txt"), systemSummary);

                    var sanitizedSettings = BuildSanitizedSettingsSnapshot();
                    File.WriteAllText(
                        Path.Combine(tempBundleDir, "sanitized_settings.json"),
                        JsonSerializer.Serialize(sanitizedSettings, new JsonSerializerOptions { WriteIndented = true }));

                    using (var histStore = new ValidationHistoryStore(_paths))
                    {
                        var validationBundle = new
                        {
                            Events = histStore.GetValidationEvents(),
                            ActiveWarnings = histStore.GetWarnings(includeAcknowledged: true)
                        };
                        File.WriteAllText(
                            Path.Combine(tempBundleDir, "validation_and_warnings.json"),
                            JsonSerializer.Serialize(validationBundle, new JsonSerializerOptions { WriteIndented = true }));
                    }

                    if (Directory.Exists(_paths.LogsDir))
                    {
                        var logsOut = Path.Combine(tempBundleDir, "logs");
                        Directory.CreateDirectory(logsOut);
                        foreach (var logFile in Directory.EnumerateFiles(_paths.LogsDir, "*.log*"))
                        {
                            var safeLines = File.ReadAllLines(logFile).Select(SanitizePersonalText);
                            File.WriteAllLines(Path.Combine(logsOut, Path.GetFileName(logFile)), safeLines);
                        }
                    }

                    if (File.Exists(dialog.FileName))
                        File.Delete(dialog.FileName);
                    ZipFile.CreateFromDirectory(tempBundleDir, dialog.FileName, CompressionLevel.Optimal, includeBaseDirectory: false);
                }
                finally
                {
                    try { Directory.Delete(tempBundleDir, recursive: true); } catch { }
                }
            });

            RecordActivity("Diagnostic report exported", Path.GetFileName(dialog.FileName), ActivitySeverity.Success, ActivityTarget.Application);
            ShowToast("Diagnostic Report Exported", "Logs and configuration packaged without personal wallpaper files.", ActivitySeverity.Success);
        }
        catch (Exception ex)
        {
            ShowToast("Export Failed", ex.Message, ActivitySeverity.Error);
        }
        finally
        {
            DiagnosticsLoadingBar.Visibility = Visibility.Collapsed;
            DiagnosticsLoadingText.Text = "Refreshing renderer & security diagnostics...";
        }
    }

    private async void OnCopySystemInfoClick(object sender, RoutedEventArgs e)
    {
        var diagResp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.GetDiagnostics));
        var summary = BuildSanitizedSystemInfo(diagResp.Ok ? diagResp.Message : diagResp.Message);
        Clipboard.SetText(summary);
        ShowToast("System Info Copied", "Sanitized build and system summary copied to clipboard.", ActivitySeverity.Success);
    }

    private void OnUpdateTaskbarShortcutClick(object sender, RoutedEventArgs e)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            ShowToast("Shortcut Failed", "Unable to locate the running ProjectWall executable.", ActivitySeverity.Warning);
            return;
        }

        // Prefer the fixed dist\latest\ProjectWall.UI.exe path when present so pins survive rebuilds.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var latestCandidate = Path.Combine(dir.FullName, "dist", "latest", "ProjectWall.UI.exe");
            if (File.Exists(latestCandidate))
            {
                exePath = latestCandidate;
                break;
            }
        }

        try
        {
            var updatedCount = 0;
            var startPrograms = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            if (!string.IsNullOrWhiteSpace(startPrograms) && Directory.Exists(startPrograms))
            {
                WriteShortcut(Path.Combine(startPrograms, "ProjectWall.lnk"), exePath);
                updatedCount++;
            }

            var desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrWhiteSpace(desktopDir) && Directory.Exists(desktopDir))
            {
                WriteShortcut(Path.Combine(desktopDir, "ProjectWall.lnk"), exePath);
                updatedCount++;
            }

            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var taskbarDir = Path.Combine(appData, "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar");
            var hasTaskbarPin = false;
            if (Directory.Exists(taskbarDir))
            {
                foreach (var lnk in Directory.EnumerateFiles(taskbarDir, "*ProjectWall*.lnk"))
                {
                    WriteShortcut(lnk, exePath);
                    updatedCount++;
                    hasTaskbarPin = true;
                }
            }

            var msg = hasTaskbarPin
                ? $"Updated Desktop, Start Menu, and Taskbar shortcuts ({updatedCount}) to latest build."
                : "Updated Desktop and Start Menu shortcuts to latest build.";
            ShowToast("Shortcuts Updated", msg, ActivitySeverity.Success);
            RecordActivity("Shortcuts updated", Path.GetFileName(exePath), ActivitySeverity.Success, ActivityTarget.Application);
        }
        catch (Exception ex)
        {
            ShowToast("Shortcut Update Failed", ex.Message, ActivitySeverity.Error);
        }
    }

    private static void WriteShortcut(string lnkPath, string targetExePath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("Windows Script Host is unavailable.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic shortcut = shell.CreateShortcut(lnkPath);
            shortcut.TargetPath = targetExePath;
            shortcut.WorkingDirectory = Path.GetDirectoryName(targetExePath) ?? string.Empty;
            shortcut.IconLocation = $"{targetExePath},0";
            shortcut.Description = "ProjectWall Live Wallpaper Engine";
            shortcut.Save();
            if (Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
        }
        finally
        {
            if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
    }

    private string BuildSanitizedSystemInfo(string rendererStatusOrJson)
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        var sb = new StringBuilder();
        sb.AppendLine($"App: ProjectWall v{ver}");
        sb.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.ProcessArchitecture})");
        sb.AppendLine($"OS: {Environment.OSVersion.VersionString}");
        sb.AppendLine($"InstallMode: {(_paths.IsPortable ? "Portable" : "PerUser")}");
        sb.AppendLine($"Monitors: {GetMonitorRects().Count}");
        sb.AppendLine($"MonitorMode: {_settings.MonitorMode}");
        sb.AppendLine($"TurboMode: {_settings.TurboMode}");
        sb.AppendLine($"FpsCap: {_settings.FpsCap}");
        sb.AppendLine($"RamLimitMb: {_settings.WatchdogRamLimitMb}");
        sb.AppendLine($"LibraryItems: {_libraryStore.Entries.Count}");
        sb.AppendLine($"WatchedFoldersCount: {_settings.WatchedFolderConfigs.Count}");
        sb.AppendLine($"RendererDiagnostics: {SanitizePersonalText(rendererStatusOrJson)}");
        return sb.ToString();
    }

    private object BuildSanitizedSettingsSnapshot() => new
    {
        _settings.FpsCap,
        _settings.WatchdogRamLimitMb,
        _settings.CpuPausePercent,
        _settings.CpuResumePercent,
        _settings.GpuPausePercent,
        _settings.GpuResumePercent,
        _settings.PauseOnBattery,
        _settings.AutoResumeFromBattery,
        _settings.StartWithWindows,
        _settings.DesktopPhysicsEnabled,
        _settings.ShowDesktopIcons,
        _settings.MonitorMode,
        _settings.FitMode,
        _settings.TurboMode,
        _settings.PlaylistEnabled,
        _settings.PlaylistIntervalMinutes,
        _settings.PlaylistShuffle,
        _settings.CloseToTrayOnExit,
        _settings.AllowUnscannedImports,
        WatchedFoldersCount = _settings.WatchedFolderConfigs.Count,
        CustomCollectionsCount = _settings.CustomCollections.Count,
        ActiveWallpaperKind = _settings.ActiveWallpaperKind.ToString(),
        ActivePresetId = _settings.ActiveInteractivePresetId ?? _settings.ActiveWebWallpaperId
    };

    private static string SanitizePersonalText(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        var result = input;
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
            result = result.Replace(userProfile, "[USER_PROFILE]", StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(Environment.UserName))
            result = result.Replace(Environment.UserName, "[USER]", StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(Environment.MachineName))
            result = result.Replace(Environment.MachineName, "[HOST]", StringComparison.OrdinalIgnoreCase);

        return result;
    }

    // Settings UI binding, conflict checks, unsaved tracking & visual monitor arrangement
    private void BindSettingsToUi()
    {
        _suppressSettingsDirtyTracking = true;
        try
        {
            FpsCapBox.Text = _settings.FpsCap.ToString();
            FpsCapSlider.Value = Math.Clamp(_settings.FpsCap, 5, 120);
            RamLimitBox.Text = _settings.WatchdogRamLimitMb.ToString();

            CpuPauseSlider.Value = Math.Clamp(_settings.CpuPausePercent, 20, 99);
            CpuResumeSlider.Value = Math.Clamp(_settings.CpuResumePercent, 10, 95);
            GpuPauseSlider.Value = Math.Clamp(_settings.GpuPausePercent, 20, 99);
            GpuResumeSlider.Value = Math.Clamp(_settings.GpuResumePercent, 10, 95);
            UpdateThresholdLabels();

            PhysicsEnabledBox.IsChecked = _settings.DesktopPhysicsEnabled;
            ShowDesktopIconsBox.IsChecked = _settings.ShowDesktopIcons;
            DesktopIconsToggleBtn.Content = _settings.ShowDesktopIcons ? "Hide Icons" : "Show Icons";
            PauseOnBatteryBox.IsChecked = _settings.PauseOnBattery;
            AutoResumeBatteryBox.IsChecked = _settings.AutoResumeFromBattery;
            StartWithWindowsBox.IsChecked = _settings.StartWithWindows;
            CloseToTrayBox.IsChecked = _settings.CloseToTrayOnExit;
            AllowUnscannedImportsBox.IsChecked = _settings.AllowUnscannedImports;
            MonitorModeCombo.SelectedItem = _settings.MonitorMode;
            PlaylistEnabledBox.IsChecked = _settings.PlaylistEnabled;
            PlaylistShuffleBox.IsChecked = _settings.PlaylistShuffle;
            PlaylistIntervalBox.Text = _settings.PlaylistIntervalMinutes.ToString();

            _suppressDisplaySync = true;
            DisplayLayoutModeCombo.SelectedIndex = _settings.MonitorMode switch
            {
                MultiMonitorMode.PerDisplay => 0,
                MultiMonitorMode.Span => 1,
                MultiMonitorMode.Clone => 2,
                _ => 3
            };
            _suppressDisplaySync = false;

            CustomCollectionsList.ItemsSource = _settings.CustomCollections.ToList();
            RefreshSettingsMonitorPreview();
            EvaluateSettingsConflictsAndDirtyState(forceClean: true);
        }
        finally
        {
            _suppressSettingsDirtyTracking = false;
        }
    }

    private void UpdateThresholdLabels()
    {
        CpuPauseValueText.Text = $"{CpuPauseSlider.Value:0}%";
        CpuResumeValueText.Text = $"{CpuResumeSlider.Value:0}%";
        GpuPauseValueText.Text = $"{GpuPauseSlider.Value:0}%";
        GpuResumeValueText.Text = $"{GpuResumeSlider.Value:0}%";
    }

    private void OnAdvancedSettingsToggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        var vis = ShowAdvancedSettingsToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AdvancedPerformancePanel.Visibility = vis;
        AdvancedPhysicsExplanation.Visibility = vis;
        AdvancedSecuritySettingsPanel.Visibility = vis;
    }

    private void OnPerfSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _suppressSettingsDirtyTracking)
            return;

        _suppressSettingsDirtyTracking = true;
        try
        {
            if (ReferenceEquals(sender, FpsCapSlider))
                FpsCapBox.Text = ((int)Math.Round(FpsCapSlider.Value)).ToString();
            UpdateThresholdLabels();
        }
        finally
        {
            _suppressSettingsDirtyTracking = false;
        }

        EvaluateSettingsConflictsAndDirtyState();
    }

    private void OnSettingsInputChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || _suppressSettingsDirtyTracking)
            return;

        if (ReferenceEquals(sender, FpsCapBox) && int.TryParse(FpsCapBox.Text, out var parsedFps))
        {
            _suppressSettingsDirtyTracking = true;
            FpsCapSlider.Value = Math.Clamp(parsedFps, 5, 120);
            _suppressSettingsDirtyTracking = false;
        }

        EvaluateSettingsConflictsAndDirtyState();
    }

    private void OnSettingsCheckChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _suppressSettingsDirtyTracking)
            return;

        EvaluateSettingsConflictsAndDirtyState();
    }

    private void OnMonitorModeSettingsChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _suppressSettingsDirtyTracking)
            return;

        RefreshSettingsMonitorPreview();
        EvaluateSettingsConflictsAndDirtyState();
    }

    private void RefreshSettingsMonitorPreview()
    {
        var screens = GetMonitorRects();
        var mode = MonitorModeCombo.SelectedItem is MultiMonitorMode m ? m : _settings.MonitorMode;
        var selectedBg = (Brush)FindResource("SelectedBgBrush");
        var surfaceBg = (Brush)FindResource("CardBrush");
        var goldBrush = (Brush)FindResource("GoldBrush");
        var borderBrush = (Brush)FindResource("BorderBrush");

        var previews = new List<VisualMonitorPreview>();
        for (var i = 0; i < screens.Count; i++)
        {
            var (w, h) = screens[i];
            var active = mode != MultiMonitorMode.PrimaryOnly || i == 0;
            var pw = Math.Clamp(Math.Round(96.0 * w / Math.Max(1.0, h) * 0.56), 74, 130);
            previews.Add(new VisualMonitorPreview(
                i,
                mode == MultiMonitorMode.Span ? $"Span {i + 1}" : $"Display {i + 1}",
                $"{w}×{h}",
                pw,
                54,
                active ? selectedBg : surfaceBg,
                active ? goldBrush : borderBrush,
                $"Display {i + 1} ({w}×{h}) — click to configure in Displays"));
        }

        SettingsVisualMonitorsList.ItemsSource = previews;
        SettingsMonitorArrangementCaption.Text = mode switch
        {
            MultiMonitorMode.PerDisplay => "Independent wallpapers & slideshows per monitor (click a monitor to configure).",
            MultiMonitorMode.Span => "Single wallpaper stretched continuously across all displays.",
            MultiMonitorMode.Clone => "Single shared decoder cloned across displays for minimal memory.",
            _ => "Only Display 1 renders live content; secondary displays stay idle."
        };
    }

    private void OnSettingsMonitorPreviewClick(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is VisualMonitorPreview preview)
        {
            _selectedMonitorSlot = preview.MonitorIndex;
            NavDisplays.IsChecked = true;
            RefreshDisplaysView();
        }
    }

    private void EvaluateSettingsConflictsAndDirtyState(bool forceClean = false)
    {
        var conflicts = new List<string>();

        if (CpuResumeSlider.Value > CpuPauseSlider.Value - 5)
            conflicts.Add("CPU auto-resume threshold should be at least 5% below CPU auto-pause threshold.");
        if (GpuResumeSlider.Value > GpuPauseSlider.Value - 5)
            conflicts.Add("GPU auto-resume threshold should be at least 5% below GPU auto-pause threshold.");
        if (PauseOnBatteryBox.IsChecked == false && AutoResumeBatteryBox.IsChecked == true)
            conflicts.Add("Automatic resume on AC power has no effect while 'Pause on battery' is disabled.");
        if (_paths.IsPortable && StartWithWindowsBox.IsChecked == true)
            conflicts.Add("Portable mode avoids Windows Registry writes, so 'Start with Windows' is ignored.");
        if (AllowUnscannedImportsBox.IsChecked == true)
            conflicts.Add("Allowing unscanned imports bypasses antivirus verification when Defender is unavailable.");
        if (_settings.TurboMode && FpsCapSlider.Value > 24)
            conflicts.Add("Turbo Mode caps live playback at 24 FPS even when FPS cap is set higher.");

        if (conflicts.Count > 0)
        {
            SettingsConflictText.Text = string.Join(" ", conflicts);
            SettingsConflictBanner.Visibility = Visibility.Visible;
        }
        else
        {
            SettingsConflictBanner.Visibility = Visibility.Collapsed;
        }

        if (forceClean)
        {
            UnsavedChangesBadge.Visibility = Visibility.Collapsed;
            return;
        }

        var isDirty =
            !string.Equals(FpsCapBox.Text, _settings.FpsCap.ToString(), StringComparison.Ordinal) ||
            !string.Equals(RamLimitBox.Text, _settings.WatchdogRamLimitMb.ToString(), StringComparison.Ordinal) ||
            Math.Abs(CpuPauseSlider.Value - _settings.CpuPausePercent) >= 0.5 ||
            Math.Abs(CpuResumeSlider.Value - _settings.CpuResumePercent) >= 0.5 ||
            Math.Abs(GpuPauseSlider.Value - _settings.GpuPausePercent) >= 0.5 ||
            Math.Abs(GpuResumeSlider.Value - _settings.GpuResumePercent) >= 0.5 ||
            (PhysicsEnabledBox.IsChecked == true) != _settings.DesktopPhysicsEnabled ||
            (ShowDesktopIconsBox.IsChecked == true) != _settings.ShowDesktopIcons ||
            (PauseOnBatteryBox.IsChecked == true) != _settings.PauseOnBattery ||
            (AutoResumeBatteryBox.IsChecked == true) != _settings.AutoResumeFromBattery ||
            (StartWithWindowsBox.IsChecked == true) != _settings.StartWithWindows ||
            (CloseToTrayBox.IsChecked == true) != _settings.CloseToTrayOnExit ||
            (AllowUnscannedImportsBox.IsChecked == true) != _settings.AllowUnscannedImports ||
            (MonitorModeCombo.SelectedItem is MultiMonitorMode mm && mm != _settings.MonitorMode);

        UnsavedChangesBadge.Visibility = isDirty ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        var confirmed = AppDialogs.Confirm(
            this,
            "Reset Settings to Defaults",
            "Restore default performance, power management, desktop behavior, and security settings?\n\nYour library, collections, and watched folders will remain intact.",
            "Reset Defaults",
            isDanger: true);

        if (!confirmed)
            return;

        var activeWallpaper = _settings.ActiveWallpaperPath;
        var watched = _settings.WatchedFolders;
        var watchedConfigs = _settings.WatchedFolderConfigs;
        var meta = _settings.ItemMetadata;
        var collections = _settings.CustomCollections;
        _settings = new AppSettings
        {
            ActiveWallpaperPath = activeWallpaper,
            WatchedFolders = watched,
            WatchedFolderConfigs = watchedConfigs,
            ItemMetadata = meta,
            CustomCollections = collections
        };
        _settings.Save(_paths);
        BindSettingsToUi();

        var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
        RecordActivity("Settings reset to defaults", resp.Ok ? "Applied to renderer." : "Saved locally.", ActivitySeverity.Info, ActivityTarget.Settings);
        ShowToast("Defaults Restored", "Default settings restored and saved.", ActivitySeverity.Info);
    }

    private async void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(FpsCapBox.Text, out var fps) ||
            !int.TryParse(RamLimitBox.Text, out var ram) ||
            !int.TryParse(PlaylistIntervalBox.Text, out var interval))
        {
            ShowToast("Invalid Settings", "FPS cap, RAM limit, and interval must be valid whole numbers.", ActivitySeverity.Warning);
            return;
        }

        _settings.FpsCap = Math.Clamp(fps, 5, 120);
        _settings.WatchdogRamLimitMb = Math.Clamp(ram, 100, 4096);
        _settings.CpuPausePercent = Math.Clamp(CpuPauseSlider.Value, 20, 99);
        _settings.CpuResumePercent = Math.Clamp(CpuResumeSlider.Value, 10, _settings.CpuPausePercent - 5);
        _settings.GpuPausePercent = Math.Clamp(GpuPauseSlider.Value, 20, 99);
        _settings.GpuResumePercent = Math.Clamp(GpuResumeSlider.Value, 10, _settings.GpuPausePercent - 5);
        _settings.PlaylistIntervalMinutes = Math.Clamp(interval, 1, 1440);

        _settings.DesktopPhysicsEnabled = PhysicsEnabledBox.IsChecked == true;
        _settings.ShowDesktopIcons = ShowDesktopIconsBox.IsChecked == true;
        _settings.PauseOnBattery = PauseOnBatteryBox.IsChecked == true;
        _settings.AutoResumeFromBattery = AutoResumeBatteryBox.IsChecked == true;
        _settings.StartWithWindows = StartWithWindowsBox.IsChecked == true;
        _settings.CloseToTrayOnExit = CloseToTrayBox.IsChecked == true;
        _settings.AllowUnscannedImports = AllowUnscannedImportsBox.IsChecked == true;
        _settings.HasAskedClosePreference = true;
        _settings.PlaylistEnabled = PlaylistEnabledBox.IsChecked == true;
        _settings.PlaylistShuffle = PlaylistShuffleBox.IsChecked == true;
        if (MonitorModeCombo.SelectedItem is MultiMonitorMode mode)
            _settings.MonitorMode = mode;

        SaveSettingsBtn.IsEnabled = false;
        SavePlaylistBtn.IsEnabled = false;
        try
        {
            _settings.Save(_paths);
            BindSettingsToUi();
            var resp = await IpcProtocol.SendAsync(new IpcRequest(IpcCommandType.ReloadSettings));
            if (resp.Ok)
            {
                RecordActivity("Settings saved", "Applied to active renderer.", ActivitySeverity.Success, ActivityTarget.Settings);
                ShowToast("Settings Saved", "Configuration saved and applied to renderer.", ActivitySeverity.Success);
            }
            else
            {
                RecordActivity("Settings saved locally", resp.Message, ActivitySeverity.Warning, ActivityTarget.Renderer);
                ShowToast("Settings Saved", "Saved locally (renderer currently offline).", ActivitySeverity.Info);
            }
        }
        finally
        {
            SaveSettingsBtn.IsEnabled = true;
            SavePlaylistBtn.IsEnabled = true;
        }
    }

    private static long GetDirectorySizeBytes(string dir)
    {
        if (!Directory.Exists(dir))
            return 0;

        long total = 0;
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(f).Length; } catch { }
            }
        }
        catch
        {
        }
        return total;
    }

    private static void ClearFilesInDirectory(string dir)
    {
        if (!Directory.Exists(dir))
            return;

        foreach (var file in Directory.EnumerateFiles(dir))
        {
            try { File.Delete(file); } catch { }
        }
        foreach (var sub in Directory.EnumerateDirectories(dir))
        {
            try { Directory.Delete(sub, recursive: true); } catch { }
        }
    }

    private static string FormatUptime(long totalSeconds)
    {
        if (totalSeconds < 60) return $"{totalSeconds}s";
        var ts = TimeSpan.FromSeconds(totalSeconds);
        if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours}h {ts.Minutes}m";
        return $"{ts.Minutes}m {ts.Seconds}s";
    }
}
