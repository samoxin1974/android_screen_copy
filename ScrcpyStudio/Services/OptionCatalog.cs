namespace ScrcpyStudio.Services;

public enum OptionFieldKind
{
    Flag,
    Text,
    Choice
}

public sealed class OptionChoice
{
    public string Label { get; init; } = "";
    /// <summary>The complete argument fragment, or empty for "use scrcpy's default".</summary>
    public string Value { get; init; } = "";
    public override string ToString() => Label;
}

public sealed class OptionDef
{
    public string Id { get; init; } = "";
    public string Group { get; init; } = "";
    public string Label { get; init; } = "";
    public string Help { get; init; } = "";
    public OptionFieldKind Kind { get; init; }

    // Flag
    public string Flag { get; init; } = "";

    // Text
    public string ArgTemplate { get; init; } = "";
    public string EmptyArg { get; init; } = "";
    public string Placeholder { get; init; } = "";
    public bool IsInteger { get; init; }
    public int Min { get; init; } = int.MinValue;
    public int Max { get; init; } = int.MaxValue;
    public bool BrowseFile { get; init; }

    // Choice
    public IReadOnlyList<OptionChoice> Choices { get; init; } = Array.Empty<OptionChoice>();
}

public sealed class OptionGroup
{
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string Icon { get; init; } = "";
    public IReadOnlyList<OptionDef> Fields { get; init; } = Array.Empty<OptionDef>();
}

/// <summary>
/// Every functional scrcpy 5.2 command-line switch, grouped and described in plain English.
/// Aliases (-d, -e, -f, -K, -M, -G, -w, -S, -t, -n, -N, -x, ...) map to the long options below.
/// Linux-only --v4l2-* switches are intentionally omitted; they do not exist on Windows.
/// </summary>
public static class OptionCatalog
{
    private static OptionChoice C(string label, string value = "") => new() { Label = label, Value = value };

    private static OptionDef Flag(string id, string group, string label, string help, string flag) => new()
    {
        Id = id, Group = group, Label = label, Help = help, Kind = OptionFieldKind.Flag, Flag = flag
    };

    private static OptionDef Text(string id, string group, string label, string help, string template,
        string placeholder = "", string emptyArg = "", bool integer = false, int min = int.MinValue, int max = int.MaxValue,
        bool browse = false) => new()
    {
        Id = id, Group = group, Label = label, Help = help, Kind = OptionFieldKind.Text,
        ArgTemplate = template, Placeholder = placeholder, EmptyArg = emptyArg,
        IsInteger = integer, Min = min, Max = max, BrowseFile = browse
    };

    private static OptionDef Choice(string id, string group, string label, string help, params OptionChoice[] choices) => new()
    {
        Id = id, Group = group, Label = label, Help = help, Kind = OptionFieldKind.Choice, Choices = choices
    };

    public static IReadOnlyList<OptionGroup> Groups { get; } = Build();

    public static IEnumerable<OptionDef> AllFields => Groups.SelectMany(g => g.Fields);

    public static Dictionary<string, object> CreateDefaults()
    {
        var values = new Dictionary<string, object>();
        foreach (var field in AllFields)
        {
            values[field.Id] = field.Kind switch
            {
                OptionFieldKind.Flag => false,
                OptionFieldKind.Choice => field.Choices.Count > 0 ? field.Choices[0].Value : "",
                _ => ""
            };
        }
        return values;
    }

    private static IReadOnlyList<OptionGroup> Build()
    {
        const string video = "video";
        const string window = "window";
        const string audio = "audio";
        const string modes = "modes";
        const string controls = "controls";
        const string device = "device";
        const string camera = "camera";
        const string recording = "recording";
        const string virtualDisplay = "virtual";

        var groups = new List<OptionGroup>
        {
            new()
            {
                Key = video, Title = "Video & quality", Icon = "\uE714",
                Subtitle = "Codec, resolution, frame rate and decoding.",
                Fields = new[]
                {
                    Choice("video-source", video, "Video source",
                        "Mirror the phone screen, or capture the phone's camera (Android 12+).",
                        C("Phone screen (default)"), C("Phone camera (Android 12+)", "--video-source=camera")),
                    Choice("video-codec", video, "Video codec",
                        "H.264 is the default and has the lowest latency. H.265 can look better at the same bit rate. AV1 encoders are uncommon on phones.",
                        C("H.264 (default)"), C("H.265 (better quality)", "--video-codec=h265"),
                        C("AV1", "--video-codec=av1"), C("VP8", "--video-codec=vp8"), C("VP9", "--video-codec=vp9")),
                    Text("video-bit-rate", video, "Video bit rate", "Picture quality vs. data use. Default is 8M (8 Mbps). Try 16M for best quality or 4M on weak Wi-Fi. Suffixes K and M are supported.",
                        "--video-bit-rate={0}", "8M"),
                    Text("max-size", video, "Maximum size (pixels)", "Largest width and height of the video. Lower values are faster. Leave blank (or 0) for the phone's full resolution.",
                        "--max-size={0}", "1600", integer: true, min: 0, max: 8192),
                    Text("max-fps", video, "Maximum frame rate", "Cap the capture frame rate. Lower uses less CPU. Officially supported since Android 10, may work on earlier versions.",
                        "--max-fps={0}", "60", integer: true, min: 1, max: 240),
                    Text("video-buffer", video, "Video buffering (ms)", "Adds a delay to smooth out stutter. 0 gives the lowest latency (default); try 50–200 on unstable connections.",
                        "--video-buffer={0}", "50", integer: true, min: 0, max: 5000),
                    Choice("hwdec", video, "Hardware decoding",
                        "How the PC decodes the video. Auto is best for most people. Disable it if the picture is broken or green.",
                        C("Auto (default)"), C("Disabled (software decoding)", "--hwdec=disabled"),
                        C("Direct3D 11 (Windows)", "--hwdec=d3d11va")),
                    Choice("render-driver", video, "Render driver",
                        "Forces a specific SDL renderer. Only change this if the mirror window fails to draw.",
                        C("Auto (default)"), C("Direct3D", "--render-driver=direct3d"), C("Direct3D 11", "--render-driver=direct3d11"),
                        C("Direct3D 12", "--render-driver=direct3d12"), C("OpenGL", "--render-driver=opengl"),
                        C("OpenGL ES 2", "--render-driver=opengles2"), C("Vulkan", "--render-driver=vulkan"),
                        C("GPU", "--render-driver=gpu"), C("Software", "--render-driver=software")),
                    Choice("render-fit", video, "How video fits the window",
                        "Letterbox keeps the phone's proportions and adds bars if needed. Stretched fills the window but distorts. Unscaled shows pixels 1:1.",
                        C("Letterbox (default)"), C("Stretched", "--render-fit=stretched"), C("Unscaled", "--render-fit=unscaled")),
                    Choice("min-size-alignment", video, "Minimum size alignment",
                        "Force video width and height to be multiples of this power-of-two value. Useful for picky encoders.",
                        C("1 (default)"), C("2", "--min-size-alignment=2"), C("4", "--min-size-alignment=4"),
                        C("8", "--min-size-alignment=8"), C("16", "--min-size-alignment=16")),
                    Text("video-encoder", video, "Specific video encoder", "Exact encoder name from the phone. Use the “List encoders” tool to see valid names. Leave blank to let scrcpy choose.",
                        "--video-encoder={0}", "OMX.qcom.video.encoder.avc"),
                    Text("video-codec-options", video, "Video codec options", "Advanced key[:type]=value pairs passed to the phone's video encoder (MediaFormat). Leave blank unless you know you need it.",
                        "--video-codec-options={0}", "key=value,key2=value2"),
                    Flag("no-mipmaps", video, "Disable mipmaps", "Disables automatic mipmap generation used for high-quality downscaling. Only useful if you see rendering problems.", "--no-mipmaps"),
                    Flag("no-downsize-on-error", video, "Don't auto-lower resolution on error", "By default scrcpy retries with a lower definition if MediaCodec fails. Turn this on to disable that retry.", "--no-downsize-on-error"),
                    Flag("ignore-video-encoder-constraints", video, "Ignore encoder capability limits", "Do not consider the encoder capabilities reported by the phone. Useful if those limits are wrong; pair with min-size-alignment.", "--ignore-video-encoder-constraints"),
                    Flag("print-fps", video, "Show FPS counter", "Prints frames per second to the Activity log. Also toggled in the mirror window with MOD+I.", "--print-fps")
                }
            },
            new()
            {
                Key = window, Title = "Window & orientation", Icon = "\uE7F4",
                Subtitle = "Window size, position, look, rotation and cropping.",
                Fields = new[]
                {
                    Flag("fullscreen", window, "Start in fullscreen", "Open the mirror window fullscreen. Toggle later with Alt+F or F11.", "--fullscreen"),
                    Flag("always-on-top", window, "Always on top", "Keep the mirror window above other windows.", "--always-on-top"),
                    Flag("window-borderless", window, "Borderless window", "Remove the title bar and window borders.", "--window-borderless"),
                    Text("window-title", window, "Window title", "Custom title for the mirror window. Default is the phone model.", "--window-title={0}", "My phone"),
                    Text("window-x", window, "Window X position", "Initial horizontal position of the window in pixels.", "--window-x={0}", "100", integer: true, min: -10000, max: 10000),
                    Text("window-y", window, "Window Y position", "Initial vertical position of the window in pixels.", "--window-y={0}", "100", integer: true, min: -10000, max: 10000),
                    Text("window-width", window, "Window width", "Initial window width in pixels. 0 = automatic.", "--window-width={0}", "800", integer: true, min: 0, max: 10000),
                    Text("window-height", window, "Window height", "Initial window height in pixels. 0 = automatic.", "--window-height={0}", "600", integer: true, min: 0, max: 10000),
                    Flag("no-window-aspect-ratio-lock", window, "Allow free window resizing", "By default the window keeps the phone's aspect ratio. Turn this on to resize freely.", "--no-window-aspect-ratio-lock"),
                    Text("background-color", window, "Background colour", "Colour of the padding around the video. Hex code such as #222222 or #567.", "--background-color={0}", "#222222"),
                    Choice("display-orientation", window, "Display orientation",
                        "Initial orientation of the mirror window. The video keeps its natural orientation unless you pick one.",
                        C("Default (0°)"), C("90° clockwise", "--display-orientation=90"), C("180°", "--display-orientation=180"),
                        C("270° clockwise", "--display-orientation=270"), C("Flip horizontally", "--display-orientation=flip0"),
                        C("Flip + 90°", "--display-orientation=flip90"), C("Flip + 180°", "--display-orientation=flip180"),
                        C("Flip + 270°", "--display-orientation=flip270")),
                    Choice("capture-orientation", window, "Capture orientation",
                        "Rotates or flips the video sent by the phone. This also affects recordings. Prefix with @ (options below) to lock it.",
                        C("Default (0°)"), C("90° clockwise", "--capture-orientation=90"), C("180°", "--capture-orientation=180"),
                        C("270° clockwise", "--capture-orientation=270"), C("Flip horizontally", "--capture-orientation=flip0"),
                        C("Flip + 90°", "--capture-orientation=flip90"), C("Flip + 180°", "--capture-orientation=flip180"),
                        C("Flip + 270°", "--capture-orientation=flip270"), C("Lock to initial orientation", "--capture-orientation=@"),
                        C("Locked 0°", "--capture-orientation=@0"), C("Locked 90°", "--capture-orientation=@90"),
                        C("Locked 180°", "--capture-orientation=@180"), C("Locked 270°", "--capture-orientation=@270")),
                    Choice("orientation", window, "Orientation (display + recording)",
                        "Shortcut that sets display and record orientation together. Avoid combining it with the separate orientation options.",
                        C("Default (0°)"), C("90° clockwise", "--orientation=90"), C("180°", "--orientation=180"),
                        C("270° clockwise", "--orientation=270"), C("Flip horizontally", "--orientation=flip0"),
                        C("Flip + 90°", "--orientation=flip90"), C("Flip + 180°", "--orientation=flip180"),
                        C("Flip + 270°", "--orientation=flip270")),
                    Text("angle", window, "Custom angle", "Rotate the video content clockwise by this many degrees. Applied after crop and capture orientation.",
                        "--angle={0}", "23"),
                    Text("crop", window, "Crop the screen", "Mirror only part of the screen as width:height:x:y in the phone's natural orientation (portrait for phones).",
                        "--crop={0}", "1224:1440:0:0"),
                    Flag("disable-screensaver", window, "Prevent PC screensaver", "Stop the Windows screensaver from starting while scrcpy is running.", "--disable-screensaver")
                }
            },
            new()
            {
                Key = audio, Title = "Audio", Icon = "\uE767",
                Subtitle = "Sound source, codec, buffering and playback.",
                Fields = new[]
                {
                    Choice("audio-source", audio, "Audio source",
                        "Phone sound (output) forwards all audio and mutes the phone's speaker. Playback captures app audio (some apps opt out). Microphone captures the phone's mic. Requires Android 11+.",
                        C("Phone sound — output (default)"), C("App playback (some apps opt out)", "--audio-source=playback"),
                        C("Microphone", "--audio-source=mic"), C("Microphone — unprocessed", "--audio-source=mic-unprocessed"),
                        C("Microphone — camcorder", "--audio-source=mic-camcorder"),
                        C("Microphone — voice recognition", "--audio-source=mic-voice-recognition"),
                        C("Microphone — voice communication", "--audio-source=mic-voice-communication"),
                        C("Voice call", "--audio-source=voice-call"), C("Voice call — uplink only", "--audio-source=voice-call-uplink"),
                        C("Voice call — downlink only", "--audio-source=voice-call-downlink"),
                        C("Live performance (mic + playback)", "--audio-source=voice-performance")),
                    Text("audio-bit-rate", audio, "Audio bit rate", "Default 128K. Lower uses less data; higher improves music quality. Not used by the raw codec.",
                        "--audio-bit-rate={0}", "128K"),
                    Choice("audio-codec", audio, "Audio codec",
                        "Opus is the default. If you see “Failed to initialize audio/opus”, try AAC.",
                        C("Opus (default)"), C("AAC", "--audio-codec=aac"), C("FLAC (lossless)", "--audio-codec=flac"), C("RAW (uncompressed)", "--audio-codec=raw")),
                    Text("audio-buffer", audio, "Audio buffering (ms)", "Target audio delay in milliseconds. Default 50. Higher = fewer glitches, more delay; try 200 for watching videos.",
                        "--audio-buffer={0}", "200", integer: true, min: 0, max: 5000),
                    Text("audio-output-buffer", audio, "Audio output buffer (ms)", "SDL audio output buffer. Default 10. Do not change unless sound is robotic or glitchy.",
                        "--audio-output-buffer={0}", "10", integer: true, min: 0, max: 1000),
                    Flag("audio-dup", audio, "Keep playing sound on the phone too", "Captures playback audio while still playing it on the phone (Android 13+). Implies audio-source=playback; some apps opt out.", "--audio-dup"),
                    Text("audio-encoder", audio, "Specific audio encoder", "Exact audio encoder name from the phone. Use the “List encoders” tool to see valid names.",
                        "--audio-encoder={0}", "c2.android.opus.encoder"),
                    Text("audio-codec-options", audio, "Audio codec options", "Advanced key[:type]=value pairs passed to the phone's audio encoder, e.g. flac-compression-level=8.",
                        "--audio-codec-options={0}", "flac-compression-level=8"),
                    Flag("require-audio", audio, "Fail if audio can't be captured", "By default scrcpy continues with video only when audio capture fails. Turn this on to stop with an error instead.", "--require-audio"),
                    Flag("no-audio", audio, "Disable audio completely", "No audio is captured or sent. Also a good fallback if the phone has no working Opus/AAC encoder.", "--no-audio"),
                    Flag("no-audio-playback", audio, "Don't play audio on the PC", "Audio is still captured (useful for recording) but not played through the computer.", "--no-audio-playback")
                }
            },
            new()
            {
                Key = modes, Title = "Modes & playback", Icon = "\uE768",
                Subtitle = "Audio-only, view-only, control-only, recording-only or OTG.",
                Fields = new[]
                {
                    Flag("no-video", modes, "Disable video", "No video is sent. Combine with no-audio for control-only, or leave audio on for audio-only.", "--no-video"),
                    Flag("no-control", modes, "View only (disable control)", "The mirror window ignores mouse clicks, keyboard input and file drops.", "--no-control"),
                    Flag("no-playback", modes, "No playback on the PC", "Disables both video and audio playback. Mostly useful while recording. (You may also want no-control.)", "--no-playback"),
                    Flag("no-video-playback", modes, "No video playback", "Video is captured (for example for recording) but no video is shown on the PC.", "--no-video-playback"),
                    Flag("no-window", modes, "No scrcpy window", "Disables the mirror window and implies no video playback. Useful for background audio or recording.", "--no-window"),
                    Flag("otg", modes, "OTG mode (keyboard/mouse as USB HID)", "Simulates a physical keyboard and mouse over USB. No mirroring and no USB debugging needed. Works only over USB and may need extra drivers on Windows.", "--otg")
                }
            },
            new()
            {
                Key = controls, Title = "Controls & input", Icon = "\uE765",
                Subtitle = "Keyboard, mouse, gamepad, clipboard and shortcuts.",
                Fields = new[]
                {
                    Choice("keyboard", controls, "Keyboard mode",
                        "SDK is the default and works wirelessly. UHID simulates a physical keyboard (supports more characters; set the layout on the phone once). AOA is USB-only.",
                        C("SDK (default)"), C("UHID — physical keyboard simulation", "--keyboard=uhid"),
                        C("AOA — USB-only", "--keyboard=aoa"), C("Disabled", "--keyboard=disabled")),
                    Choice("mouse", controls, "Mouse mode",
                        "SDK is the default. UHID and AOA capture the PC mouse for relative movement; press LAlt or LSuper to release it.",
                        C("SDK (default)"), C("UHID — physical mouse simulation", "--mouse=uhid"),
                        C("AOA — USB-only", "--mouse=aoa"), C("Disabled", "--mouse=disabled")),
                    Choice("gamepad", controls, "Gamepad mode",
                        "How gamepads plugged into the PC are sent to the phone. Disabled by default. AOA only works over USB.",
                        C("Disabled (default)"), C("UHID", "--gamepad=uhid"), C("AOA — USB-only", "--gamepad=aoa")),
                    Text("mouse-bind", controls, "Mouse button bindings",
                        "Four characters for right, middle, 4th and 5th click: + forward, - ignore, b back, h home, s app switch, n notifications. Optional second set after ':' for Shift+click.",
                        "--mouse-bind={0}", "bhsn:++++"),
                    Choice("shortcut-mod", controls, "MOD shortcut key",
                        "The modifier used for shortcuts like MOD+F for fullscreen. Default is left Alt or left Windows key.",
                        C("Left Alt or Left Win (default)"), C("Left Ctrl", "--shortcut-mod=lctrl"), C("Right Ctrl", "--shortcut-mod=rctrl"),
                        C("Left Alt", "--shortcut-mod=lalt"), C("Right Alt", "--shortcut-mod=ralt"),
                        C("Left Windows key", "--shortcut-mod=lsuper"), C("Right Windows key", "--shortcut-mod=rsuper"),
                        C("Left Ctrl or Left Alt", "--shortcut-mod=lctrl,lalt")),
                    Flag("prefer-text", controls, "Send letters as text events", "Helps with special characters in some apps, but can break WASD movement in games.", "--prefer-text"),
                    Flag("raw-key-events", controls, "Send raw key events", "Injects key events for all keys and ignores text events. May help with unusual keyboard layouts.", "--raw-key-events"),
                    Flag("no-key-repeat", controls, "Don't repeat held keys", "Held keys are not forwarded repeatedly.", "--no-key-repeat"),
                    Flag("legacy-paste", controls, "Legacy clipboard paste", "Types clipboard text as key events on Ctrl+V. Workaround for phones that mishandle clipboard paste.", "--legacy-paste"),
                    Flag("no-clipboard-autosync", controls, "Disable automatic clipboard sync", "Stop syncing the PC and phone clipboards automatically.", "--no-clipboard-autosync"),
                    Flag("no-mouse-hover", controls, "Don't forward mouse hover", "Only clicks and drags are sent; moving the mouse without clicking is ignored.", "--no-mouse-hover"),
                    Text("push-target", controls, "File drop target folder", "Folder on the phone where non-APK files are copied when dropped onto the mirror window. APK files are installed instead.",
                        "--push-target={0}", "/sdcard/Download/")
                }
            },
            new()
            {
                Key = device, Title = "Device & connection", Icon = "\uE703",
                Subtitle = "Wireless connection, ports, power, screen and apps.",
                Fields = new[]
                {
                    Choice("tcpip", device, "Wireless (TCP/IP) connection",
                        "Off by default. “Auto-detect” finds the IP and enables TCP/IP using the USB-connected phone. The address choices connect to a phone already listening on Wi-Fi. For any other IP, use the “Connect over Wi-Fi” task on Quick Start.",
                        C("Off (default)"),
                        C("Auto-detect via USB (--tcpip)", "--tcpip"),
                        C("192.168.1.42:5555", "--tcpip=192.168.1.42:5555"),
                        C("192.168.1.42 (default port 5555)", "--tcpip=192.168.1.42"),
                        C("Force reconnect to 192.168.1.42", "--tcpip=+192.168.1.42")),
                    Text("port", device, "Local TCP port", "Port or port range scrcpy uses locally, default 27183:27199.",
                        "--port={0}", "27183:27199"),
                    Flag("force-adb-forward", device, "Force adb forward tunnel", "Do not try adb reverse first; always use adb forward.", "--force-adb-forward"),
                    Text("tunnel-host", device, "Tunnel host", "IP address of the adb tunnel host. Default localhost. Implies force-adb-forward.",
                        "--tunnel-host={0}", "localhost"),
                    Text("tunnel-port", device, "Tunnel port", "TCP port of the adb tunnel to reach the scrcpy server. 0 = not forced (default).",
                        "--tunnel-port={0}", "0", integer: true, min: 0, max: 65535),
                    Flag("stay-awake", device, "Keep phone awake while plugged in", "Stops the phone from sleeping while charging. Has no effect over Wi-Fi.", "--stay-awake"),
                    Flag("keep-active", device, "Keep phone active", "Periodically simulates user activity so the screen does not turn off. Works over Wi-Fi too.", "--keep-active"),
                    Flag("turn-screen-off", device, "Turn phone screen off at start", "Saves battery while mirroring. Press MOD+Shift+O to turn it back on.", "--turn-screen-off"),
                    Flag("show-touches", device, "Show physical touches", "Shows a dot where a finger touches the phone's real screen. Restored on exit.", "--show-touches"),
                    Flag("no-power-on", device, "Don't power on the phone at start", "By default scrcpy wakes the phone when it starts.", "--no-power-on"),
                    Flag("power-off-on-close", device, "Turn phone screen off when closing", "Turns the phone screen off when the scrcpy window closes.", "--power-off-on-close"),
                    Text("screen-off-timeout", device, "Screen-off timeout (seconds)", "Screen-off timeout while scrcpy is running. Restored on exit. Default phone setting is unchanged otherwise.",
                        "--screen-off-timeout={0}", "300", integer: true, min: 0, max: 86400),
                    Flag("no-cleanup", device, "Don't restore phone state on exit", "Leaves the scrcpy server and any changed phone settings in place when scrcpy exits.", "--no-cleanup"),
                    Flag("kill-adb-on-close", device, "Stop adb when scrcpy exits", "Kills the adb server on exit. This also disconnects wireless sessions.", "--kill-adb-on-close"),
                    Text("start-app", device, "Start an app",
                        "Start an app by package name, e.g. org.videolan.vlc. Prefix ? to match by app name (slower), + to force-stop first, or both: +?firefox.",
                        "--start-app={0}", "org.videolan.vlc"),
                    Text("display-id", device, "Display ID", "Mirror a specific display on the phone. Use “List displays” to see available ids.",
                        "--display-id={0}", "0", integer: true, min: 0, max: 100)
                }
            },
            new()
            {
                Key = camera, Title = "Camera", Icon = "\uE722",
                Subtitle = "Capture the phone's camera instead of the screen (Android 12+).",
                Fields = new[]
                {
                    Choice("camera-facing", camera, "Camera facing",
                        "Choose the first camera facing this direction. Do not combine with camera id.",
                        C("First available camera"), C("Back camera", "--camera-facing=back"),
                        C("Front camera", "--camera-facing=front"), C("External camera", "--camera-facing=external")),
                    Text("camera-id", camera, "Camera ID", "Exact camera id from “List cameras”. Cannot be combined with camera facing.",
                        "--camera-id={0}", "0"),
                    Text("camera-size", camera, "Camera capture size", "Explicit capture size, e.g. 1920x1080. Cannot be combined with max-size or camera aspect ratio.",
                        "--camera-size={0}", "1920x1080"),
                    Text("camera-ar", camera, "Camera aspect ratio", "Pick a camera size by aspect ratio: sensor, 16:9, 4:3 or a number like 1.6. Cannot be combined with camera size.",
                        "--camera-ar={0}", "16:9"),
                    Text("camera-fps", camera, "Camera frame rate", "Camera capture frame rate. Default is the phone's 30 fps.",
                        "--camera-fps={0}", "30", integer: true, min: 1, max: 480),
                    Text("camera-zoom", camera, "Initial camera zoom", "Initial zoom factor, e.g. 1.5. Change it live with MOD+Up / MOD+Down.",
                        "--camera-zoom={0}", "1.0"),
                    Flag("camera-torch", camera, "Turn on the flashlight (torch)", "Turns the torch on when the camera starts. Toggle with MOD+T.", "--camera-torch"),
                    Flag("camera-high-speed", camera, "High-speed capture mode", "Restricted to specific sizes and frame rates listed by “List camera sizes” (e.g. 1920x1080 at 240 fps). Requires an explicit camera-fps.", "--camera-high-speed")
                }
            },
            new()
            {
                Key = recording, Title = "Recording", Icon = "\uE74E",
                Subtitle = "Save video and audio while mirroring.",
                Fields = new[]
                {
                    Text("record", recording, "Record to file", "Record the stream to a file while mirroring. The format comes from the extension or record-format. For a friendly file picker use the “Record my phone screen” task.",
                        "--record={0}", @"C:\Users\You\Videos\recording.mp4", browse: true),
                    Choice("record-format", recording, "Recording format",
                        "Force the container format even if the filename has no known extension.",
                        C("From file extension (default)"), C("MP4", "--record-format=mp4"), C("MKV", "--record-format=mkv"),
                        C("M4A", "--record-format=m4a"), C("MKA", "--record-format=mka"), C("OPUS", "--record-format=opus"),
                        C("AAC", "--record-format=aac"), C("FLAC", "--record-format=flac"), C("WAV", "--record-format=wav")),
                    Choice("record-orientation", recording, "Recording orientation",
                        "Rotate the recorded video clockwise. Flipping is not supported for recordings.",
                        C("Default (0°)"), C("90° clockwise", "--record-orientation=90"), C("180°", "--record-orientation=180"),
                        C("270° clockwise", "--record-orientation=270")),
                    Text("time-limit", recording, "Stop after (seconds)", "Automatically stop mirroring or recording after this many seconds.",
                        "--time-limit={0}", "60", integer: true, min: 1, max: 86400)
                }
            },
            new()
            {
                Key = virtualDisplay, Title = "Virtual display", Icon = "\uE70A",
                Subtitle = "Create a separate display for apps, independent of the phone screen.",
                Fields = new[]
                {
                    Choice("new-display", virtualDisplay, "New virtual display",
                        "Off by default. Pick a virtual display size: “Match phone screen” uses the phone's main size and DPI; the others create a fixed WxH display. The display is destroyed on exit.",
                        C("Off (default)"),
                        C("Match phone screen (--new-display)", "--new-display"),
                        C("1920 × 1080 (Full HD)", "--new-display=1920x1080"),
                        C("1280 × 720 (HD)", "--new-display=1280x720"),
                        C("1024 × 768 (4:3)", "--new-display=1024x768"),
                        C("1920 × 1080 at 420 dpi", "--new-display=1920x1080/420"),
                        C("1920 × 1080 at 240 dpi", "--new-display=1920x1080/240")),
                    Text("vd-name", virtualDisplay, "Virtual display name", "Name of the virtual display. Default is “scrcpy”.",
                        "--vd-name={0}", "second-screen"),
                    Flag("vd-desktop-mode", virtualDisplay, "Desktop mode (Android 17+)", "Makes the virtual display eligible for desktop mode on supported devices. Incompatible with no-vd-system-decorations.", "--vd-desktop-mode"),
                    Flag("no-vd-destroy-content", virtualDisplay, "Keep apps alive after closing", "Move running apps to the main display instead of destroying them when the virtual display closes.", "--no-vd-destroy-content"),
                    Flag("no-vd-system-decorations", virtualDisplay, "Hide virtual display decorations", "Disable the virtual display's launcher/system decorations. Without an app started, nothing may be rendered.", "--no-vd-system-decorations"),
                    Choice("display-ime-policy", virtualDisplay, "On-screen keyboard placement",
                        "Where the on-screen keyboard appears for a virtual or secondary display. Local shows it on the mirrored display; fallback uses the main display; hide suppresses it.",
                        C("Default"), C("Local (on this display)", "--display-ime-policy=local"),
                        C("Fallback (main display)", "--display-ime-policy=fallback"), C("Hide", "--display-ime-policy=hide")),
                    Flag("flex-display", virtualDisplay, "Flex display (resize to window)", "Continuously resize the virtual display to match the window. Mainly useful with new-display.", "--flex-display")
                }
            }
        };

        return groups;
    }
}
