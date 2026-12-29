using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using ScrcpyStudio.Models;
using ScrcpyStudio.Services;

namespace ScrcpyStudio;

public enum SessionState
{
    Idle,
    Running,
    Stopping,
    Finished,
    Error
}

public partial class MainWindow : Window
{
    // ---- Core services / state -------------------------------------------------
    private readonly ScrcpyService _scrcpy = new();
    private AppSettings _settings = new();
    private readonly List<DeviceInfo> _devices = new();
    private readonly List<TaskPreset> _tasks = TaskPreset.All.ToList();

    private bool _loaded;
    private bool _refreshingDevices;
    private string _deviceSignature = "\0";
    private string _selectedSerial = "";
    private bool _syncingDeviceCombos;
    private DispatcherTimer _deviceTimer = null!;
    private DispatcherTimer _uiTimer = null!;

    private Process? _proc;
    private SessionState _state = SessionState.Idle;
    private bool _stopRequested;
    private bool _activeHasWindow = true;
    private string _activeTaskKey = "";
    private string? _activeRecordingPath;
    private string? _finishedRecordPath;
    private string? _displayedRecordFolder;
    private DateTime _sessionStarted;
    private double? _currentFps;
    private string _currentCommandDisplay = "";
    private FriendlyError? _lastError;
    private string _errorTitle = "";
    private string _finishedMessage = "";
    private string _activePage = "quick";

    // ---- Log -------------------------------------------------------------------
    private readonly Queue<string> _logLines = new();
    private const int MaxLogLines = 2500;
    private bool _logDrawerOpen;
    private bool _autoScrollLog = true;

    // ---- Brushes ---------------------------------------------------------------
    private static readonly SolidColorBrush OkBg = Hex("#ECFDF3");
    private static readonly SolidColorBrush OkBorder = Hex("#ABEFC6");
    private static readonly SolidColorBrush OkDot = Hex("#12B76A");
    private static readonly SolidColorBrush OkTitle = Hex("#05603A");
    private static readonly SolidColorBrush OkDetail = Hex("#067647");
    private static readonly SolidColorBrush WarnBg = Hex("#FFFAEB");
    private static readonly SolidColorBrush WarnBorder = Hex("#FEDF89");
    private static readonly SolidColorBrush WarnDot = Hex("#F79009");
    private static readonly SolidColorBrush WarnTitle = Hex("#93370D");
    private static readonly SolidColorBrush WarnDetail = Hex("#7A2E0E");
    private static readonly SolidColorBrush ErrBg = Hex("#FEF3F2");
    private static readonly SolidColorBrush ErrBorder = Hex("#FECDCA");
    private static readonly SolidColorBrush ErrDot = Hex("#D92D20");
    private static readonly SolidColorBrush ErrTitle = Hex("#912018");
    private static readonly SolidColorBrush ErrDetail = Hex("#7A271A");
    private static readonly SolidColorBrush MutedBg = Hex("#F2F4F7");
    private static readonly SolidColorBrush MutedBorder = Hex("#E4E7EC");
    private static readonly SolidColorBrush MutedDot = Hex("#98A2B3");
    private static readonly SolidColorBrush MutedTitle = Hex("#344054");
    private static readonly SolidColorBrush MutedDetail = Hex("#475467");

    private static SolidColorBrush Hex(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    public MainWindow()
    {
        InitializeComponent();
        _settings = SettingsStore.Load();

        InitializeQuickStart();
        InitializeAdvanced();
        InitializeShortcuts();
        ApplySettingsToUi();

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _uiTimer.Tick += UiTimer_Tick;

        _deviceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _deviceTimer.Tick += async (_, _) =>
        {
            if (DeviceCombo.IsDropDownOpen || AdvancedDeviceCombo.IsDropDownOpen) return;
            await RefreshDevicesAsync(false);
        };

        ApplySelectedDevice();
        UpdateSessionUi();
    }

    // ============================================================================
    // Startup / shutdown
    // ============================================================================
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _loaded = true;
        SetPage("quick");
        _uiTimer.Start();

        string? folder = ScrcpyService.Locate(_settings.ScrcpyFolder);
        if (folder != null && _scrcpy.TrySetFolder(folder, out _))
        {
            _settings.ScrcpyFolder = _scrcpy.Folder!;
            SettingsStore.Save(_settings);
        }
        UpdateFolderUi();
        AppendLog("Scrcpy Studio started." + (_scrcpy.IsValid ? $" Using scrcpy in {_scrcpy.Folder}" : " scrcpy folder not found yet."));

        if (_scrcpy.IsValid)
        {
            await ReadVersionAndRefreshAsync();
        }
        else
        {
            ApplyDevices(new List<DeviceInfo>());
            AppendLog("Scrcpy wasn't found. Open Settings to choose the folder that contains scrcpy.exe, adb.exe and scrcpy-server.");
        }

        _deviceTimer.Start();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_proc != null && !_proc.HasExited)
        {
            var result = MessageBox.Show(this,
                "A scrcpy session is still running.\n\nStop it and exit Scrcpy Studio?",
                "Session still running", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            try
            {
                _proc.Refresh();
                if (_proc.MainWindowHandle != IntPtr.Zero)
                    _proc.CloseMainWindow();
                if (!_proc.WaitForExit(2500))
                    _proc.Kill(entireProcessTree: true);
            }
            catch
            {
                // ignore shutdown errors
            }
        }

        _deviceTimer.Stop();
        _uiTimer.Stop();
        CancelAppLoading();
    }

    private async Task ReadVersionAndRefreshAsync()
    {
        await _scrcpy.ReadVersionAsync();
        if (!_loaded) return;
        UpdateFolderUi();
        await RefreshDevicesAsync(false);
    }

    // ============================================================================
    // Navigation
    // ============================================================================
    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!_loaded) return;
        if (ReferenceEquals(sender, NavQuick)) SetPage("quick");
        else if (ReferenceEquals(sender, NavAdvanced)) SetPage("advanced");
        else if (ReferenceEquals(sender, NavGuide)) SetPage("guide");
        else if (ReferenceEquals(sender, NavShortcuts)) SetPage("shortcuts");
        else if (ReferenceEquals(sender, NavSettings)) SetPage("settings");
    }

    private void NavigateTo(string page)
    {
        RadioButton target = page switch
        {
            "advanced" => NavAdvanced,
            "guide" => NavGuide,
            "shortcuts" => NavShortcuts,
            "settings" => NavSettings,
            _ => NavQuick
        };

        if (target.IsChecked == true) SetPage(page);
        else target.IsChecked = true;
    }

    private void SetPage(string page)
    {
        _activePage = page;
        QuickPage.Visibility = page == "quick" ? Visibility.Visible : Visibility.Collapsed;
        AdvancedPage.Visibility = page == "advanced" ? Visibility.Visible : Visibility.Collapsed;
        GuidePage.Visibility = page == "guide" ? Visibility.Visible : Visibility.Collapsed;
        ShortcutsPage.Visibility = page == "shortcuts" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;

        (PageTitleText.Text, PageSubtitleText.Text) = page switch
        {
            "advanced" => ("All Options", "Every scrcpy 5.2 switch in plain English — build a custom command visually."),
            "guide" => ("Setup Guide", "Connect your phone in 3 short steps, plus fixes for common hiccups."),
            "shortcuts" => ("Shortcuts", "Handy keyboard and mouse shortcuts while you mirror your phone."),
            "settings" => ("Settings", "Choose where scrcpy lives and set your defaults."),
            _ => ("Quick Start", "Mirror and control your Android phone in a few clicks.")
        };

        if (page == "guide") UpdateGuideStatus();
        if (page == "settings") UpdateSettingsUi();
        if (page == "advanced") RefreshAdvancedPreview();
    }

    // ============================================================================
    // Folder / settings UI
    // ============================================================================
    private void UpdateFolderUi()
    {
        bool valid = _scrcpy.IsValid;
        SettingsFolderText.Text = _scrcpy.Folder ?? "Not found — choose the folder that contains scrcpy.exe";
        SetCheckRow(SettingsScrcpyCheckIcon, SettingsScrcpyCheckText, _scrcpy.HasScrcpyExe, "Found", "Missing");
        SetCheckRow(SettingsAdbCheckIcon, SettingsAdbCheckText, _scrcpy.HasAdbExe, "Found", "Missing");
        SetCheckRow(SettingsServerCheckIcon, SettingsServerCheckText, _scrcpy.HasServer, "Found", "Missing");

        if (valid)
        {
            SettingsVersionText.Text = !string.IsNullOrEmpty(_scrcpy.Version)
                ? $"scrcpy {_scrcpy.Version} detected and ready to use."
                : "scrcpy files found. Version will be checked in a moment.";
            SettingsVersionText.Foreground = OkDetail;
            SidebarVersionText.Text = !string.IsNullOrEmpty(_scrcpy.Version) ? $"scrcpy {_scrcpy.Version} detected" : "scrcpy detected";
            SidebarVersionDot.Fill = OkDot;
        }
        else
        {
            SettingsVersionText.Text = "Some required files are missing. Choose the folder that came from the scrcpy download.";
            SettingsVersionText.Foreground = ErrDetail;
            SidebarVersionText.Text = "scrcpy not found";
            SidebarVersionDot.Fill = WarnDot;
        }

        SidebarVersionText.ToolTip = _scrcpy.Folder;
        SettingsConfigPathText.Text = "Settings file: " + SettingsStore.ConfigPath;

        if (!_scrcpy.HasAdbExe && _loaded)
        {
            ApplyDevices(new List<DeviceInfo>());
        }

        UpdateGuideStatus();
        RefreshQuickPreview();
        RefreshAdvancedPreview();
    }

    private static void SetCheckRow(TextBlock icon, TextBlock text, bool found, string okText, string missingText)
    {
        icon.Text = found ? "\uE73E" : "\uE711";
        icon.Foreground = found ? OkDot : ErrDot;
        text.Text = found ? okText : missingText;
        text.Foreground = found ? OkDetail : ErrDetail;
    }

    private void ApplySettingsToUi()
    {
        _suppressOptionEvents = true;
        try
        {
            SettingsQualityCombo.ItemsSource = CommandBuilder.QualityChoices;
            SettingsQualityCombo.SelectedValue = string.IsNullOrWhiteSpace(_settings.DefaultQuality) ? CommandBuilder.DefaultQuality : _settings.DefaultQuality;
            if (SettingsQualityCombo.SelectedValue == null) SettingsQualityCombo.SelectedValue = CommandBuilder.DefaultQuality;

            if (string.IsNullOrWhiteSpace(_settings.RecordFolder))
                _settings.RecordFolder = SettingsStore.DefaultRecordFolder;
            SettingsRecordFolderBox.Text = _settings.RecordFolder;
        }
        finally
        {
            _suppressOptionEvents = false;
        }
    }

    private void UpdateSettingsUi()
    {
        SettingsFolderText.Text = _scrcpy.Folder ?? "Not found — choose the folder that contains scrcpy.exe";
        SettingsRecordFolderBox.Text = string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder;
        SettingsConfigPathText.Text = "Settings file: " + SettingsStore.ConfigPath;
        SettingsQualityCombo.SelectedValue = string.IsNullOrWhiteSpace(_settings.DefaultQuality) ? CommandBuilder.DefaultQuality : _settings.DefaultQuality;
    }

    private void ShowSettingsMessage(string text, bool error)
    {
        SettingsFolderMessageText.Text = text;
        SettingsFolderMessageText.Foreground = error ? ErrDetail : OkDetail;
        SettingsFolderMessageText.Visibility = Visibility.Visible;
    }

    private void SettingsBrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose the folder that contains scrcpy.exe",
            Multiselect = false
        };
        if (!string.IsNullOrWhiteSpace(_scrcpy.Folder) && Directory.Exists(_scrcpy.Folder))
            dialog.InitialDirectory = _scrcpy.Folder;

        if (dialog.ShowDialog(this) != true) return;

        if (!_scrcpy.TrySetFolder(dialog.FolderName, out string error))
        {
            ShowSettingsMessage(error, true);
            return;
        }

        _settings.ScrcpyFolder = _scrcpy.Folder!;
        SettingsStore.Save(_settings);
        SettingsFolderMessageText.Visibility = Visibility.Collapsed;
        UpdateFolderUi();
        _deviceSignature = "\0";
        AppendLog($"Scrcpy folder set to: {_scrcpy.Folder}");
        _ = ReadVersionAndRefreshAsync();
    }

    private void SettingsDetectFolder_Click(object sender, RoutedEventArgs e)
    {
        string? found = ScrcpyService.Locate(null);
        if (found == null)
        {
            ShowSettingsMessage("Couldn't find scrcpy automatically. Use “Browse for folder…” to pick it.", true);
            return;
        }

        if (!_scrcpy.TrySetFolder(found, out string error))
        {
            ShowSettingsMessage(error == "" ? "Couldn't find scrcpy automatically. Use “Browse for folder…” to pick it." : error, true);
            return;
        }

        _settings.ScrcpyFolder = _scrcpy.Folder!;
        SettingsStore.Save(_settings);
        SettingsFolderMessageText.Visibility = Visibility.Collapsed;
        UpdateFolderUi();
        _deviceSignature = "\0";
        AppendLog($"Scrcpy folder detected: {_scrcpy.Folder}");
        _ = ReadVersionAndRefreshAsync();
    }

    private void SettingsOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_scrcpy.Folder) && Directory.Exists(_scrcpy.Folder))
            OpenInExplorer(_scrcpy.Folder);
        else
            ShowSettingsMessage("No valid scrcpy folder is selected yet.", true);
    }

    private void SettingsBrowseRecordFolder_Click(object sender, RoutedEventArgs e)
    {
        string current = string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder;
        var dialog = new OpenFolderDialog
        {
            Title = "Choose where recordings are saved",
            Multiselect = false
        };
        if (Directory.Exists(current)) dialog.InitialDirectory = current;

        if (dialog.ShowDialog(this) != true) return;

        _settings.RecordFolder = dialog.FolderName;
        SettingsStore.Save(_settings);
        SettingsRecordFolderBox.Text = _settings.RecordFolder;
        if (_state != SessionState.Running && _state != SessionState.Stopping)
            PrepareNextRecordingPath();
    }

    private void SettingsOpenRecordFolder_Click(object sender, RoutedEventArgs e)
    {
        string folder = string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder;
        try
        {
            Directory.CreateDirectory(folder);
            OpenInExplorer(folder);
        }
        catch (Exception ex)
        {
            ShowSettingsMessage("Couldn't open the recordings folder: " + ex.Message, true);
        }
    }

    private void SettingsQuality_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressOptionEvents || !_loaded) return;
        string quality = SettingsQualityCombo.SelectedValue as string ?? CommandBuilder.DefaultQuality;
        _settings.DefaultQuality = quality;
        SettingsStore.Save(_settings);
        SetQuickQualitySelection(quality);
    }

    private void SettingsOpenConfigFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.ConfigDirectory);
            OpenInExplorer(SettingsStore.ConfigDirectory);
        }
        catch (Exception ex)
        {
            ShowSettingsMessage("Couldn't open the settings folder: " + ex.Message, true);
        }
    }

    private void SettingsReset_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            "Reset Scrcpy Studio settings to their defaults?\n\nThis resets the default quality, recordings folder, last task and saved phone choice. Your scrcpy files and recordings are not touched.",
            "Reset settings", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        _settings = new AppSettings
        {
            RecordFolder = SettingsStore.DefaultRecordFolder,
            DefaultQuality = CommandBuilder.DefaultQuality,
            LastTask = "mirror"
        };

        string? folder = ScrcpyService.Locate(null);
        if (folder != null && _scrcpy.TrySetFolder(folder, out _))
            _settings.ScrcpyFolder = _scrcpy.Folder!;

        SettingsStore.Save(_settings);
        _selectedSerial = "";
        _deviceSignature = "\0";
        ApplySettingsToUi();
        SetQuickQualitySelection(CommandBuilder.DefaultQuality);
        PrepareNextRecordingPath();
        UpdateFolderUi();
        ShowSettingsMessage("Settings were reset to their defaults.", false);
        AppendLog("Settings reset to defaults.");
        _ = ReadVersionAndRefreshAsync();
    }

    // ============================================================================
    // Device discovery
    // ============================================================================
    private async void RefreshDevices_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync(true);
    }

    private async Task RefreshDevicesAsync(bool userInitiated)
    {
        if (!_loaded || _refreshingDevices) return;
        if (!_scrcpy.HasAdbExe)
        {
            if (userInitiated)
            {
                ApplyDevices(new List<DeviceInfo>());
                AppendLog("Can't look for phones: adb.exe wasn't found. Check the scrcpy folder in Settings.");
            }
            return;
        }

        _refreshingDevices = true;
        if (userInitiated)
        {
            RefreshDevicesButton.IsEnabled = false;
            RefreshIcon.Text = "\uE895";
        }

        try
        {
            List<DeviceInfo> devices = await _scrcpy.ListDevicesAsync();
            if (!_loaded) return;
            ApplyDevices(devices);
            if (userInitiated)
            {
                string summary = devices.Count == 0
                    ? "No phones found. Connect a phone by USB and enable USB debugging."
                    : devices.Count == 1
                        ? $"1 phone found: {devices[0].DisplayName}"
                        : $"{devices.Count} phones found.";
                AppendLog("Phone scan — " + summary);
                UpdateGuideStatus();
            }
        }
        finally
        {
            _refreshingDevices = false;
            RefreshDevicesButton.IsEnabled = true;
            RefreshIcon.Text = "\uE72C";
        }
    }

    /// <summary>Updates the device lists. Returns true when something changed.</summary>
    private bool ApplyDevices(List<DeviceInfo> devices)
    {
        string signature = string.Join("|", devices.Select(d => $"{d.Serial}:{d.State}:{d.Model}"));
        if (signature == _deviceSignature) return false;
        _deviceSignature = signature;

        _devices.Clear();
        _devices.AddRange(devices);

        var items = _devices.Count > 0 ? _devices.ToList() : new List<DeviceInfo> { DeviceInfo.Placeholder() };

        _syncingDeviceCombos = true;
        DeviceCombo.ItemsSource = items;
        AdvancedDeviceCombo.ItemsSource = items;

        DeviceInfo? pick = null;
        if (!string.IsNullOrEmpty(_selectedSerial))
            pick = items.FirstOrDefault(d => !d.IsPlaceholder && d.Serial == _selectedSerial);
        if (pick == null && !string.IsNullOrEmpty(_settings.LastDeviceSerial))
            pick = items.FirstOrDefault(d => !d.IsPlaceholder && d.Serial == _settings.LastDeviceSerial);
        if (pick == null)
        {
            var real = items.Where(d => !d.IsPlaceholder).ToList();
            if (real.Count == 1) pick = real[0];
            else if (real.Count > 1) pick = real.FirstOrDefault(d => d.IsReady) ?? real[0];
            else pick = items[0];
        }

        DeviceCombo.SelectedItem = pick;
        AdvancedDeviceCombo.SelectedItem = pick;
        _syncingDeviceCombos = false;

        _selectedSerial = pick is { IsPlaceholder: false } ? pick.Serial : "";
        if (pick is { IsPlaceholder: false })
        {
            _settings.LastDeviceSerial = pick.Serial;
            SettingsStore.Save(_settings);
        }

        ApplySelectedDevice();
        return true;
    }

    private void DeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingDeviceCombos || !_loaded) return;
        if (DeviceCombo.SelectedItem is DeviceInfo pick)
            SyncSelectedDevice(pick);
    }

    private void AdvancedDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingDeviceCombos || !_loaded) return;
        if (AdvancedDeviceCombo.SelectedItem is DeviceInfo pick)
            SyncSelectedDevice(pick);
    }

    private void SyncSelectedDevice(DeviceInfo pick)
    {
        _syncingDeviceCombos = true;
        if (!ReferenceEquals(DeviceCombo.SelectedItem, pick)) DeviceCombo.SelectedItem = pick;
        if (!ReferenceEquals(AdvancedDeviceCombo.SelectedItem, pick)) AdvancedDeviceCombo.SelectedItem = pick;
        _syncingDeviceCombos = false;

        string serial = pick.IsPlaceholder ? "" : pick.Serial;
        bool changed = serial != _selectedSerial;
        _selectedSerial = serial;
        if (!pick.IsPlaceholder)
        {
            _settings.LastDeviceSerial = serial;
            SettingsStore.Save(_settings);
        }

        ApplySelectedDevice();
        if (changed) OnSelectedDeviceChanged();
    }

    private DeviceInfo SelectedDevice => DeviceCombo.SelectedItem as DeviceInfo ?? DeviceInfo.Placeholder();

    private void ApplySelectedDevice()
    {
        DeviceInfo dev = SelectedDevice;

        (SolidColorBrush bg, SolidColorBrush border, SolidColorBrush dot, SolidColorBrush title, SolidColorBrush detail) = dev.StatusKind switch
        {
            "ok" => (OkBg, OkBorder, OkDot, OkTitle, OkDetail),
            "warn" => (WarnBg, WarnBorder, WarnDot, WarnTitle, WarnDetail),
            "error" => (ErrBg, ErrBorder, ErrDot, ErrTitle, ErrDetail),
            _ => (MutedBg, MutedBorder, MutedDot, MutedTitle, MutedDetail)
        };

        DeviceStatusPanel.Background = bg;
        DeviceStatusPanel.BorderBrush = border;
        DeviceStatusDot.Fill = dot;
        DeviceStatusTitle.Text = dev.StatusTitle;
        DeviceStatusTitle.Foreground = title;
        DeviceStatusDetail.Text = dev.StatusDetail;
        DeviceStatusDetail.Foreground = detail;

        // Header chip
        HeaderStatusBorder.Background = dev.IsPlaceholder ? Hex("#FFFFFF") : bg;
        HeaderStatusBorder.BorderBrush = dev.IsPlaceholder ? MutedBorder : border;
        HeaderStatusDot.Fill = dot;
        HeaderStatusText.Foreground = dev.IsPlaceholder ? MutedDetail : title;
        int readyCount = _devices.Count(d => d.IsReady);
        HeaderStatusText.Text = dev.IsPlaceholder
            ? "No phone detected"
            : dev.State == "device"
                ? (readyCount > 1 ? $"{readyCount} phones connected" : $"{dev.FriendlyModel} connected")
                : dev.State == "unauthorized" ? "Permission needed" : dev.State == "offline" ? "Phone offline" : "Phone not ready";

        UpdateGuideStatus();
        RefreshQuickPreview();
        RefreshAdvancedPreview();
    }

    private void UpdateGuideStatus()
    {
        if (GuideStatusText == null) return;
        if (!_scrcpy.IsValid)
        {
            GuideStatusText.Text = "Scrcpy wasn't found. Open Settings and choose the folder that contains scrcpy.exe, adb.exe and scrcpy-server.";
            return;
        }

        DeviceInfo dev = SelectedDevice;
        if (dev.IsPlaceholder)
        {
            GuideStatusText.Text = "No phone detected yet. Follow the 3 steps below, then press “Check connection”.";
        }
        else if (dev.State == "device")
        {
            GuideStatusText.Text = $"You're all set — {dev.FriendlyModel} is connected and ready. Head to Quick Start and press “{TaskPreset.Find(_currentTaskKey).StartLabel}”.";
        }
        else if (dev.State == "unauthorized")
        {
            GuideStatusText.Text = "Your phone is connected but needs permission. Unlock it and tap Allow on the “Allow USB debugging?” prompt.";
        }
        else if (dev.State == "offline")
        {
            GuideStatusText.Text = "Your phone is offline. Unplug the USB cable, plug it back in, then press “Check connection”.";
        }
        else
        {
            GuideStatusText.Text = $"The phone reported “{dev.State}”. Reconnect it and press “Check connection”.";
        }
    }

    private async void GuideCheckConnection_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync(true);
        UpdateGuideStatus();
    }

    private void GoToGuide_Click(object sender, RoutedEventArgs e) => NavigateTo("guide");
    private void GoToQuick_Click(object sender, RoutedEventArgs e) => NavigateTo("quick");

    // ============================================================================
    // Session lifecycle
    // ============================================================================
    private void StartSession_Click(object sender, RoutedEventArgs e)
    {
        if (_state is SessionState.Running or SessionState.Stopping) return;
        _ = StartQuickSessionAsync();
    }

    private void StopSession_Click(object sender, RoutedEventArgs e)
    {
        if (_state != SessionState.Running) return;
        _ = StopSessionAsync();
    }

    private void StartProcess(string arguments, string taskKey, bool hasWindow, string? recordPath, bool isAudioOnly, string commandDisplay)
    {
        try
        {
            _stopRequested = false;
            _activeTaskKey = taskKey;
            _activeHasWindow = hasWindow;
            _activeRecordingPath = recordPath;
            _finishedRecordPath = null;
            _currentFps = null;
            _lastError = null;
            _errorTitle = "";
            _finishedMessage = "";
            _sessionStarted = DateTime.Now;
            _currentCommandDisplay = commandDisplay;

            var psi = new ProcessStartInfo
            {
                FileName = _scrcpy.ScrcpyExe,
                Arguments = arguments,
                WorkingDirectory = _scrcpy.Folder ?? "",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.Environment["ADB"] = _scrcpy.AdbExe;
            psi.Environment["SCRCPY_SERVER_PATH"] = _scrcpy.ServerPath;

            var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.OutputDataReceived += (_, args) =>
            {
                if (args.Data != null) Dispatcher.BeginInvoke(() => HandleProcessLine(args.Data));
            };
            proc.ErrorDataReceived += (_, args) =>
            {
                if (args.Data != null) Dispatcher.BeginInvoke(() => HandleProcessLine(args.Data));
            };
            proc.Exited += (_, _) =>
            {
                int code = -1;
                try { code = proc.ExitCode; } catch { }
                Dispatcher.BeginInvoke(() => OnProcessExited(proc, code));
            };

            AppendLog("> " + commandDisplay);
            if (!proc.Start())
            {
                proc.Dispose();
                ShowSessionError("Couldn't start scrcpy", "Windows wouldn't start scrcpy.exe. Open Settings and check the scrcpy folder.", "settings", "Open settings");
                return;
            }

            _proc = proc;
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            _state = SessionState.Running;
            UpdateSessionUi();
            AppendLog(recordPath != null ? $"Recording to: {recordPath}" : "Scrcpy is running in the background.");

            if (taskKey == "wifi")
                _ = RefreshAfterDelayAsync(3500);
        }
        catch (Exception ex)
        {
            _state = SessionState.Error;
            _errorTitle = "Couldn't start scrcpy";
            _lastError = new FriendlyError("Windows couldn't start scrcpy.exe: " + ex.Message, "settings", "Open settings");
            UpdateSessionUi();
            AppendLog("! " + ex.Message);
        }
    }

    private async Task RefreshAfterDelayAsync(int milliseconds)
    {
        await Task.Delay(milliseconds);
        if (!_loaded) return;
        _deviceSignature = "\0"; // force a UI refresh even if the list looks unchanged
        await RefreshDevicesAsync(false);
    }

    private void HandleProcessLine(string rawLine)
    {
        string line = FriendlyErrors.StripAnsi(rawLine).TrimEnd();
        if (line.Length == 0) return;
        AppendLog(line);

        var match = Regex.Match(line, @"([0-9]+(?:\.[0-9]+)?)\s*fps\b", RegexOptions.IgnoreCase);
        if (match.Success && double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double fps))
        {
            _currentFps = fps;
            UpdateFpsBadge();
        }
    }

    private void OnProcessExited(Process proc, int exitCode)
    {
        if (!ReferenceEquals(proc, _proc))
        {
            try { proc.Dispose(); } catch { }
            return;
        }

        _proc = null;
        try { proc.Dispose(); } catch { }

        string taskKey = _activeTaskKey;
        string? recordPath = _activeRecordingPath;
        bool wasStopping = _stopRequested;
        bool saved = recordPath != null && File.Exists(recordPath) && new FileInfo(recordPath).Length > 0;

        AppendLog(wasStopping ? "Stopped by you." : $"scrcpy exited with code {exitCode}.");

        _activeRecordingPath = null;
        _finishedRecordPath = saved ? recordPath : null;
        _stopRequested = false;

        if (wasStopping)
        {
            _state = SessionState.Finished;
            _finishedMessage = saved
                ? "Recording finished and saved."
                : taskKey == "record" ? "Stopped before anything was recorded." : "Session stopped.";
        }
        else if (exitCode == 0)
        {
            _state = SessionState.Finished;
            if (recordPath != null)
                _finishedMessage = saved ? "Recording finished and saved." : "Session ended, but no recording file was found.";
            else if (taskKey == "audio")
                _finishedMessage = "Audio playback ended.";
            else
                _finishedMessage = "Session ended. Press Start whenever you want to go again.";
        }
        else
        {
            _state = SessionState.Error;
            _errorTitle = "Session stopped with a problem";
            _lastError = FriendlyErrors.Interpret(string.Join("\n", _logLines), exitCode, taskKey, _currentCommandDisplay);
            if (saved)
                _finishedMessage = "A partial recording was saved before the problem.";
            AppendLog("! " + _lastError.Message);
        }

        if (taskKey == "record" && _state != SessionState.Running)
            PrepareNextRecordingPath();

        UpdateSessionUi();
        _ = RefreshDevicesAsync(false);
    }

    private async Task StopSessionAsync()
    {
        Process? proc = _proc;
        if (proc == null || proc.HasExited) return;

        _stopRequested = true;
        _state = SessionState.Stopping;
        UpdateSessionUi();
        bool hasWindow = _activeHasWindow;
        AppendLog(hasWindow
            ? "Stopping — asking the mirror window to close so any recording is saved…"
            : "Stopping scrcpy…");

        try
        {
            if (hasWindow)
            {
                IntPtr handle = IntPtr.Zero;
                for (int i = 0; i < 25 && !proc.HasExited; i++)
                {
                    proc.Refresh();
                    handle = proc.MainWindowHandle;
                    if (handle != IntPtr.Zero) break;
                    await Task.Delay(100);
                }

                if (handle != IntPtr.Zero && !proc.HasExited)
                    proc.CloseMainWindow();
            }
        }
        catch
        {
            // fall through to the wait/kill below
        }

        int waits = hasWindow ? 50 : 6;
        for (int i = 0; i < waits && !proc.HasExited; i++)
            await Task.Delay(100);

        if (!proc.HasExited)
        {
            try
            {
                proc.Kill(entireProcessTree: true);
                AppendLog(hasWindow
                    ? "scrcpy didn't close by itself, so it was force-closed."
                    : "scrcpy was stopped.");
            }
            catch
            {
                // Process may have exited between the check and the kill.
            }
        }
    }

    private void ShowSessionError(string title, string message, string? linkAction = null, string? linkLabel = null)
    {
        _state = SessionState.Error;
        _errorTitle = title;
        _finishedRecordPath = null;
        _lastError = new FriendlyError(message, linkAction, linkLabel);
        UpdateSessionUi();
        AppendLog("! " + message);
    }

    private void SessionErrorLink_Click(object sender, RoutedEventArgs e)
    {
        string? action = _lastError?.LinkAction;
        if (action == "guide") NavigateTo("guide");
        else if (action == "settings") NavigateTo("settings");
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        if (_state is SessionState.Running or SessionState.Stopping)
        {
            TimeSpan elapsed = DateTime.Now - _sessionStarted;
            if (elapsed.TotalHours >= 1)
                ElapsedText.Text = $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
            else
                ElapsedText.Text = $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        }
        UpdateFpsBadge();
    }

    private void UpdateFpsBadge()
    {
        bool running = _state == SessionState.Running;
        bool show = running && (_currentFps.HasValue || _activeTaskKey == "fps" || _currentCommandDisplay.Contains("--print-fps", StringComparison.Ordinal));
        FpsBadge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (_currentFps.HasValue)
            FpsBadgeText.Text = $"{_currentFps.Value:0} FPS";
        else
            FpsBadgeText.Text = "FPS —";
    }

    private void UpdateSessionUi()
    {
        bool running = _state == SessionState.Running;
        bool stopping = _state == SessionState.Stopping;
        bool active = running || stopping;

        StartButton.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        StopButton.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        StopButton.IsEnabled = running;
        AdvancedStartButton.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        AdvancedStopButton.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        AdvancedStopButton.IsEnabled = running;
        ElapsedBadge.Visibility = active ? Visibility.Visible : Visibility.Collapsed;

        UpdateFpsBadge();

        // Recording panel
        string? shownRecord = running ? _activeRecordingPath : _finishedRecordPath;
        if (!string.IsNullOrEmpty(shownRecord))
        {
            SessionRecordPanel.Visibility = Visibility.Visible;
            SessionRecordLabel.Text = running ? "SAVING TO" : "RECORDING SAVED";
            SessionRecordText.Text = shownRecord;
            _displayedRecordFolder = System.IO.Path.GetDirectoryName(shownRecord) ?? "";
            SessionRecordFolderButton.Visibility = Visibility.Visible;
        }
        else
        {
            SessionRecordPanel.Visibility = Visibility.Collapsed;
            _displayedRecordFolder = null;
        }

        // Error panel
        bool hasError = _state == SessionState.Error && _lastError != null;
        SessionErrorPanel.Visibility = hasError ? Visibility.Visible : Visibility.Collapsed;
        if (hasError)
        {
            SessionErrorText.Text = _lastError!.Message;
            bool hasLink = !string.IsNullOrEmpty(_lastError.LinkAction);
            SessionErrorLink.Visibility = hasLink ? Visibility.Visible : Visibility.Collapsed;
            SessionErrorLink.Content = _lastError.LinkLabel ?? "Learn more";
        }

        // Session card title + subtitle
        switch (_state)
        {
            case SessionState.Running:
            {
                if (_activeTaskKey == "custom")
                {
                    SessionTitleText.Text = "Custom command is running";
                    SessionSubtitleText.Text = "Your custom scrcpy session is running in the background. Press Stop when you're done.";
                }
                else
                {
                    TaskPreset task = TaskPreset.Find(_activeTaskKey);
                    SessionTitleText.Text = string.IsNullOrEmpty(task.RunningTitle) ? "Session is running" : task.RunningTitle;
                    SessionSubtitleText.Text = task.RunningSubtitle;
                }
                break;
            }
            case SessionState.Stopping:
                SessionTitleText.Text = "Stopping…";
                SessionSubtitleText.Text = "Closing the phone window safely. If you're recording, the video is being finished.";
                break;
            case SessionState.Finished:
                SessionTitleText.Text = !string.IsNullOrEmpty(_finishedRecordPath) ? "Recording saved" : "Finished";
                SessionSubtitleText.Text = string.IsNullOrEmpty(_finishedMessage) ? "Session ended." : _finishedMessage;
                break;
            case SessionState.Error:
                SessionTitleText.Text = string.IsNullOrEmpty(_errorTitle) ? "Something went wrong" : _errorTitle;
                SessionSubtitleText.Text = "Scrcpy couldn't finish the session. Here's what to try:";
                break;
            default:
                SessionTitleText.Text = "Ready when you are";
                SessionSubtitleText.Text = "Pick an option and press Start. Scrcpy runs in the background — no terminal window.";
                break;
        }

        // Advanced rail text
        AdvancedSessionText.Text = _state switch
        {
            SessionState.Running => "Running in the background. Press Stop to end the session.",
            SessionState.Stopping => "Stopping…",
            SessionState.Error => "The last attempt didn't finish. Open the Activity log for details, or adjust the options and run again.",
            SessionState.Finished => "Finished. Adjust options and run again any time.",
            _ => "Ready. Choose a phone and press Run command."
        };
    }

    // ============================================================================
    // Log drawer
    // ============================================================================
    private void AppendLog(string text)
    {
        string clean = FriendlyErrors.StripAnsi(text ?? "");
        if (clean.Length == 0) return;
        string prefix = $"[{DateTime.Now:HH:mm:ss}] ";
        string normalized = clean.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] pieces = normalized.Split('\n');
        bool trimmed = false;

        foreach (string piece in pieces)
        {
            _logLines.Enqueue(prefix + piece.TrimEnd());
            while (_logLines.Count > MaxLogLines)
            {
                _logLines.Dequeue();
                trimmed = true;
            }
        }

        _autoScrollLog = false;
        if (trimmed)
            LogTextBox.Text = string.Join(Environment.NewLine, _logLines) + Environment.NewLine;
        else
            LogTextBox.AppendText(prefix + normalized.Replace("\n", Environment.NewLine + prefix) + Environment.NewLine);
        _autoScrollLog = true;

        if (_logDrawerOpen) LogTextBox.ScrollToEnd();
        UpdateLogBadge();
    }

    private void UpdateLogBadge()
    {
        bool show = _logLines.Count > 0 && !_logDrawerOpen;
        LogCountBadge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        LogCountText.Text = _logLines.Count > 999 ? "999+" : _logLines.Count.ToString();
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e) => SetLogDrawer(true);
    private void LogClose_Click(object sender, RoutedEventArgs e) => SetLogDrawer(false);

    private void SetLogDrawer(bool open)
    {
        _logDrawerOpen = open;
        LogDrawer.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) LogTextBox.ScrollToEnd();
        UpdateLogBadge();
    }

    private void LogClear_Click(object sender, RoutedEventArgs e)
    {
        _logLines.Clear();
        _autoScrollLog = false;
        LogTextBox.Clear();
        _autoScrollLog = true;
        UpdateLogBadge();
    }

    private void LogCopy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, _logLines));
            LogCopyButton.Content = "Copied!";
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            timer.Tick += (_, _) => { timer.Stop(); LogCopyButton.Content = "Copy"; };
            timer.Start();
        }
        catch
        {
            // Clipboard can be busy; ignore.
        }
    }

    private void LogTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_autoScrollLog && _logDrawerOpen) LogTextBox.ScrollToEnd();
    }

    // ============================================================================
    // Small helpers
    // ============================================================================
    private void OpenGithub_Click(object sender, RoutedEventArgs e) => OpenUrl("https://github.com/Genymobile/scrcpy");
    private void OpenFaq_Click(object sender, RoutedEventArgs e) => OpenUrl("https://github.com/Genymobile/scrcpy/blob/master/FAQ.md");

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* ignore */ }
    }

    private static void OpenInExplorer(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch { /* ignore */ }
    }

    private void OpenRecordingFolder_Click(object sender, RoutedEventArgs e)
    {
        string folder = !string.IsNullOrEmpty(_displayedRecordFolder)
            ? _displayedRecordFolder
            : (string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder);
        try
        {
            Directory.CreateDirectory(folder);
            OpenInExplorer(folder);
        }
        catch (Exception ex)
        {
            AppendLog("Couldn't open recording folder: " + ex.Message);
        }
    }
}
