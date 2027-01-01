using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;

namespace ProjectWall.UI;

public partial class MainWindow
{
    private const int WmMouseHWheel = 0x020E;
    private const int WmAppCommand = 0x0319;
    private const int AppCommandBrowserBackward = 1;
    private const int AppCommandBrowserForward = 2;
    private const int MaxNavHistoryEntries = 48;

    private sealed record NavState(int TabIndex, string? Folder, string? TagOrCollection, string? DetailCardId);

    private readonly List<NavState> _navBackStack = [];
    private readonly List<NavState> _navForwardStack = [];
    private HwndSource? _hwndSource;
    private int _lastTabIndex;
    private bool _isRestoringNav;
    private int _hSwipeAccum;
    private long _lastHSwipeTickMs;
    private long _lastNavGestureMs;
    private long _lastMouseBackNavMs;
    private bool _manipulationNavHandled;

    private void AttachWindowNavigationHook(IntPtr hwnd)
    {
        if (_hwndSource is not null || hwnd == IntPtr.Zero)
            return;

        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WindowNavigationWndProc);
    }

    private void DetachWindowNavigationHook()
    {
        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WindowNavigationWndProc);
            _hwndSource = null;
        }
    }

    private int GetActiveTabIndex() =>
        NavDisplays.IsChecked == true ? 1 :
        NavCollections.IsChecked == true ? 2 :
        NavSettings.IsChecked == true ? 3 : 0;

    private NavState CaptureNavState(int? tabOverride = null) => new(
        TabIndex: tabOverride ?? GetActiveTabIndex(),
        Folder: _currentFolder,
        TagOrCollection: _activeTagOrCollection,
        DetailCardId: DetailView.Visibility == Visibility.Visible ? _detailCard?.Id : null);

    private void RecordNavigationPoint(int? tabOverride = null)
    {
        if (_isRestoringNav || !IsLoaded)
            return;

        var state = CaptureNavState(tabOverride);
        if (_navBackStack.Count > 0 && _navBackStack[^1] == state)
            return;

        _navBackStack.Add(state);
        if (_navBackStack.Count > MaxNavHistoryEntries)
            _navBackStack.RemoveAt(0);
        _navForwardStack.Clear();
    }

    private bool NavigateBack()
    {
        if (_navBackStack.Count > 0)
        {
            var current = CaptureNavState();
            var target = _navBackStack[^1];
            _navBackStack.RemoveAt(_navBackStack.Count - 1);
            if (current != target)
            {
                _navForwardStack.Add(current);
                if (_navForwardStack.Count > MaxNavHistoryEntries)
                    _navForwardStack.RemoveAt(0);
                RestoreNavState(target);
                return true;
            }
        }

        if (DetailView.Visibility == Visibility.Visible)
        {
            var current = CaptureNavState();
            _navForwardStack.Add(current);
            CloseDetailView();
            return true;
        }

        if (_currentFolder is not null)
        {
            var current = CaptureNavState();
            _navForwardStack.Add(current);
            _currentFolder = null;
            _selectedIds.Clear();
            RefreshLibraryList();
            return true;
        }

        return false;
    }

    private bool NavigateForward()
    {
        while (_navForwardStack.Count > 0)
        {
            var target = _navForwardStack[^1];
            _navForwardStack.RemoveAt(_navForwardStack.Count - 1);
            var current = CaptureNavState();
            if (target == current)
                continue;

            _navBackStack.Add(current);
            if (_navBackStack.Count > MaxNavHistoryEntries)
                _navBackStack.RemoveAt(0);
            RestoreNavState(target);
            return true;
        }

        return false;
    }

    private void NavigateDetailBackToLibrary()
    {
        if (DetailView.Visibility == Visibility.Visible)
        {
            _navForwardStack.Add(CaptureNavState());
            if (_navForwardStack.Count > MaxNavHistoryEntries)
                _navForwardStack.RemoveAt(0);

            // Pop redundant detail entries at the top of back stack so Back from library won't re-enter detail.
            while (_navBackStack.Count > 0 && _navBackStack[^1].DetailCardId is not null)
                _navBackStack.RemoveAt(_navBackStack.Count - 1);
            if (_navBackStack.Count > 0 && _navBackStack[^1] == CaptureNavState() with { DetailCardId = null })
                _navBackStack.RemoveAt(_navBackStack.Count - 1);
        }

        CloseDetailView();
    }

    private void RestoreNavState(NavState target)
    {
        _isRestoringNav = true;
        try
        {
            switch (target.TabIndex)
            {
                case 1: NavDisplays.IsChecked = true; break;
                case 2: NavCollections.IsChecked = true; break;
                case 3: NavSettings.IsChecked = true; break;
                default: NavLibrary.IsChecked = true; break;
            }
            _lastTabIndex = target.TabIndex;

            var libraryChanged = !string.Equals(_currentFolder, target.Folder, StringComparison.OrdinalIgnoreCase) ||
                                 !string.Equals(_activeTagOrCollection, target.TagOrCollection, StringComparison.OrdinalIgnoreCase);

            _currentFolder = target.Folder;
            _activeTagOrCollection = target.TagOrCollection;
            if (libraryChanged || _visibleCards.Count == 0)
            {
                UpdateModeButtons();
                BuildSmartTagsStrip();
                RefreshLibraryList();
            }

            if (!string.IsNullOrWhiteSpace(target.DetailCardId))
            {
                var card = _visibleCards.FirstOrDefault(c => string.Equals(c.Id, target.DetailCardId, StringComparison.OrdinalIgnoreCase));
                if (card is not null)
                    ShowDetailView(card);
                else
                    CloseDetailView();
            }
            else if (DetailView.Visibility == Visibility.Visible)
            {
                CloseDetailView();
            }
        }
        finally
        {
            _isRestoringNav = false;
        }
    }

    private void OnWindowPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.XButton1)
        {
            _lastMouseBackNavMs = Environment.TickCount64;
            NavigateBack();
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.XButton2)
        {
            _lastMouseBackNavMs = Environment.TickCount64;
            NavigateForward();
            e.Handled = true;
        }
    }

    private void OnWindowManipulationStarting(object sender, ManipulationStartingEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep &&
            (FindAncestor<Slider>(dep) is not null || FindAncestor<ScrollBar>(dep) is not null))
        {
            return;
        }

        _manipulationNavHandled = false;
        e.ManipulationContainer = this;
        e.Mode = ManipulationModes.TranslateX | ManipulationModes.TranslateY;
    }

    private void OnWindowManipulationDelta(object sender, ManipulationDeltaEventArgs e)
    {
        if (_manipulationNavHandled)
            return;

        var dx = e.CumulativeManipulation.Translation.X;
        var dy = e.CumulativeManipulation.Translation.Y;
        if (Math.Abs(dx) >= 90 && Math.Abs(dx) > Math.Abs(dy) * 1.8)
        {
            _manipulationNavHandled = true;
            e.Complete();
            if (dx > 0)
                NavigateBack();
            else
                NavigateForward();
        }
    }

    private void OnWindowManipulationCompleted(object sender, ManipulationCompletedEventArgs e)
    {
        if (!_manipulationNavHandled)
        {
            var dx = e.TotalManipulation.Translation.X;
            var dy = e.TotalManipulation.Translation.Y;
            if (Math.Abs(dx) >= 80 && Math.Abs(dx) > Math.Abs(dy) * 1.8)
            {
                if (dx > 0)
                    NavigateBack();
                else
                    NavigateForward();
            }
        }
        _manipulationNavHandled = false;
    }

    private IntPtr WindowNavigationWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmAppCommand)
        {
            var cmd = (int)((lParam.ToInt64() >> 16) & 0xFFF);
            if (cmd == AppCommandBrowserBackward)
            {
                if (Environment.TickCount64 - _lastMouseBackNavMs > 120)
                    NavigateBack();
                handled = true;
                return new IntPtr(1);
            }
            if (cmd == AppCommandBrowserForward)
            {
                if (Environment.TickCount64 - _lastMouseBackNavMs > 120)
                    NavigateForward();
                handled = true;
                return new IntPtr(1);
            }
        }
        else if (msg == WmMouseHWheel)
        {
            var now = Environment.TickCount64;
            if (now - _lastNavGestureMs < 450)
                return IntPtr.Zero;

            if (Mouse.DirectlyOver is DependencyObject over &&
                (FindAncestor<Slider>(over) is not null || HasActiveHorizontalScrollViewer(over)))
            {
                return IntPtr.Zero;
            }

            var delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
            if (now - _lastHSwipeTickMs > 280)
                _hSwipeAccum = 0;

            _lastHSwipeTickMs = now;
            _hSwipeAccum += delta;

            if (Math.Abs(_hSwipeAccum) >= 220)
            {
                var dir = _hSwipeAccum;
                _hSwipeAccum = 0;
                _lastNavGestureMs = now;
                if (dir < 0)
                    NavigateBack();
                else
                    NavigateForward();
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    private static bool HasActiveHorizontalScrollViewer(DependencyObject current)
    {
        var sv = FindAncestor<ScrollViewer>(current);
        return sv is not null && sv.ScrollableWidth > 1;
    }
}
