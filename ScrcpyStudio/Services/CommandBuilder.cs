using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using ScrcpyStudio.Models;

namespace ScrcpyStudio.Services;

/// <summary>All choices made on the Quick Start screen.</summary>
public sealed class SimpleTaskRequest
{
    public string TaskKey { get; set; } = "mirror";
    public string DeviceSerial { get; set; } = "";
    public string Quality { get; set; } = "balanced";

    public bool Audio { get; set; } = true;
    public bool Awake { get; set; } = true;
    public bool ScreenOff { get; set; }
    public bool Fullscreen { get; set; }
    public bool AlwaysOnTop { get; set; }
    public bool ShowTaps { get; set; }

    // Recording
    public string RecordPath { get; set; } = "";
    public string RecordFormat { get; set; } = "mp4"; // mp4, mkv, opus (audio only)

    // Wi-Fi
    public string WifiIp { get; set; } = "";

    // Camera
    public string CameraFacing { get; set; } = "back"; // auto, back, front, external
    public string CameraSize { get; set; } = "";
    public string CameraFps { get; set; } = "";
    public string CameraBitrate { get; set; } = "8M";
    public bool CameraTorch { get; set; }
    public bool CameraMic { get; set; } = true;

    // Virtual display
    public string VirtualSize { get; set; } = "1920x1080";
    public string VirtualApp { get; set; } = "";
    public bool VirtualRestart { get; set; }
    public bool VirtualKeepActive { get; set; } = true;
    public bool VirtualAudio { get; set; } = true;

    // Audio only
    public string AudioSource { get; set; } = "output"; // output, mic
    public bool AudioDup { get; set; }
}

public sealed class BuildResult
{
    public string Arguments { get; init; } = "";
    public string? Error { get; init; }
    public string? RecordPath { get; init; }
    public bool IsRecording { get; init; }
    public bool IsAudioOnlyRecording { get; init; }
    public bool HasWindow { get; init; } = true;

    public string FullCommand => string.IsNullOrWhiteSpace(Arguments) ? "scrcpy.exe" : "scrcpy.exe " + Arguments;
}

public sealed class AdvancedBuildResult
{
    public string Arguments { get; init; } = "";
    public string? Error { get; init; }
    public string? Warning { get; init; }
    public string? RecordPath { get; init; }
    public bool IsRecording { get; init; }
    public bool HasWindow { get; init; } = true;

    public string FullCommand => string.IsNullOrWhiteSpace(Arguments) ? "scrcpy.exe" : "scrcpy.exe " + Arguments;
}

/// <summary>Builds scrcpy command lines. Kept free of UI code so it can be tested directly.</summary>
public static class CommandBuilder
{
    public const string DefaultQuality = "balanced";

    public static readonly IReadOnlyList<ChoiceItem> QualityChoices = new List<ChoiceItem>
    {
        new() { Label = "Balanced (recommended)", Value = "balanced" },
        new() { Label = "Best quality", Value = "best" },
        new() { Label = "Smooth & responsive", Value = "smooth" },
        new() { Label = "Low bandwidth", Value = "low" },
        new() { Label = "Original (no limits)", Value = "original" }
    };

    public static IReadOnlyList<string> QualityArgs(string? quality)
    {
        return (quality ?? DefaultQuality) switch
        {
            "best" => new[] { "--video-bit-rate=16M" },
            "smooth" => new[] { "--max-size=1280", "--video-bit-rate=4M", "--max-fps=60" },
            "low" => new[] { "--max-size=1024", "--video-bit-rate=2M", "--max-fps=30" },
            "original" => Array.Empty<string>(),
            _ => new[] { "--max-size=1600", "--video-bit-rate=8M" }
        };
    }

    /// <summary>Quotes a value that may contain spaces, for use after "=" in an argument.</summary>
    public static string QuoteValue(string value)
    {
        string clean = (value ?? "").Replace("\"", "'");
        if (!clean.Any(char.IsWhiteSpace))
            return clean;
        if (clean.EndsWith("\\", StringComparison.Ordinal))
            clean += "\\";
        return "\"" + clean + "\"";
    }

    public static string FormatTextArg(string template, string value)
    {
        int idx = template.IndexOf("{0}", StringComparison.Ordinal);
        if (idx < 0) return template;
        string prefix = template[..idx];
        string suffix = template[(idx + 3)..];
        return prefix + QuoteValue(value.Trim()) + suffix;
    }

    public static string QuoteSerial(string serial)
    {
        serial = (serial ?? "").Trim();
        return serial.Any(char.IsWhiteSpace) ? "\"" + serial.Replace("\"", "") + "\"" : serial;
    }

    public static string? NormalizeWifiAddress(string? input, out string error)
    {
        error = "";
        string value = (input ?? "").Trim();
        if (value.Length == 0)
        {
            error = "Enter the phone's IP address, or leave it blank to auto-detect using USB.";
            return null;
        }

        bool force = value.StartsWith("+", StringComparison.Ordinal);
        if (force) value = value[1..].Trim();

        string host = value;
        string port = "5555";
        int colon = value.LastIndexOf(':');
        if (colon >= 0)
        {
            host = value[..colon];
            port = value[(colon + 1)..];
            if (host.Contains(':') || port.Contains(':'))
            {
                error = "Enter a simple IPv4 address like 192.168.1.42 or 192.168.1.42:5555.";
                return null;
            }
        }

        if (host.Length == 0 || host.Length > 253 ||
            !Regex.IsMatch(host, @"^[A-Za-z0-9]([A-Za-z0-9\-\.]*[A-Za-z0-9])?$"))
        {
            error = "That doesn't look like an IP address. Try something like 192.168.1.42 (or leave it blank to auto-detect).";
            return null;
        }

        if (!int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out int portNumber) ||
            portNumber < 1 || portNumber > 65535)
        {
            error = "The port must be a number between 1 and 65535. The usual port is 5555.";
            return null;
        }

        return (force ? "+" : "") + host + ":" + portNumber.ToString(CultureInfo.InvariantCulture);
    }

    public static BuildResult BuildSimple(SimpleTaskRequest req)
    {
        var args = new List<string>();
        string task = req.TaskKey;
        string? resolvedRecordPath = null;
        bool isRecording = false;
        bool isAudioOnlyRecording = false;
        bool hasWindow = true;

        // Device selection / wireless address
        if (task == "wifi" && !string.IsNullOrWhiteSpace(req.WifiIp))
        {
            string? addr = NormalizeWifiAddress(req.WifiIp, out string wifiError);
            if (addr is null)
                return new BuildResult { Error = wifiError };
            args.Add("--tcpip=" + addr);
        }
        else if (!string.IsNullOrWhiteSpace(req.DeviceSerial))
        {
            args.Add("-s");
            args.Add(QuoteSerial(req.DeviceSerial));
        }

        switch (task)
        {
            case "mirror":
            case "view":
            {
                // View-only mode disables control, and scrcpy rejects stay-awake / screen-off /
                // show-touches without control, so those toggles are only added for mirroring.
                bool control = task != "view";
                if (!control) args.Add("--no-control");
                args.AddRange(QualityArgs(req.Quality));
                if (!req.Audio) args.Add("--no-audio");
                if (control && req.Awake) args.Add("--stay-awake");
                if (control && req.ScreenOff) args.Add("--turn-screen-off");
                if (req.Fullscreen) args.Add("--fullscreen");
                if (req.AlwaysOnTop) args.Add("--always-on-top");
                if (control && req.ShowTaps) args.Add("--show-touches");
                break;
            }
            case "record":
            {
                string format = string.IsNullOrWhiteSpace(req.RecordFormat) ? "mp4" : req.RecordFormat.ToLowerInvariant();
                if (format != "mp4" && format != "mkv" && format != "opus")
                    return new BuildResult { Error = "Choose MP4, MKV or audio-only." };

                string rawPath = (req.RecordPath ?? "").Trim().Trim('"');
                if (rawPath.Length == 0)
                    return new BuildResult { Error = "Choose where to save the recording first." };

                string ext = format == "mkv" ? ".mkv" : format == "opus" ? ".opus" : ".mp4";
                string path;
                try
                {
                    path = Path.GetFullPath(rawPath);
                    if (!string.Equals(Path.GetExtension(path), ext, StringComparison.OrdinalIgnoreCase))
                        path = Path.ChangeExtension(path, ext);
                }
                catch
                {
                    return new BuildResult { Error = "That recording location doesn't look like a valid file path. Choose another folder." };
                }
                resolvedRecordPath = path;
                isRecording = true;
                isAudioOnlyRecording = format == "opus";

                if (format == "opus")
                {
                    // Audio-only: no video, no control channel and no window, so window/control
                    // options (stay-awake, screen-off, fullscreen, ...) must not be passed.
                    hasWindow = false;
                    args.Add("--no-video");
                    args.Add("--no-control");
                    args.Add("--record=" + QuoteValue(path));
                }
                else
                {
                    args.AddRange(QualityArgs(req.Quality));
                    args.Add("--record=" + QuoteValue(path));
                    if (!req.Audio) args.Add("--no-audio");
                    if (req.Awake) args.Add("--stay-awake");
                    if (req.ScreenOff) args.Add("--turn-screen-off");
                    if (req.Fullscreen) args.Add("--fullscreen");
                    if (req.AlwaysOnTop) args.Add("--always-on-top");
                    if (req.ShowTaps) args.Add("--show-touches");
                }
                break;
            }
            case "wifi":
            {
                // With no address typed, "--tcpip" (no value) tells scrcpy to switch the
                // USB-connected phone to wireless automatically.
                if (string.IsNullOrWhiteSpace(req.WifiIp)) args.Add("--tcpip");
                args.AddRange(QualityArgs(req.Quality));
                if (!req.Audio) args.Add("--no-audio");
                if (req.Fullscreen) args.Add("--fullscreen");
                if (req.AlwaysOnTop) args.Add("--always-on-top");
                break;
            }
            case "camera":
            {
                args.Add("--video-source=camera");
                if (!string.IsNullOrWhiteSpace(req.CameraFacing) && req.CameraFacing != "auto")
                    args.Add("--camera-facing=" + req.CameraFacing);
                if (!string.IsNullOrWhiteSpace(req.CameraSize))
                    args.Add("--camera-size=" + req.CameraSize.Trim());
                if (!string.IsNullOrWhiteSpace(req.CameraFps))
                    args.Add("--camera-fps=" + req.CameraFps.Trim());
                if (!string.IsNullOrWhiteSpace(req.CameraBitrate) && req.CameraBitrate != "8M")
                    args.Add("--video-bit-rate=" + req.CameraBitrate.Trim());
                if (req.CameraTorch) args.Add("--camera-torch");
                if (!req.CameraMic) args.Add("--no-audio");
                if (req.Fullscreen) args.Add("--fullscreen");
                if (req.AlwaysOnTop) args.Add("--always-on-top");
                break;
            }
            case "virtual":
            {
                args.Add(string.IsNullOrWhiteSpace(req.VirtualSize) ? "--new-display" : "--new-display=" + req.VirtualSize.Trim());
                if (!string.IsNullOrWhiteSpace(req.VirtualApp))
                {
                    string app = req.VirtualApp.Trim();
                    if (req.VirtualRestart && !app.StartsWith("+", StringComparison.Ordinal) && !app.StartsWith("?", StringComparison.Ordinal))
                        app = "+" + app;
                    args.Add("--start-app=" + QuoteValue(app));
                }
                if (req.VirtualKeepActive) args.Add("--keep-active");
                if (!req.VirtualAudio) args.Add("--no-audio");
                if (req.Fullscreen) args.Add("--fullscreen");
                if (req.AlwaysOnTop) args.Add("--always-on-top");
                break;
            }
            case "fps":
            {
                args.AddRange(QualityArgs(req.Quality));
                args.Add("--print-fps");
                if (!req.Audio) args.Add("--no-audio");
                if (req.Awake) args.Add("--stay-awake");
                if (req.AlwaysOnTop) args.Add("--always-on-top");
                break;
            }
            case "audio":
            {
                hasWindow = false;
                args.Add("--no-video");
                args.Add("--no-control");
                args.Add("--audio-buffer=200");
                if (req.AudioSource == "mic")
                {
                    args.Add("--audio-source=mic");
                }
                else if (req.AudioDup)
                {
                    args.Add("--audio-dup");
                }
                break;
            }
            default:
                return new BuildResult { Error = "Unknown task." };
        }

        return new BuildResult
        {
            Arguments = string.Join(" ", args),
            RecordPath = resolvedRecordPath,
            IsRecording = isRecording,
            IsAudioOnlyRecording = isAudioOnlyRecording,
            HasWindow = hasWindow
        };
    }

    public static bool AdvancedUsesTcpipWithAddress(IReadOnlyDictionary<string, object> values)
    {
        return values.TryGetValue("tcpip", out object? v) &&
               v is string s &&
               s.StartsWith("--tcpip=", StringComparison.Ordinal);
    }

    public static AdvancedBuildResult BuildAdvanced(IReadOnlyDictionary<string, object> values, string? serial)
    {
        var args = new List<string>();
        bool tcpipWithAddress = AdvancedUsesTcpipWithAddress(values);

        if (!string.IsNullOrWhiteSpace(serial) && !tcpipWithAddress)
        {
            args.Add("-s");
            args.Add(QuoteSerial(serial));
        }

        string recordRaw = "";
        string recordFormat = "";

        foreach (OptionGroup group in OptionCatalog.Groups)
        {
            foreach (OptionDef field in group.Fields)
            {
                values.TryGetValue(field.Id, out object? raw);
                switch (field.Kind)
                {
                    case OptionFieldKind.Flag:
                    {
                        if (raw is bool b && b) args.Add(field.Flag);
                        break;
                    }
                    case OptionFieldKind.Choice:
                    {
                        string val = raw as string ?? "";
                        if (!string.IsNullOrEmpty(val)) args.Add(val);
                        if (field.Id == "record-format" && !string.IsNullOrEmpty(val))
                            recordFormat = val.Replace("--record-format=", "");
                        break;
                    }
                    case OptionFieldKind.Text:
                    {
                        string textValue = (raw as string ?? "").Trim();
                        if (textValue.Length == 0)
                        {
                            if (!string.IsNullOrEmpty(field.EmptyArg)) args.Add(field.EmptyArg);
                            continue;
                        }

                        if (field.IsInteger)
                        {
                            if (!int.TryParse(textValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                                return new AdvancedBuildResult { Error = $"“{field.Label}” must be a whole number." };
                            if (number < field.Min || number > field.Max)
                            {
                                string range = field.Max == int.MaxValue ? $"{field.Min} or more" : $"between {field.Min} and {field.Max}";
                                return new AdvancedBuildResult { Error = $"“{field.Label}” must be {range}." };
                            }
                        }

                        if (field.Id == "record") recordRaw = textValue;
                        args.Add(FormatTextArg(field.ArgTemplate, textValue));
                        break;
                    }
                }
            }
        }

        // Friendly cross-option checks for combinations scrcpy rejects.
        bool flag(string id) => values.TryGetValue(id, out object? v) && v is bool b && b;
        string text(string id) => values.TryGetValue(id, out object? v) ? (v as string ?? "").Trim() : "";

        bool cameraFacingSet = text("camera-facing").Length > 0;
        bool cameraIdSet = text("camera-id").Length > 0;
        bool cameraSizeSet = text("camera-size").Length > 0;
        bool maxSizeSet = text("max-size").Length > 0;
        bool cameraArSet = text("camera-ar").Length > 0;

        if (cameraFacingSet && cameraIdSet)
            return new AdvancedBuildResult { Error = "Choose either “Camera facing” or “Camera ID”, not both. A camera ID already selects a specific camera." };
        if (cameraSizeSet && maxSizeSet)
            return new AdvancedBuildResult { Error = "“Camera size” can't be combined with “Maximum size”. Use one or the other." };
        if (cameraSizeSet && cameraArSet)
            return new AdvancedBuildResult { Error = "“Camera size” can't be combined with “Camera aspect ratio”. Use one or the other." };
        if (flag("camera-high-speed") && text("camera-fps").Length == 0)
            return new AdvancedBuildResult { Error = "High-speed camera mode needs an explicit “Camera frame rate” (for example 240)." };

        // Camera-only options require the camera video source.
        string videoSource = text("video-source");
        bool cameraSource = videoSource == "--video-source=camera";
        bool anyCameraOption = cameraFacingSet || cameraIdSet || cameraSizeSet || cameraArSet ||
                               text("camera-fps").Length > 0 || text("camera-zoom").Length > 0 ||
                               flag("camera-torch") || flag("camera-high-speed");
        if (anyCameraOption && !cameraSource)
            return new AdvancedBuildResult { Error = "Camera options only work when “Video source” is set to “Camera”. Either switch the video source to Camera or clear the camera settings." };

        // Virtual display rules.
        bool newDisplay = text("new-display").Length > 0;
        if (newDisplay && cameraSource)
            return new AdvancedBuildResult { Error = "A virtual display can't be combined with the camera video source. Use “Video source: Phone screen” or remove the virtual display." };
        if (newDisplay && flag("no-video"))
            return new AdvancedBuildResult { Error = "A virtual display needs video, so it can't be combined with “Disable video”. Remove one of them." };
        if (newDisplay && text("display-id").Length > 0)
            return new AdvancedBuildResult { Error = "Choose either “Display ID” or a “New virtual display”, not both." };

        // Options that scrcpy only allows while control is enabled.
        if (flag("no-control"))
        {
            if (flag("stay-awake"))
                return new AdvancedBuildResult { Error = "“Keep phone awake” needs control, so it can't be combined with “View only (disable control)”." };
            if (flag("turn-screen-off"))
                return new AdvancedBuildResult { Error = "“Turn phone screen off” needs control, so it can't be combined with “View only (disable control)”." };
            if (flag("show-touches"))
                return new AdvancedBuildResult { Error = "“Show physical touches” needs control, so it can't be combined with “View only (disable control)”." };
        }

        bool hasRecord = recordRaw.Length > 0;
        string? resolvedRecordPath = null;
        string? warning = null;

        if (hasRecord)
        {
            string? ext = Path.GetExtension(recordRaw);
            if (string.IsNullOrEmpty(ext) && recordFormat.Length == 0)
                return new AdvancedBuildResult { Error = "Add a file extension to the recording file (for example .mp4) or choose a “Recording format”." };

            try
            {
                string path = Path.GetFullPath(recordRaw);
                if (string.IsNullOrEmpty(Path.GetExtension(path)) && recordFormat.Length > 0)
                    path += "." + recordFormat;
                resolvedRecordPath = path;
            }
            catch
            {
                return new AdvancedBuildResult { Error = "The recording file path doesn't look valid." };
            }

            bool noWindow = flag("no-window") || flag("no-video") || flag("no-video-playback") || flag("no-playback");
            if (noWindow)
                warning = "No-window recording: pressing Stop early may leave the video unfinished. Let it finish on its own, or use the “Record my phone screen” task instead.";
        }

        if (flag("audio-dup") && flag("no-audio"))
            return new AdvancedBuildResult { Error = "“Keep playing sound on the phone too” (audio-dup) needs audio. Turn off “Disable audio” or clear audio-dup." };

        if (flag("audio-dup"))
        {
            string src = text("audio-source");
            if (src.Length > 0 && src != "--audio-source=playback")
                warning = "“Keep playing sound on the phone too” (audio-dup) is designed for playback audio. Check your Audio source.";
        }

        if (flag("otg"))
        {
            if (hasRecord)
                return new AdvancedBuildResult { Error = "OTG mode can't record. Turn off “Record to file” or OTG mode." };
            if (flag("stay-awake"))
                return new AdvancedBuildResult { Error = "OTG mode can't keep the phone awake. Turn off “Keep phone awake” or OTG mode." };
            if (text("video-source").Length > 0)
                warning = "OTG mode disables mirroring and video/audio capture, so “Video source” won't have any effect.";
        }

        if (warning == null && flag("print-fps") && (flag("no-video") || flag("no-video-playback") || flag("no-playback") || flag("no-window")))
            warning = "“Show FPS counter” has no effect without video playback.";

        bool hasWindow = !(flag("no-window") || flag("no-video") || flag("no-video-playback") || flag("no-playback") || flag("otg"));

        return new AdvancedBuildResult
        {
            Arguments = string.Join(" ", args),
            Warning = warning,
            RecordPath = resolvedRecordPath,
            IsRecording = hasRecord,
            HasWindow = hasWindow
        };
    }
}
