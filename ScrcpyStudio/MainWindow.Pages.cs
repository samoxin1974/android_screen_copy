using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScrcpyStudio.Services;

namespace ScrcpyStudio;

public partial class MainWindow
{
    private void InitializeShortcuts()
    {
        ShortcutsPanel.Children.Clear();

        AddShortcutGroup("Everyday use", "\uE80F", new (string Action, string[] Keys)[]
        {
            ("Show / hide fullscreen", new[] { "MOD+F", "F11" }),
            ("Go back", new[] { "Right-click", "MOD+B" }),
            ("Go home", new[] { "Middle-click", "MOD+H" }),
            ("Recent apps", new[] { "MOD+S", "4th mouse click" }),
            ("Power button (screen on / off)", new[] { "MOD+P" }),
            ("Expand notifications", new[] { "MOD+N" }),
            ("Close the phone window", new[] { "MOD+Q" })
        });

        AddShortcutGroup("Screen & window", "\uE7F4", new (string Action, string[] Keys)[]
        {
            ("Rotate display left / right", new[] { "MOD+\u2190", "MOD+\u2192" }),
            ("Rotate the phone screen", new[] { "MOD+R" }),
            ("Turn phone screen off (keep mirroring)", new[] { "MOD+O" }),
            ("Turn phone screen on", new[] { "MOD+Shift+O" }),
            ("Volume up / down", new[] { "MOD+\u2191", "MOD+\u2193" }),
            ("Pause / unpause the picture", new[] { "MOD+Z", "MOD+Shift+Z" }),
            ("Resize window to 1:1", new[] { "MOD+G" }),
            ("Remove black borders", new[] { "MOD+W", "Double-click borders" }),
            ("Reset video capture", new[] { "MOD+Shift+R" }),
            ("Show / hide FPS counter", new[] { "MOD+I" }),
            ("Open the menu / unlock", new[] { "MOD+M" }),
            ("Collapse notification panels", new[] { "MOD+Shift+N" }),
            ("Flip display horizontally", new[] { "MOD+Shift+\u2190", "MOD+Shift+\u2192" }),
            ("Flip display vertically", new[] { "MOD+Shift+\u2191", "MOD+Shift+\u2193" })
        });

        AddShortcutGroup("Copy & paste", "\uE8C8", new (string Action, string[] Keys)[]
        {
            ("Copy", new[] { "Ctrl+C", "MOD+C" }),
            ("Cut", new[] { "Ctrl+X", "MOD+X" }),
            ("Paste", new[] { "Ctrl+V", "MOD+V" }),
            ("Paste clipboard as typed text", new[] { "MOD+Shift+V" }),
            ("Open phone keyboard settings (HID keyboard only)", new[] { "MOD+K" })
        });

        AddShortcutGroup("Mouse gestures", "\uE7C9", new (string Action, string[] Keys)[]
        {
            ("Pinch to zoom / rotate", new[] { "Ctrl+click & drag" }),
            ("Two-finger tilt vertically", new[] { "Shift+click & drag" }),
            ("Two-finger tilt horizontally", new[] { "Ctrl+Shift+click & drag" }),
            ("Install an APK on the phone", new[] { "Drag & drop APK onto window" }),
            ("Copy a file to the phone", new[] { "Drag & drop file onto window" })
        });

        AddShortcutGroup("Camera mode", "\uE722", new (string Action, string[] Keys)[]
        {
            ("Flashlight (torch) on / off", new[] { "MOD+T", "MOD+Shift+T" }),
            ("Zoom in / out", new[] { "MOD+\u2191", "MOD+\u2193" })
        });
    }

    private void AddShortcutGroup(string title, string icon, (string Action, string[] Keys)[] rows)
    {
        var card = new Border
        {
            Style = (Style)Application.Current.Resources["Card"],
            Width = 462,
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 16, 16)
        };

        var stack = new StackPanel();

        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var iconBox = new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(9),
            Background = Hex("#E7F6EF"), VerticalAlignment = VerticalAlignment.Center
        };
        iconBox.Child = new TextBlock
        {
            Text = icon, FontFamily = (FontFamily)Application.Current.Resources["IconFont"],
            FontSize = 14, Foreground = Hex("#0B7A56"), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(iconBox);
        header.Children.Add(new TextBlock
        {
            Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold,
            Foreground = Hex("#101828"), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        });
        stack.Children.Add(header);

        stack.Children.Add(new Border { Height = 1, Background = Hex("#EEF0F3"), Margin = new Thickness(0, 2, 0, 6) });

        foreach ((string action, string[] alternatives) in rows)
        {
            var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var actionText = new TextBlock
            {
                Text = action, FontSize = 12.5, Foreground = Hex("#475467"),
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            row.Children.Add(actionText);

            var keysPanel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            for (int alt = 0; alt < alternatives.Length; alt++)
            {
                if (alt > 0)
                {
                    keysPanel.Children.Add(new TextBlock
                    {
                        Text = "or", FontSize = 10.5, Foreground = Hex("#98A2B3"),
                        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 2, 0)
                    });
                }

                string[] parts = alternatives[alt].Split('+');
                for (int p = 0; p < parts.Length; p++)
                {
                    if (p > 0)
                    {
                        keysPanel.Children.Add(new TextBlock
                        {
                            Text = "+", FontSize = 11.5, Foreground = Hex("#98A2B3"),
                            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 0, 0)
                        });
                    }

                    keysPanel.Children.Add(new Border
                    {
                        Style = (Style)Application.Current.Resources["KeyChipBorder"],
                        Child = new TextBlock
                        {
                            Text = parts[p],
                            Style = (Style)Application.Current.Resources["KeyChipText"]
                        }
                    });
                }
            }

            Grid.SetColumn(keysPanel, 1);
            row.Children.Add(keysPanel);
            stack.Children.Add(row);
        }

        card.Child = stack;
        ShortcutsPanel.Children.Add(card);
    }
}
