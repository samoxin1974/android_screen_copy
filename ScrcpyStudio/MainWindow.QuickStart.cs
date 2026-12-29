using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ScrcpyStudio.Models;
using ScrcpyStudio.Services;

namespace ScrcpyStudio;

public partial class MainWindow
{
    private bool _quickInitialized;
    private bool _suppressOptionEvents;
    private bool _suppressTaskChange;
    private string _currentTaskKey = "mirror";
    private string _quickPreview = "scrcpy.exe";

    private CancellationTokenSource? _appsCts;
    private string _appsLoadedSerial = "";

    private static ChoiceItem Q(string label, string value) => new() { Label = label, Value = value };

    // ============================================================================
    // Initialisation
    // ============================================================================
    private void InitializeQuickStart()
    {
        _suppressOptionEvents = true;
        _suppressTaskChange = true;
        try
        {
            string defaultQuality = string.IsNullOrWhiteSpace(_settings.DefaultQuality) ? CommandBuilder.DefaultQuality : _settings.DefaultQuality;

            foreach (ComboBox combo in new[] { MirrorQualityCombo, ViewQualityCombo, RecordQualityCombo, WifiQualityCombo, FpsQualityCombo })
            {
                combo.ItemsSource = CommandBuilder.QualityChoices;
                combo.SelectedValue = defaultQuality;
                if (combo.SelectedValue == null) combo.SelectedValue = CommandBuilder.DefaultQuality;
            }

            RecordFormatCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("MP4 video (recommended)", "mp4"),
                Q("MKV video (more crash-tolerant)", "mkv"),
                Q("Audio only — sound, no video (.opus)", "opus")
            };
            RecordFormatCombo.SelectedValue = "mp4";

            CameraFacingCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("Back camera", "back"),
                Q("Front camera", "front"),
                Q("External camera", "external"),
                Q("Let scrcpy choose", "auto")
            };
            CameraFacingCombo.SelectedValue = "back";

            CameraSizeCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("Automatic (best)", ""),
                Q("1920 × 1080 (Full HD)", "1920x1080"),
                Q("1280 × 720 (HD)", "1280x720"),
                Q("640 × 480", "640x480")
            };
            CameraSizeCombo.SelectedValue = "";

            CameraFpsCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("Default (30 fps)", ""),
                Q("60 fps", "60"),
                Q("15 fps", "15")
            };
            CameraFpsCombo.SelectedValue = "";

            CameraBitrateCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("Balanced (8 Mbps)", "8M"),
                Q("High quality (16 Mbps)", "16M"),
                Q("Low data (4 Mbps)", "4M")
            };
            CameraBitrateCombo.SelectedValue = "8M";

            VirtualSizeCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("1920 × 1080  ·  Full HD", "1920x1080"),
                Q("1280 × 720  ·  HD", "1280x720"),
                Q("1024 × 768  ·  4:3", "1024x768"),
                Q("Match my phone's screen", "")
            };
            VirtualSizeCombo.SelectedValue = "1920x1080";

            AudioSourceCombo.ItemsSource = new List<ChoiceItem>
            {
                Q("Phone sound (apps, music, videos)", "output"),
                Q("Phone microphone", "mic")
            };
            AudioSourceCombo.SelectedValue = "output";

            VirtualAppCombo.ItemsSource = new List<AppItem>
            {
                new() { Label = "Connect a ready phone to load apps", IsPlaceholder = true }
            };
            VirtualAppCombo.SelectedIndex = 0;
            VirtualAppCombo.IsEnabled = false;

            TaskCombo.ItemsSource = _tasks;
            TaskPreset initial = TaskPreset.Find(_settings.LastTask);
            if (initial.Key == "custom") initial = TaskPreset.Find("mirror");
            _currentTaskKey = initial.Key;
            TaskCombo.SelectedItem = initial;

            PrepareNextRecordingPathInternal();
        }
        finally
        {
            _suppressOptionEvents = false;
            _suppressTaskChange = false;
        }

        _quickInitialized = true;
        ApplyTaskToUi();
    }

    private void PrepareNextRecordingPathInternal()
    {
        string folder = string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder;
        string ext = (RecordFormatCombo.SelectedValue as string) == "mkv" ? ".mkv" : ".mp4";
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = Path.Combine(folder, $"Recording_{stamp}{ext}");
        int suffix = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(folder, $"Recording_{stamp}_{suffix}{ext}");
            suffix++;
        }

        bool old = _suppressOptionEvents;
        _suppressOptionEvents = true;
        RecordPathBox.Text = path;
        _suppressOptionEvents = old;
    }

    private void PrepareNextRecordingPath()
    {
        if (RecordPathBox == null) return;
        PrepareNextRecordingPathInternal();
        RefreshQuickPreview();
    }

    // ============================================================================
    // Task selection
    // ============================================================================
    private void TaskCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_quickInitialized || _suppressTaskChange) return;
        if (TaskCombo.SelectedItem is not TaskPreset task) return;

        if (task.Key == "custom")
        {
            _suppressTaskChange = true;
            TaskCombo.SelectedItem = TaskPreset.Find(_currentTaskKey);
            _suppressTaskChange = false;
            NavigateTo("advanced");
            return;
        }

        if (task.Key == _currentTaskKey) return;

        _currentTaskKey = task.Key;
        _settings.LastTask = task.Key;
        SettingsStore.Save(_settings);
        ApplyTaskToUi();
    }

    private void ApplyTaskToUi()
    {
        TaskPreset task = TaskPreset.Find(_currentTaskKey);
        TaskDescIcon.Text = task.Icon;
        TaskDescText.Text = task.ShortDescription;
        TipTextBlock.Text = task.Tip;
        StartButtonText.Text = string.IsNullOrEmpty(task.StartLabel) ? "Start" : task.StartLabel;

        MirrorOptionsPanel.Visibility = task.Key == "mirror" ? Visibility.Visible : Visibility.Collapsed;
        ViewOptionsPanel.Visibility = task.Key == "view" ? Visibility.Visible : Visibility.Collapsed;
        RecordOptionsPanel.Visibility = task.Key == "record" ? Visibility.Visible : Visibility.Collapsed;
        WifiOptionsPanel.Visibility = task.Key == "wifi" ? Visibility.Visible : Visibility.Collapsed;
        CameraOptionsPanel.Visibility = task.Key == "camera" ? Visibility.Visible : Visibility.Collapsed;
        VirtualOptionsPanel.Visibility = task.Key == "virtual" ? Visibility.Visible : Visibility.Collapsed;
        FpsOptionsPanel.Visibility = task.Key == "fps" ? Visibility.Visible : Visibility.Collapsed;
        AudioOptionsPanel.Visibility = task.Key == "audio" ? Visibility.Visible : Visibility.Collapsed;

        OptionsHintText.Text = task.Key switch
        {
            "mirror" => "These are optional — the recommended settings work for most phones.",
            "view" => "View-only mode is on: the phone window won't respond to clicks or typing.",
            "record" => "Pick where to save, then press Start. You can keep using the phone while it records.",
            "wifi" => "Wireless mirroring stays on your local Wi-Fi network.",
            "camera" => "Choose which camera to view and how sharp the image should be.",
            "virtual" => "Pick a screen size and the app to open. Closing the window closes that virtual screen.",
            "fps" => "Try different quality presets to see which gives you the smoothest picture.",
            "audio" => "Choose whether to hear phone sound or the phone's microphone.",
            _ => ""
        };

        if (task.Key == "record") UpdateRecordFormatUi();
        if (task.Key == "audio") UpdateAudioDupState();
        if (task.Key == "virtual") _ = LoadAppsAsync();

        RefreshQuickPreview();
        UpdateGuideStatus();
    }

    private void OnSelectedDeviceChanged()
    {
        if (_currentTaskKey == "virtual")
        {
            CancelAppLoading();
            _appsLoadedSerial = "";
            _ = LoadAppsAsync();
        }
        RefreshQuickPreview();
    }

    private void CancelAppLoading()
    {
        try { _appsCts?.Cancel(); } catch { }
        _appsCts?.Dispose();
        _appsCts = null;
    }

    // ============================================================================
    // Options -> command
    // ============================================================================
    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (!_quickInitialized || _suppressOptionEvents) return;
        RefreshQuickPreview();
    }

    private void Option_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_quickInitialized || _suppressOptionEvents) return;
        RefreshQuickPreview();
    }

    private void AudioSource_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_quickInitialized || _suppressOptionEvents) return;
        UpdateAudioDupState();
        RefreshQuickPreview();
    }

    private void UpdateAudioDupState()
    {
        bool isMic = (AudioSourceCombo.SelectedValue as string) == "mic";
        AudioDupSwitch.IsEnabled = !isMic;
        if (isMic) AudioDupSwitch.IsChecked = false;
    }

    private void RecordFormat_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_quickInitialized || _suppressOptionEvents) return;
        string format = RecordFormatCombo.SelectedValue as string ?? "mp4";
        string ext = format == "mkv" ? ".mkv" : format == "opus" ? ".opus" : ".mp4";
        string current = RecordPathBox.Text.Trim();
        if (current.Length > 0)
        {
            try
            {
                string full = Path.GetFullPath(current.Trim('"'));
                _suppressOptionEvents = true;
                RecordPathBox.Text = Path.ChangeExtension(full, ext);
                _suppressOptionEvents = false;
            }
            catch
            {
                // Leave a hand-typed path untouched; it will be validated on Start.
            }
        }
        UpdateRecordFormatUi();
        RefreshQuickPreview();
    }

    private void UpdateRecordFormatUi()
    {
        string format = RecordFormatCombo.SelectedValue as string ?? "mp4";
        bool audioOnly = format == "opus";
        RecordQualityField.Visibility = audioOnly ? Visibility.Collapsed : Visibility.Visible;
        RecordAudioOnlyNote.Visibility = audioOnly ? Visibility.Visible : Visibility.Collapsed;
        RecordAudioSwitch.IsEnabled = !audioOnly;
        // Audio-only recording has no window and no control channel, so these switches don't apply.
        RecordAwakeSwitch.IsEnabled = !audioOnly;
        RecordScreenOffSwitch.IsEnabled = !audioOnly;
        RecordShowTapsSwitch.IsEnabled = !audioOnly;
        RecordOnTopSwitch.IsEnabled = !audioOnly;
        RecordFullscreenSwitch.IsEnabled = !audioOnly;
    }

    private void ResetOptions_Click(object sender, RoutedEventArgs e)
    {
        string recommended = string.IsNullOrWhiteSpace(_settings.DefaultQuality) ? CommandBuilder.DefaultQuality : _settings.DefaultQuality;
        _suppressOptionEvents = true;
        try
        {
            switch (_currentTaskKey)
            {
                case "mirror":
                    MirrorQualityCombo.SelectedValue = recommended;
                    MirrorAudioSwitch.IsChecked = true;
                    MirrorAwakeSwitch.IsChecked = true;
                    MirrorScreenOffSwitch.IsChecked = false;
                    MirrorFullscreenSwitch.IsChecked = false;
                    MirrorOnTopSwitch.IsChecked = false;
                    MirrorShowTapsSwitch.IsChecked = false;
                    break;
                case "view":
                    ViewQualityCombo.SelectedValue = recommended;
                    ViewAudioSwitch.IsChecked = true;
                    ViewFullscreenSwitch.IsChecked = false;
                    ViewOnTopSwitch.IsChecked = false;
                    break;
                case "record":
                    RecordFormatCombo.SelectedValue = "mp4";
                    RecordQualityCombo.SelectedValue = recommended;
                    RecordAudioSwitch.IsChecked = true;
                    RecordAwakeSwitch.IsChecked = true;
                    RecordScreenOffSwitch.IsChecked = false;
                    RecordShowTapsSwitch.IsChecked = false;
                    RecordOnTopSwitch.IsChecked = false;
                    RecordFullscreenSwitch.IsChecked = false;
                    PrepareNextRecordingPathInternal();
                    break;
                case "wifi":
                    WifiIpBox.Text = "";
                    WifiQualityCombo.SelectedValue = recommended;
                    WifiAudioSwitch.IsChecked = true;
                    WifiFullscreenSwitch.IsChecked = false;
                    WifiOnTopSwitch.IsChecked = false;
                    break;
                case "camera":
                    CameraFacingCombo.SelectedValue = "back";
                    CameraSizeCombo.SelectedValue = "";
                    CameraFpsCombo.SelectedValue = "";
                    CameraBitrateCombo.SelectedValue = "8M";
                    CameraMicSwitch.IsChecked = true;
                    CameraTorchSwitch.IsChecked = false;
                    CameraOnTopSwitch.IsChecked = false;
                    CameraFullscreenSwitch.IsChecked = false;
                    break;
                case "virtual":
                    VirtualSizeCombo.SelectedValue = "1920x1080";
                    VirtualAwakeSwitch.IsChecked = true;
                    VirtualAudioSwitch.IsChecked = true;
                    VirtualRestartSwitch.IsChecked = false;
                    VirtualOnTopSwitch.IsChecked = false;
                    VirtualFullscreenSwitch.IsChecked = false;
                    if (VirtualAppCombo.Items.Count > 0) VirtualAppCombo.SelectedIndex = 0;
                    break;
                case "fps":
                    FpsQualityCombo.SelectedValue = recommended;
                    FpsAudioSwitch.IsChecked = false;
                    FpsAwakeSwitch.IsChecked = true;
                    FpsOnTopSwitch.IsChecked = false;
                    break;
                case "audio":
                    AudioSourceCombo.SelectedValue = "output";
                    AudioDupSwitch.IsChecked = false;
                    break;
            }
        }
        finally
        {
            _suppressOptionEvents = false;
        }

        if (_currentTaskKey == "record") UpdateRecordFormatUi();
        if (_currentTaskKey == "audio") UpdateAudioDupState();
        RefreshQuickPreview();
    }

    private void SetQuickQualitySelection(string quality)
    {
        _suppressOptionEvents = true;
        try
        {
            foreach (ComboBox combo in new[] { MirrorQualityCombo, ViewQualityCombo, RecordQualityCombo, WifiQualityCombo, FpsQualityCombo })
            {
                combo.SelectedValue = quality;
                if (combo.SelectedValue == null) combo.SelectedValue = CommandBuilder.DefaultQuality;
            }
        }
        finally
        {
            _suppressOptionEvents = false;
        }
        RefreshQuickPreview();
    }

    private SimpleTaskRequest CollectSimpleRequest()
    {
        DeviceInfo dev = SelectedDevice;
        string serial = dev.IsPlaceholder ? "" : dev.Serial;
        string defaultQuality = string.IsNullOrWhiteSpace(_settings.DefaultQuality) ? CommandBuilder.DefaultQuality : _settings.DefaultQuality;

        string Quality(ComboBox combo) => combo.SelectedValue as string ?? defaultQuality;
        static bool On(CheckBox box) => box.IsChecked == true;

        var req = new SimpleTaskRequest
        {
            TaskKey = _currentTaskKey,
            DeviceSerial = serial
        };

        switch (_currentTaskKey)
        {
            case "mirror":
                req.Quality = Quality(MirrorQualityCombo);
                req.Audio = On(MirrorAudioSwitch);
                req.Awake = On(MirrorAwakeSwitch);
                req.ScreenOff = On(MirrorScreenOffSwitch);
                req.Fullscreen = On(MirrorFullscreenSwitch);
                req.AlwaysOnTop = On(MirrorOnTopSwitch);
                req.ShowTaps = On(MirrorShowTapsSwitch);
                break;

            case "view":
                req.Quality = Quality(ViewQualityCombo);
                req.Audio = On(ViewAudioSwitch);
                req.Fullscreen = On(ViewFullscreenSwitch);
                req.AlwaysOnTop = On(ViewOnTopSwitch);
                break;

            case "record":
                req.RecordPath = RecordPathBox.Text.Trim();
                req.RecordFormat = RecordFormatCombo.SelectedValue as string ?? "mp4";
                req.Quality = Quality(RecordQualityCombo);
                req.Audio = On(RecordAudioSwitch);
                if (req.RecordFormat == "opus")
                {
                    // Audio-only recordings run without control or a window, so these don't apply.
                    req.Awake = false;
                    req.ScreenOff = false;
                    req.ShowTaps = false;
                    req.Fullscreen = false;
                    req.AlwaysOnTop = false;
                }
                else
                {
                    req.Awake = On(RecordAwakeSwitch);
                    req.ScreenOff = On(RecordScreenOffSwitch);
                    req.ShowTaps = On(RecordShowTapsSwitch);
                    req.Fullscreen = On(RecordFullscreenSwitch);
                    req.AlwaysOnTop = On(RecordOnTopSwitch);
                }
                break;

            case "wifi":
                req.WifiIp = WifiIpBox.Text.Trim();
                req.Quality = Quality(WifiQualityCombo);
                req.Audio = On(WifiAudioSwitch);
                req.Fullscreen = On(WifiFullscreenSwitch);
                req.AlwaysOnTop = On(WifiOnTopSwitch);
                break;

            case "camera":
                req.CameraFacing = CameraFacingCombo.SelectedValue as string ?? "back";
                req.CameraSize = CameraSizeCombo.SelectedValue as string ?? "";
                req.CameraFps = CameraFpsCombo.SelectedValue as string ?? "";
                req.CameraBitrate = CameraBitrateCombo.SelectedValue as string ?? "8M";
                req.CameraTorch = On(CameraTorchSwitch);
                req.CameraMic = On(CameraMicSwitch);
                req.Fullscreen = On(CameraFullscreenSwitch);
                req.AlwaysOnTop = On(CameraOnTopSwitch);
                break;

            case "virtual":
                req.VirtualSize = VirtualSizeCombo.SelectedValue as string ?? "1920x1080";
                req.VirtualApp = (VirtualAppCombo.SelectedItem as AppItem)?.Package ?? "";
                req.VirtualRestart = On(VirtualRestartSwitch);
                req.VirtualKeepActive = On(VirtualAwakeSwitch);
                req.VirtualAudio = On(VirtualAudioSwitch);
                req.Fullscreen = On(VirtualFullscreenSwitch);
                req.AlwaysOnTop = On(VirtualOnTopSwitch);
                break;

            case "fps":
                req.Quality = Quality(FpsQualityCombo);
                req.Audio = On(FpsAudioSwitch);
                req.Awake = On(FpsAwakeSwitch);
                req.AlwaysOnTop = On(FpsOnTopSwitch);
                break;

            case "audio":
                req.AudioSource = AudioSourceCombo.SelectedValue as string ?? "output";
                req.AudioDup = req.AudioSource == "output" && On(AudioDupSwitch);
                break;
        }

        return req;
    }

    private void RefreshQuickPreview()
    {
        if (!_quickInitialized) return;
        BuildResult result = CommandBuilder.BuildSimple(CollectSimpleRequest());
        _quickPreview = result.FullCommand;
        SessionCommandText.Text = _quickPreview;
    }

    private void ShowCommand_Click(object sender, RoutedEventArgs e)
    {
        bool show = SessionCommandPanel.Visibility != Visibility.Visible;
        SessionCommandPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ShowCommandButton.Content = show ? "Hide command" : "Show command";
    }

    // ============================================================================
    // Recording path
    // ============================================================================
    private void BrowseRecord_Click(object sender, RoutedEventArgs e)
    {
        string format = RecordFormatCombo.SelectedValue as string ?? "mp4";
        string ext = format == "mkv" ? ".mkv" : format == "opus" ? ".opus" : ".mp4";
        string filter = format == "mkv"
            ? "MKV video (*.mkv)|*.mkv|All files (*.*)|*.*"
            : format == "opus"
                ? "Opus audio (*.opus)|*.opus|All files (*.*)|*.*"
                : "MP4 video (*.mp4)|*.mp4|All files (*.*)|*.*";

        string current = RecordPathBox.Text.Trim().Trim('"');
        string initialDir = "";
        try
        {
            if (current.Length > 0) initialDir = Path.GetDirectoryName(Path.GetFullPath(current)) ?? "";
        }
        catch { /* ignore */ }
        if (string.IsNullOrEmpty(initialDir) || !Directory.Exists(initialDir))
        {
            initialDir = string.IsNullOrWhiteSpace(_settings.RecordFolder) ? SettingsStore.DefaultRecordFolder : _settings.RecordFolder;
            try { Directory.CreateDirectory(initialDir); } catch { initialDir = ""; }
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save recording as",
            Filter = filter,
            DefaultExt = ext.TrimStart('.'),
            AddExtension = true,
            OverwritePrompt = true,
            FileName = string.IsNullOrEmpty(current) ? Path.GetFileName(PrepareSuggestedFileName(ext)) : Path.GetFileName(current)
        };
        if (Directory.Exists(initialDir)) dialog.InitialDirectory = initialDir;

        if (dialog.ShowDialog(this) == true)
        {
            _suppressOptionEvents = true;
            RecordPathBox.Text = dialog.FileName;
            _suppressOptionEvents = false;
            RefreshQuickPreview();
        }
    }

    private static string PrepareSuggestedFileName(string ext)
        => $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}{ext}";

    // ============================================================================
    // Virtual display app list
    // ============================================================================
    private async void RefreshApps_Click(object sender, RoutedEventArgs e)
    {
        _appsLoadedSerial = "";
        await LoadAppsAsync(force: true);
    }

    private async Task LoadAppsAsync(bool force = false)
    {
        if (VirtualAppCombo == null) return;

        DeviceInfo dev = SelectedDevice;
        if (dev.IsPlaceholder || !dev.IsReady)
        {
            _appsLoadedSerial = "";
            VirtualAppCombo.ItemsSource = new List<AppItem>
            {
                new() { Label = "Connect a ready phone to load apps", IsPlaceholder = true }
            };
            VirtualAppCombo.SelectedIndex = 0;
            VirtualAppCombo.IsEnabled = false;
            VirtualAppHint.Text = "Connect a ready phone first. You can still press Start to open an empty second screen.";
            return;
        }

        string serial = dev.Serial;
        if (!force && _appsLoadedSerial == serial && VirtualAppCombo.Items.Count > 1)
            return;

        CancelAppLoading();
        var cts = new CancellationTokenSource();
        _appsCts = cts;

        RefreshAppsButton.IsEnabled = false;
        VirtualAppCombo.IsEnabled = false;
        VirtualAppCombo.ItemsSource = new List<AppItem>
        {
            new() { Label = "Loading apps from your phone…", IsPlaceholder = true }
        };
        VirtualAppCombo.SelectedIndex = 0;
        VirtualAppHint.Text = "Loading installed apps…";

        try
        {
            string args = $"-s {CommandBuilder.QuoteSerial(serial)} --list-apps";
            var result = await _scrcpy.RunScrcpyAsync(args, 25000);
            if (cts.IsCancellationRequested || !ReferenceEquals(_appsCts, cts)) return;

            List<AppItem> parsed = ParseApps(result.Output + "\n" + result.Error);
            var items = new List<AppItem>
            {
                new() { Label = "No app — show virtual home screen", IsPlaceholder = true, Package = "" }
            };
            items.AddRange(parsed.Where(a => !a.IsSystem));
            items.AddRange(parsed.Where(a => a.IsSystem));

            VirtualAppCombo.ItemsSource = items;
            VirtualAppCombo.SelectedIndex = 0;
            VirtualAppCombo.IsEnabled = true;
            _appsLoadedSerial = serial;
            VirtualAppHint.Text = parsed.Count > 0
                ? "Pick any installed app. If the second screen stays empty, choose a different app."
                : "Couldn't read the app list. You can still press Start — if a home screen appears, open an app there.";
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_appsCts, cts))
            {
                VirtualAppCombo.ItemsSource = new List<AppItem>
                {
                    new() { Label = "No app — show virtual home screen", IsPlaceholder = true, Package = "" }
                };
                VirtualAppCombo.SelectedIndex = 0;
                VirtualAppCombo.IsEnabled = true;
                VirtualAppHint.Text = "Couldn't read the app list. You can still press Start to open the second screen.";
                AppendLog("Couldn't load the app list: " + ex.Message);
            }
        }
        finally
        {
            if (ReferenceEquals(_appsCts, cts))
            {
                _appsCts = null;
                RefreshAppsButton.IsEnabled = true;
                cts.Dispose();
            }
        }
    }

    private static List<AppItem> ParseApps(string output)
    {
        var apps = new List<AppItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (string raw in (output ?? "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            for (int pass = 0; pass < 3; pass++)
            {
                if (line.StartsWith("[server]", StringComparison.OrdinalIgnoreCase))
                {
                    line = line[8..].TrimStart();
                    continue;
                }
                var prefix = Regex.Match(line, @"^(INFO|DEBUG|WARN|ERROR|VERBOSE):\s*", RegexOptions.IgnoreCase);
                if (prefix.Success)
                {
                    line = line[prefix.Length..];
                    continue;
                }
                break;
            }

            bool system = line.StartsWith("* ", StringComparison.Ordinal);
            bool user = line.StartsWith("- ", StringComparison.Ordinal);
            if (!system && !user) continue;

            string rest = line[2..].Trim();
            var match = Regex.Match(rest, @"^(.+?)\s+([A-Za-z][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)+)$");
            if (!match.Success) continue;

            string label = match.Groups[1].Value.Trim();
            string package = match.Groups[2].Value;
            if (label.Length == 0 || package.Length == 0 || !seen.Add(package)) continue;

            apps.Add(new AppItem { Label = label, Package = package, IsSystem = system });
        }

        return apps
            .OrderBy(a => a.IsSystem)
            .ThenBy(a => a.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // ============================================================================
    // Starting a Quick Start session
    // ============================================================================
    private async Task StartQuickSessionAsync()
    {
        if (_state is SessionState.Running or SessionState.Stopping) return;

        if (!_scrcpy.IsValid)
        {
            ShowSessionError("Scrcpy wasn't found",
                "Scrcpy Studio can't find scrcpy.exe. Open Settings and choose the folder that contains scrcpy.exe, adb.exe and scrcpy-server.",
                "settings", "Open settings");
            return;
        }

        DeviceInfo dev = SelectedDevice;
        SimpleTaskRequest req = CollectSimpleRequest();
        BuildResult result = CommandBuilder.BuildSimple(req);
        bool usesWifiAddress = _currentTaskKey == "wifi" && !string.IsNullOrWhiteSpace(req.WifiIp);

        if (!usesWifiAddress)
        {
            if (dev.IsPlaceholder)
            {
                ShowSessionError("No phone detected",
                    "Plug your phone in with a USB cable, unlock it and make sure USB debugging is turned on. Then press Refresh in Step 1 — the Setup Guide has a 2-minute walkthrough.",
                    "guide", "Open setup guide");
                return;
            }
            if (dev.State == "unauthorized")
            {
                ShowSessionError("Your phone needs permission",
                    "Unlock your phone and tap Allow on the “Allow USB debugging?” popup. Tick “Always allow” so it won't ask again, then press Start.",
                    "guide", "Show me how");
                return;
            }
            if (!dev.IsReady)
            {
                ShowSessionError(dev.StatusTitle, dev.StatusDetail, "guide", "Troubleshooting tips");
                return;
            }
        }

        if (result.Error != null)
        {
            ShowSessionError("Check your options", result.Error);
            return;
        }

        if (result.IsRecording && !string.IsNullOrEmpty(result.RecordPath))
        {
            string? dir = Path.GetDirectoryName(result.RecordPath);
            try
            {
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                ShowSessionError("Can't save the recording",
                    $"Scrcpy Studio couldn't create the recordings folder ({ex.Message}). Choose another location in Step 3 and try again.");
                return;
            }

            if (File.Exists(result.RecordPath))
            {
                var answer = MessageBox.Show(this,
                    $"A file named “{Path.GetFileName(result.RecordPath)}” already exists.\n\nReplace it with the new recording?",
                    "Replace existing recording?", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }
        }

        await Task.CompletedTask;
        StartProcess(result.Arguments, _currentTaskKey, result.HasWindow, result.RecordPath, result.IsAudioOnlyRecording, result.FullCommand);
    }
}
