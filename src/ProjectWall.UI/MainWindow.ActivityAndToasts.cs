using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ProjectWall.UI;

public partial class MainWindow
{
    internal enum ActivitySeverity
    {
        Success,
        Info,
        Warning,
        Error
    }

    internal enum ActivityTarget
    {
        None,
        Renderer,
        Validation,
        Quarantine,
        Security,
        Collections,
        Settings,
        Application
    }

    internal sealed record ActivityEventItem(
        string Id,
        string Title,
        string Detail,
        ActivitySeverity Severity,
        ActivityTarget Target,
        DateTimeOffset Timestamp,
        ImageSource Icon)
    {
        public string TimestampText => Timestamp.ToLocalTime().ToString("HH:mm:ss");
    }

    internal sealed record ToastNotificationItem(
        string Id,
        string Title,
        string Message,
        Brush AccentBrush,
        ImageSource Icon);

    private readonly ObservableCollection<ActivityEventItem> _activityEvents = [];
    private readonly ObservableCollection<ToastNotificationItem> _toasts = [];
    private ActivityEventItem? _latestActivityEvent;

    private void InitializeActivityAndToasts()
    {
        ActivityEventsList.ItemsSource = _activityEvents;
        ToastNotificationsList.ItemsSource = _toasts;
        RecordActivity("Application ready", "All offline subsystems operational.", ActivitySeverity.Success, ActivityTarget.Renderer);
    }

    private void RecordStatusMessage(string message, ActivityTarget defaultTarget = ActivityTarget.None)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (message.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("offline", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("blocked", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("invalid", StringComparison.OrdinalIgnoreCase))
        {
            var isRenderer = message.Contains("renderer", StringComparison.OrdinalIgnoreCase) ||
                             message.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                             message.Contains("offline", StringComparison.OrdinalIgnoreCase);
            var target = defaultTarget != ActivityTarget.None
                ? defaultTarget
                : (isRenderer ? ActivityTarget.Renderer : ActivityTarget.Validation);
            var title = message.Contains("timed out", StringComparison.OrdinalIgnoreCase)
                ? "Renderer timeout detected"
                : message.Contains("failed", StringComparison.OrdinalIgnoreCase)
                    ? "Operation reported an issue"
                    : "Attention required";
            var detail = message.Contains("timed out", StringComparison.OrdinalIgnoreCase)
                ? "View diagnostics for details"
                : message;
            RecordActivity(title, detail, ActivitySeverity.Warning, target);
            return;
        }

        RecordActivity(message, "Completed", ActivitySeverity.Success, defaultTarget);
    }

    private void RecordActivity(string title, string detail, ActivitySeverity severity, ActivityTarget target)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => RecordActivity(title, detail, severity, target));
            return;
        }

        var iconKey = severity switch
        {
            ActivitySeverity.Success => "IconCheckCircle",
            ActivitySeverity.Warning => "IconAlertTriangle",
            ActivitySeverity.Error => "IconXCircle",
            _ => "IconInfo"
        };

        var icon = (ImageSource)FindResource(iconKey);
        var item = new ActivityEventItem(
            Guid.NewGuid().ToString("N")[..8],
            title,
            detail,
            severity,
            target,
            DateTimeOffset.UtcNow,
            icon);

        _activityEvents.Insert(0, item);
        while (_activityEvents.Count > 25)
            _activityEvents.RemoveAt(_activityEvents.Count - 1);

        _latestActivityEvent = item;
        LatestActivityIcon.Source = icon;
        LatestActivityTitleText.Text = title;
        LatestActivityDetailText.Text = string.IsNullOrWhiteSpace(detail) ? string.Empty : detail;
        UpdateActivityOperationalBadge();
    }

    private void UpdateActivityOperationalBadge()
    {
        var hasError = _activityEvents.Take(5).Any(e => e.Severity == ActivitySeverity.Error);
        var hasWarning = _activityEvents.Take(5).Any(e => e.Severity == ActivitySeverity.Warning);

        var (text, fgKey, bgHex, borderHex) = hasError
            ? ("Action Needed", "ErrorBrush", "#351621", "#7F1D1D")
            : hasWarning
                ? ("Attention", "WarningBrush", "#272212", "#5C4C16")
                : ("Operational", "SuccessBrush", "#12261E", "#1F4D37");

        var fg = (Brush)FindResource(fgKey);
        var bg = (Brush)new BrushConverter().ConvertFromString(bgHex)!;
        var bd = (Brush)new BrushConverter().ConvertFromString(borderHex)!;

        ActivityBarStatusText.Text = text;
        ActivityBarStatusText.Foreground = fg;
        ActivityBarStatusBadge.Background = bg;
        ActivityBarStatusBadge.BorderBrush = bd;

        ActivityDrawerOperationalText.Text = text;
        ActivityDrawerOperationalText.Foreground = fg;
        ActivityDrawerOperationalBadge.Background = bg;
        ActivityDrawerOperationalBadge.BorderBrush = bd;

        ActivityToggleBtn.Content = _activityEvents.Count > 0
            ? $"Activity ({_activityEvents.Count})"
            : "Activity";
    }

    private void ShowToast(string title, string message, ActivitySeverity severity = ActivitySeverity.Info)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => ShowToast(title, message, severity));
            return;
        }

        var (brushKey, iconKey) = severity switch
        {
            ActivitySeverity.Success => ("SuccessBrush", "IconCheckCircle"),
            ActivitySeverity.Warning => ("WarningBrush", "IconAlertTriangle"),
            ActivitySeverity.Error => ("ErrorBrush", "IconXCircle"),
            _ => ("InfoBrush", "IconInfo")
        };

        var toast = new ToastNotificationItem(
            Guid.NewGuid().ToString("N")[..8],
            title,
            message,
            (Brush)FindResource(brushKey),
            (ImageSource)FindResource(iconKey));

        _toasts.Insert(0, toast);
        while (_toasts.Count > 3)
            _toasts.RemoveAt(_toasts.Count - 1);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.8) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _toasts.Remove(toast);
        };
        timer.Start();
    }

    private void OnDismissToastClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is ToastNotificationItem toast)
            _toasts.Remove(toast);
    }

    private void OnToggleActivityDrawerClick(object sender, RoutedEventArgs e)
    {
        ActivityDrawerPanel.Visibility = ActivityDrawerPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OnClearActivityEventsClick(object sender, RoutedEventArgs e)
    {
        _activityEvents.Clear();
        _latestActivityEvent = null;
        LatestActivityIcon.Source = (ImageSource)FindResource("IconCheckCircle");
        LatestActivityTitleText.Text = "Application ready";
        LatestActivityDetailText.Text = "No recent events.";
        UpdateActivityOperationalBadge();
        ActivityDrawerPanel.Visibility = Visibility.Collapsed;
    }

    private void OnLatestActivityClick(object sender, MouseButtonEventArgs e)
    {
        if (_latestActivityEvent is not null && _latestActivityEvent.Target != ActivityTarget.None)
            NavigateToActivityTarget(_latestActivityEvent.Target);
        else
            OnToggleActivityDrawerClick(sender, new RoutedEventArgs());
    }

    private void OnActivityEventClick(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ActivityEventItem item)
        {
            ActivityDrawerPanel.Visibility = Visibility.Collapsed;
            NavigateToActivityTarget(item.Target);
        }
    }

    private void NavigateToActivityTarget(ActivityTarget target)
    {
        switch (target)
        {
            case ActivityTarget.Collections:
                NavCollections.IsChecked = true;
                break;
            case ActivityTarget.Renderer:
            case ActivityTarget.Validation:
            case ActivityTarget.Quarantine:
            case ActivityTarget.Security:
            case ActivityTarget.Application:
            case ActivityTarget.Settings:
                NavSettings.IsChecked = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => ScrollToDiagnosticsSection(target.ToString()));
                break;
        }
    }

    private void ScrollToDiagnosticsSection(string sectionTag)
    {
        FrameworkElement? targetEl = sectionTag switch
        {
            "Renderer" => RendererSectionCard,
            "Validation" => ValidationSectionCard,
            "Quarantine" => QuarantineViewerCard,
            "Security" => SecuritySectionCard,
            "Application" => ApplicationSectionCard,
            "Settings" => SettingsSectionCard,
            _ => null
        };

        targetEl?.BringIntoView();
    }
}
