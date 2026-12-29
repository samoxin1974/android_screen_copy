using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ScrcpyStudio.Models;
using ScrcpyStudio.Services;

namespace ScrcpyStudio;

public partial class MainWindow
{
    private bool _advancedInitialized;
    private bool _suppressAdvancedEvents;
    private Dictionary<string, object> _advancedValues = OptionCatalog.CreateDefaults();
    private AdvancedBuildResult _advancedResult = new();
    private string _advancedSearch = "";
    private string _advancedLinkAction = "";
    private readonly Dictionary<string, TextBox> _advancedTextBoxes = new();

    private static readonly SolidColorBrush PlaceholderBrush = Hex("#98A2B3");

    // ============================================================================
    // Initialisation
    // ============================================================================
    private void InitializeAdvanced()
    {
        _suppressAdvancedEvents = true;
        _advancedValues = OptionCatalog.CreateDefaults();
        RenderAdvancedGroups();
        _suppressAdvancedEvents = false;
        _advancedInitialized = true;
        RefreshAdvancedPreview();
    }

    private void RenderAdvancedGroups()
    {
        AdvancedGroupsHost.Children.Clear();
        _advancedTextBoxes.Clear();

        string query = _advancedSearch.Trim();
        bool searching = query.Length > 0;
        int totalMatched = 0;
        int firstShown = 0;

        foreach (OptionGroup group in OptionCatalog.Groups)
        {
            List<OptionDef> fields = group.Fields.Where(f => Matches(f, query)).ToList();
            if (fields.Count == 0) continue;
            totalMatched += fields.Count;

            var expander = new Expander
            {
                Style = (Style)Application.Current.Resources["ModernExpander"],
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = searching || firstShown == 0
            };

            // Header: icon + title + subtitle + count
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBox = new Border
            {
                Width = 32, Height = 32, CornerRadius = new CornerRadius(9),
                Background = Hex("#E7F6EF"), VerticalAlignment = VerticalAlignment.Center
            };
            iconBox.Child = new TextBlock
            {
                Text = group.Icon, FontFamily = (FontFamily)Application.Current.Resources["IconFont"],
                FontSize = 14, Foreground = Hex("#0B7A56"), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(iconBox);

            var titleStack = new StackPanel { Margin = new Thickness(11, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = group.Title, FontSize = 14, FontWeight = FontWeights.SemiBold,
                Foreground = Hex("#101828")
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = group.Subtitle, FontSize = 11.5, Foreground = Hex("#667085"),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            var countText = new TextBlock
            {
                Text = $"{fields.Count} {(fields.Count == 1 ? "option" : "options")}",
                FontSize = 11, Foreground = Hex("#667085"), VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(countText, 2);
            header.Children.Add(countText);
            expander.Header = header;

            var content = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };

            var nonFlags = fields.Where(f => f.Kind != OptionFieldKind.Flag).ToList();
            var flags = fields.Where(f => f.Kind == OptionFieldKind.Flag).ToList();

            if (nonFlags.Count > 0)
            {
                var grid = new Grid { Margin = new Thickness(0, 0, 0, 0) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                for (int i = 0; i < (nonFlags.Count + 1) / 2; i++)
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                for (int i = 0; i < nonFlags.Count; i++)
                {
                    int row = i / 2;
                    int col = (i % 2) * 2;
                    FrameworkElement editor = BuildFieldEditor(nonFlags[i]);
                    Grid.SetRow(editor, row);
                    Grid.SetColumn(editor, col);
                    grid.Children.Add(editor);
                }
                content.Children.Add(grid);
            }

            if (flags.Count > 0)
            {
                if (nonFlags.Count > 0)
                {
                    content.Children.Add(new Border
                    {
                        Height = 1, Background = Hex("#EEF0F3"), Margin = new Thickness(0, 2, 0, 10)
                    });
                    content.Children.Add(new TextBlock
                    {
                        Text = "SWITCHES", FontSize = 10, FontWeight = FontWeights.Bold,
                        Foreground = Hex("#667085"), Margin = new Thickness(0, 0, 0, 6)
                    });
                }

                var wrap = new WrapPanel();
                foreach (OptionDef def in flags)
                {
                    bool isChecked = _advancedValues.TryGetValue(def.Id, out object? v) && v is bool b && b;
                    var box = new CheckBox
                    {
                        Style = (Style)Application.Current.Resources["ModernCheckBox"],
                        Content = def.Label,
                        ToolTip = def.Help,
                        IsChecked = isChecked,
                        Width = 300,
                        Margin = new Thickness(0, 5, 12, 5)
                    };
                    string id = def.Id;
                    box.Checked += (_, _) =>
                    {
                        if (_suppressAdvancedEvents) return;
                        _advancedValues[id] = true;
                        RefreshAdvancedPreview();
                    };
                    box.Unchecked += (_, _) =>
                    {
                        if (_suppressAdvancedEvents) return;
                        _advancedValues[id] = false;
                        RefreshAdvancedPreview();
                    };
                    wrap.Children.Add(box);
                }
                content.Children.Add(wrap);
            }

            expander.Content = content;
            AdvancedGroupsHost.Children.Add(expander);
            firstShown++;
        }

        if (firstShown == 0)
        {
            AdvancedGroupsHost.Children.Add(new Border
            {
                Background = Hex("#FFFFFF"),
                BorderBrush = Hex("#E4E7EC"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20),
                Child = new TextBlock
                {
                    Text = $"No options match “{query}”. Try a different word like “audio”, “size” or “record”.",
                    FontSize = 13, Foreground = Hex("#475467"), TextWrapping = TextWrapping.Wrap
                }
            });
        }

        int total = OptionCatalog.AllFields.Count();
        AdvOptionCountText.Text = searching ? $"{totalMatched} of {total} options" : $"{total} options · {OptionCatalog.Groups.Count} groups";
    }

    private static bool Matches(OptionDef def, string query)
    {
        if (query.Length == 0) return true;
        return def.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               def.Help.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               def.Id.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private FrameworkElement BuildFieldEditor(OptionDef def)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };

        var label = new TextBlock
        {
            Text = def.Label, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            Foreground = Hex("#344054"), Margin = new Thickness(0, 0, 0, 6),
            ToolTip = def.Help
        };
        panel.Children.Add(label);

        if (def.Kind == OptionFieldKind.Choice)
        {
            var combo = new ComboBox
            {
                Style = (Style)Application.Current.Resources["ModernComboBox"],
                Height = 38,
                FontSize = 13,
                ItemsSource = def.Choices,
                ToolTip = def.Help,
                MaxDropDownHeight = 300
            };
            string current = _advancedValues.TryGetValue(def.Id, out object? cv) ? cv as string ?? "" : "";
            OptionChoice selected = def.Choices.FirstOrDefault(c => c.Value == current) ?? def.Choices[0];
            combo.SelectedItem = selected;
            string id = def.Id;
            combo.SelectionChanged += (_, _) =>
            {
                if (_suppressAdvancedEvents) return;
                _advancedValues[id] = (combo.SelectedItem as OptionChoice)?.Value ?? "";
                RefreshAdvancedPreview();
            };
            panel.Children.Add(combo);
            return panel;
        }

        // Text
        string textValue = _advancedValues.TryGetValue(def.Id, out object? tv) ? tv as string ?? "" : "";
        var textBox = new TextBox
        {
            Style = (Style)Application.Current.Resources["ModernTextBox"],
            Height = 38,
            FontSize = 13,
            Text = textValue,
            ToolTip = def.Help
        };
        _advancedTextBoxes[def.Id] = textBox;

        var boxGrid = new Grid();
        boxGrid.Children.Add(textBox);

        if (!string.IsNullOrEmpty(def.Placeholder))
        {
            var placeholder = new TextBlock
            {
                Text = def.Placeholder,
                FontSize = 12.5,
                Foreground = PlaceholderBrush,
                Margin = new Thickness(13, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Visibility = textValue.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            boxGrid.Children.Add(placeholder);
            textBox.TextChanged += (_, _) =>
            {
                placeholder.Visibility = textBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            };
        }

        string fieldId = def.Id;
        textBox.TextChanged += (_, _) =>
        {
            if (_suppressAdvancedEvents) return;
            _advancedValues[fieldId] = textBox.Text;
            RefreshAdvancedPreview();
        };

        if (def.BrowseFile)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(boxGrid);
            var browse = new Button
            {
                Content = "Browse…",
                Style = (Style)Application.Current.Resources["SecondaryButton"],
                Height = 38,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(browse, 1);
            string id = def.Id;
            browse.Click += (_, _) => BrowseAdvancedFile(id);
            row.Children.Add(browse);
            panel.Children.Add(row);
        }
        else
        {
            panel.Children.Add(boxGrid);
        }

        return panel;
    }

    private void BrowseAdvancedFile(string fieldId)
    {
        string current = _advancedValues.TryGetValue(fieldId, out object? v) ? (v as string ?? "").Trim() : "";
        string initialDir = string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder;
        try
        {
            if (current.Length > 0)
            {
                string? dir = Path.GetDirectoryName(Path.GetFullPath(current.Trim('"')));
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) initialDir = dir;
            }
        }
        catch { /* use default folder */ }

        var dialog = new SaveFileDialog
        {
            Title = "Choose a recording file",
            Filter = "MP4 video (*.mp4)|*.mp4|MKV video (*.mkv)|*.mkv|All files (*.*)|*.*",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = string.IsNullOrWhiteSpace(current) ? $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}.mp4" : Path.GetFileName(current.Trim('"'))
        };
        if (Directory.Exists(initialDir)) dialog.InitialDirectory = initialDir;

        if (dialog.ShowDialog(this) == true && _advancedTextBoxes.TryGetValue(fieldId, out TextBox? box))
        {
            box.Text = dialog.FileName;
            box.CaretIndex = box.Text.Length;
        }
    }

    // ============================================================================
    // Search / preview / validation
    // ============================================================================
    private void AdvSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (AdvSearchPlaceholder != null)
            AdvSearchPlaceholder.Visibility = string.IsNullOrEmpty(AdvSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;

        if (!_advancedInitialized || _suppressAdvancedEvents) return;
        _advancedSearch = AdvSearchBox.Text;
        RenderAdvancedGroups();
    }

    private void RefreshAdvancedPreview()
    {
        if (!_advancedInitialized) return;

        _advancedResult = CommandBuilder.BuildAdvanced(_advancedValues, _selectedSerial);
        AdvancedCommandText.Text = _advancedResult.FullCommand;

        if (_advancedResult.Error != null)
        {
            ShowAdvancedMessage(_advancedResult.Error, error: true, linkAction: null, linkLabel: null);
        }
        else if (_advancedResult.Warning != null)
        {
            ShowAdvancedMessage(_advancedResult.Warning, error: false, linkAction: null, linkLabel: null);
        }
        else
        {
            AdvancedMessagePanel.Visibility = Visibility.Collapsed;
            _advancedLinkAction = "";
        }

        if (_state is SessionState.Idle or SessionState.Finished)
        {
            AdvancedSessionText.Text = _advancedResult.Error != null
                ? "Fix the highlighted option above, then press Run command."
                : "Ready. Choose a phone and press Run command.";
        }
    }

    private void ShowAdvancedMessage(string text, bool error, string? linkAction, string? linkLabel)
    {
        if (error)
        {
            AdvancedMessagePanel.Background = ErrBg;
            AdvancedMessagePanel.BorderBrush = ErrBorder;
            AdvancedMessageText.Foreground = ErrDetail;
        }
        else
        {
            AdvancedMessagePanel.Background = WarnBg;
            AdvancedMessagePanel.BorderBrush = WarnBorder;
            AdvancedMessageText.Foreground = WarnDetail;
        }

        AdvancedMessageText.Text = text;
        _advancedLinkAction = linkAction ?? "";
        bool hasLink = !string.IsNullOrEmpty(linkAction);
        AdvancedMessageLink.Visibility = hasLink ? Visibility.Visible : Visibility.Collapsed;
        AdvancedMessageLink.Content = linkLabel ?? "Learn more";
        AdvancedMessagePanel.Visibility = Visibility.Visible;
    }

    private void AdvancedMessageLink_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedLinkAction == "guide") NavigateTo("guide");
        else if (_advancedLinkAction == "settings") NavigateTo("settings");
    }

    private void AdvancedReset_Click(object sender, RoutedEventArgs e)
    {
        _suppressAdvancedEvents = true;
        _advancedValues = OptionCatalog.CreateDefaults();
        _advancedSearch = "";
        AdvSearchBox.Text = "";
        AdvSearchPlaceholder.Visibility = Visibility.Visible;
        RenderAdvancedGroups();
        _suppressAdvancedEvents = false;
        RefreshAdvancedPreview();
    }

    private void CopyAdvancedCommand_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(AdvancedCommandText.Text);
            AdvancedCopyButton.Content = "Copied!";
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            timer.Tick += (_, _) => { timer.Stop(); AdvancedCopyButton.Content = "Copy command"; };
            timer.Start();
        }
        catch
        {
            // Clipboard can be busy; ignore.
        }
    }

    // ============================================================================
    // Running the custom command
    // ============================================================================
    private async void AdvancedStart_Click(object sender, RoutedEventArgs e)
    {
        if (_state is SessionState.Running or SessionState.Stopping) return;

        if (!_scrcpy.IsValid)
        {
            string message = "Scrcpy wasn't found. Open Settings and choose the folder that contains scrcpy.exe, adb.exe and scrcpy-server.";
            ShowAdvancedMessage(message, true, "settings", "Open settings");
            AppendLog("! " + message);
            return;
        }

        RefreshAdvancedPreview();
        if (_advancedResult.Error != null)
        {
            AppendLog("! " + _advancedResult.Error);
            return;
        }

        bool otg = _advancedValues.TryGetValue("otg", out object? o) && o is bool b && b;
        bool tcpip = _advancedValues.TryGetValue("tcpip", out object? t) && t is string ts && ts.Length > 0;
        DeviceInfo dev = SelectedDevice;

        if (!otg && !tcpip)
        {
            if (dev.IsPlaceholder)
            {
                string message = "No phone detected. Connect your phone by USB, unlock it and enable USB debugging — or use “Connect over Wi-Fi” on Quick Start.";
                ShowAdvancedMessage(message, true, "guide", "Open setup guide");
                AppendLog("! " + message);
                return;
            }
            if (!dev.IsReady)
            {
                ShowAdvancedMessage(dev.StatusDetail, true, "guide", "Troubleshooting tips");
                AppendLog("! " + dev.StatusDetail);
                return;
            }
        }

        if (_advancedResult.IsRecording && !string.IsNullOrEmpty(_advancedResult.RecordPath))
        {
            string? dir = Path.GetDirectoryName(_advancedResult.RecordPath);
            try
            {
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                ShowAdvancedMessage("Couldn't create the recording folder: " + ex.Message + " Choose another location in “Record to file”.", true, null, null);
                return;
            }

            if (File.Exists(_advancedResult.RecordPath))
            {
                var answer = MessageBox.Show(this,
                    $"A file named “{Path.GetFileName(_advancedResult.RecordPath)}” already exists.\n\nReplace it with the new recording?",
                    "Replace existing recording?", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }
        }

        await Task.CompletedTask;
        StartProcess(_advancedResult.Arguments, "custom", _advancedResult.HasWindow, _advancedResult.RecordPath, false, _advancedResult.FullCommand);
    }

    // ============================================================================
    // Device inspector
    // ============================================================================
    private async void InspectButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string tag) return;

        if (_state is SessionState.Running or SessionState.Stopping)
        {
            AppendLog("Stop the current scrcpy session before running a device info command.");
            SetLogDrawer(true);
            return;
        }

        if (!_scrcpy.IsValid)
        {
            AppendLog("Scrcpy wasn't found. Check the scrcpy folder in Settings first.");
            SetLogDrawer(true);
            return;
        }

        DeviceInfo dev = SelectedDevice;
        if (!dev.IsReady)
        {
            AppendLog("Connect a ready phone first (Step 1 on Quick Start), then try the device info command again.");
            SetLogDrawer(true);
            return;
        }

        (string flag, string label) = tag switch
        {
            "apps" => ("--list-apps", "Installed apps"),
            "cameras" => ("--list-cameras", "Cameras"),
            "camera-sizes" => ("--list-camera-sizes", "Camera sizes"),
            "displays" => ("--list-displays", "Displays"),
            "encoders" => ("--list-encoders", "Encoders"),
            _ => ("--version", "Version")
        };

        SetInspectorEnabled(false);
        string args = $"-s {CommandBuilder.QuoteSerial(dev.Serial)} {flag}";
        AppendLog($"> scrcpy.exe {args}    ({label})");

        try
        {
            var result = await _scrcpy.RunScrcpyAsync(args, 30000);
            string output = FriendlyErrors.StripAnsi((result.Output + "\n" + result.Error).Trim());
            if (output.Length > 0) AppendLog(output);
            else AppendLog($"{label}: no output was returned.");
            if (result.ExitCode != 0) AppendLog($"{label} finished with exit code {result.ExitCode}.");
        }
        catch (Exception ex)
        {
            AppendLog($"{label} failed: {ex.Message}");
        }
        finally
        {
            SetInspectorEnabled(true);
            SetLogDrawer(true);
        }
    }

    private void SetInspectorEnabled(bool enabled)
    {
        foreach (object child in InspectButtonsPanel.Children)
        {
            if (child is Button b) b.IsEnabled = enabled;
        }
    }
}
