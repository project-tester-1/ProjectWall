using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ProjectWall.UI;

internal static class AppDialogs
{
    public static bool Confirm(Window owner, string title, string message, string confirmLabel = "Confirm", bool isDanger = false)
    {
        var result = false;
        var win = CreateModalShell(owner, title, 440);

        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)Application.Current.FindResource("PrimaryTextBrush"),
            Margin = new Thickness(0, 0, 0, 10)
        });
        root.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19,
            Foreground = (Brush)Application.Current.FindResource("SecondaryTextBrush"),
            Margin = new Thickness(0, 0, 0, 18)
        });

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var cancelBtn = new Button
        {
            Content = "Cancel",
            MinWidth = 88,
            Margin = new Thickness(0, 0, 8, 0)
        };
        cancelBtn.Click += (_, _) => win.Close();

        var okBtn = new Button
        {
            Content = confirmLabel,
            MinWidth = 104,
            Style = (Style)Application.Current.FindResource(isDanger ? "DangerButtonStyle" : "PrimaryButtonStyle")
        };
        okBtn.Click += (_, _) =>
        {
            result = true;
            win.Close();
        };

        actions.Children.Add(cancelBtn);
        actions.Children.Add(okBtn);
        root.Children.Add(actions);

        win.Content = WrapInCard(root);
        win.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                win.Close();
        };
        win.ShowDialog();
        return result;
    }

    public static string? PromptText(Window owner, string title, string prompt, string initialValue, string confirmLabel = "Save")
    {
        string? result = null;
        var win = CreateModalShell(owner, title, 440);

        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)Application.Current.FindResource("PrimaryTextBrush"),
            Margin = new Thickness(0, 0, 0, 6)
        });
        root.Children.Add(new TextBlock
        {
            Text = prompt,
            FontSize = 12.5,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.FindResource("MutedTextBrush"),
            Margin = new Thickness(0, 0, 0, 12)
        });

        var inputBox = new TextBox
        {
            Text = initialValue,
            Margin = new Thickness(0, 0, 0, 16)
        };
        inputBox.SelectAll();
        root.Children.Add(inputBox);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var cancelBtn = new Button
        {
            Content = "Cancel",
            MinWidth = 84,
            Margin = new Thickness(0, 0, 8, 0)
        };
        cancelBtn.Click += (_, _) => win.Close();

        var saveBtn = new Button
        {
            Content = confirmLabel,
            MinWidth = 96,
            Style = (Style)Application.Current.FindResource("GoldButtonStyle")
        };
        saveBtn.Click += (_, _) =>
        {
            result = inputBox.Text.Trim();
            win.Close();
        };

        actions.Children.Add(cancelBtn);
        actions.Children.Add(saveBtn);
        root.Children.Add(actions);

        win.Content = WrapInCard(root);
        win.Loaded += (_, _) =>
        {
            inputBox.Focus();
            inputBox.SelectAll();
        };
        win.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                win.Close();
            else if (e.Key == Key.Enter)
            {
                result = inputBox.Text.Trim();
                win.Close();
            }
        };
        win.ShowDialog();
        return result;
    }

    public static void ShowDetails(Window owner, string title, IReadOnlyList<(string Label, string Value)> rows, string? note = null)
    {
        var win = CreateModalShell(owner, title, 540);
        var root = new StackPanel { Margin = new Thickness(20) };

        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)Application.Current.FindResource("PrimaryTextBrush"),
            Margin = new Thickness(0, 0, 0, 12)
        });

        var surface = new Border
        {
            Background = (Brush)Application.Current.FindResource("InputBrush"),
            BorderBrush = (Brush)Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var stack = new StackPanel();
        foreach (var (label, value) in rows)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11,
                Foreground = (Brush)Application.Current.FindResource("MutedTextBrush")
            });
            row.Children.Add(new TextBox
            {
                Text = value,
                IsReadOnly = true,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(0),
                MinHeight = 20,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.FindResource("PrimaryTextBrush")
            });
            stack.Children.Add(row);
        }
        surface.Child = stack;
        root.Children.Add(surface);

        if (!string.IsNullOrWhiteSpace(note))
        {
            root.Children.Add(new TextBlock
            {
                Text = note,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.FindResource("SecondaryTextBrush"),
                Margin = new Thickness(0, 0, 0, 14)
            });
        }

        var closeBtn = new Button
        {
            Content = "Close",
            MinWidth = 96,
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = (Style)Application.Current.FindResource("PrimaryButtonStyle")
        };
        closeBtn.Click += (_, _) => win.Close();
        root.Children.Add(closeBtn);

        win.Content = WrapInCard(root);
        win.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                win.Close();
        };
        win.ShowDialog();
    }

    private static Window CreateModalShell(Window owner, string title, double width) =>
        new()
        {
            Owner = owner,
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };

    private static Border WrapInCard(UIElement child) =>
        new()
        {
            Background = (Brush)Application.Current.FindResource("CardBrush"),
            BorderBrush = (Brush)Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
            Child = child
        };
}
