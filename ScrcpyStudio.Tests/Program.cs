using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScrcpyStudio.Models;
using ScrcpyStudio.Services;

namespace ScrcpyStudio.Tests;

internal static class Program
{
    private const string ScrcpyDir = @"D:\AITools\scrcpy-win64-v5.2";
    private static int _failures;
    private static int _passes;

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        RunCatalogTests();
        RunSimpleBuilderTests();
        RunAdvancedBuilderTests();
        WriteCommands(Path.Combine(AppContext.BaseDirectory, "commands.tsv"));

        if (!args.Contains("--no-ui"))
        {
            string shots = args.FirstOrDefault(a => a.StartsWith("--shots=", StringComparison.Ordinal))?[8..]
                           ?? Path.Combine(AppContext.BaseDirectory, "shots");
            RunUiHarness(shots);
        }

        Console.WriteLine();
        Console.WriteLine($"Passed: {_passes}   Failed: {_failures}");
        Console.WriteLine(_failures == 0 ? "ALL TESTS PASSED" : "SOME TESTS FAILED");
        return _failures == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------------
    // Assertions
    // ------------------------------------------------------------------------
    private static void Check(bool condition, string name, string? detail = null)
    {
        if (condition)
        {
            _passes++;
            Console.WriteLine("  ok   " + name);
        }
        else
        {
            _failures++;
            Console.WriteLine("  FAIL " + name + (detail != null ? "  -> " + detail : ""));
        }
    }

    private static void Eq(string actual, string expected, string name)
        => Check(actual == expected, name, $"expected [{expected}] but got [{actual}]");

    private static void Has(string haystack, string needle, string name)
        => Check(haystack.Contains(needle, StringComparison.Ordinal), name, $"missing [{needle}] in [{haystack}]");

    private static void NotHas(string haystack, string needle, string name)
        => Check(!haystack.Contains(needle, StringComparison.Ordinal), name, $"unexpected [{needle}] in [{haystack}]");

    private static void Section(string title)
    {
        Console.WriteLine();
        Console.WriteLine("== " + title + " ==");
    }

    // ------------------------------------------------------------------------
    // 1. Option catalog vs real scrcpy --help
    // ------------------------------------------------------------------------
    private static HashSet<string> LoadHelpFlags()
    {
        var flags = new HashSet<string>(StringComparer.Ordinal);
        // The real help output is captured by run-tests.sh (scrcpy.exe --help) because the
        // sandboxed test host is not allowed to spawn external processes.
        string helpFile = Path.Combine(AppContext.BaseDirectory, "scrcpy_help.txt");
        if (!File.Exists(helpFile)) helpFile = Path.Combine(Path.GetTempPath(), "scrcpy_help.txt");
        if (!File.Exists(helpFile))
            throw new FileNotFoundException("scrcpy --help capture not found; run tests via run-tests.sh", helpFile);
        string output = File.ReadAllText(helpFile);
        foreach (Match m in Regex.Matches(output, @"--[a-z0-9][a-z0-9-]*"))
            flags.Add(m.Value);
        return flags;
    }

    private static string? LeadingFlag(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        Match m = Regex.Match(token.Trim(), @"^(-{1,2}[A-Za-z0-9][A-Za-z0-9-]*)");
        return m.Success ? m.Value : null;
    }

    private static void RunCatalogTests()
    {
        Section("Option catalog vs scrcpy --help");
        HashSet<string> helpFlags = LoadHelpFlags();
        Check(helpFlags.Count > 80, $"help lists many flags ({helpFlags.Count})");
        Check(helpFlags.Contains("--max-size") && helpFlags.Contains("--new-display"), "help contains expected flags");

        var used = new SortedSet<string>(StringComparer.Ordinal);
        foreach (OptionDef f in OptionCatalog.AllFields)
        {
            if (f.Kind == OptionFieldKind.Flag)
            {
                Add(used, f.Flag, f.Id);
            }
            else if (f.Kind == OptionFieldKind.Choice)
            {
                Check(f.Choices.Count > 0, $"choice field '{f.Id}' has choices");
                Check(f.Choices.Count == 0 || f.Choices[0].Value == "", $"choice field '{f.Id}' default is first (empty)");
                foreach (OptionChoice c in f.Choices)
                    if (c.Value.Length > 0) Add(used, c.Value, f.Id);
            }
            else
            {
                if (f.ArgTemplate.Length > 0) Add(used, f.ArgTemplate, f.Id);
                if (f.EmptyArg.Length > 0) Add(used, f.EmptyArg, f.Id);
            }
        }

        var missing = used.Where(flag => !helpFlags.Contains(flag)).ToList();
        Check(missing.Count == 0, $"all {used.Count} catalog flags exist in scrcpy 5.2 --help", string.Join(", ", missing));

        var ids = OptionCatalog.AllFields.Select(f => f.Id).ToList();
        Check(ids.Count == ids.Distinct().Count(), $"option ids are unique ({ids.Count} fields in {OptionCatalog.Groups.Count} groups)");
        Check(OptionCatalog.Groups.Count == 9, "9 option groups");

        var defaults = OptionCatalog.CreateDefaults();
        Check(defaults.Count == ids.Count, "CreateDefaults covers every field");

        // Every template must be well-formed: no stray braces after formatting.
        var badTemplates = OptionCatalog.AllFields
            .Where(f => f.Kind == OptionFieldKind.Text && f.ArgTemplate.Length > 0)
            .Where(f => CommandBuilder.FormatTextArg(f.ArgTemplate, "VALUE").Contains('{') || CommandBuilder.FormatTextArg(f.ArgTemplate, "VALUE").Contains('}'))
            .Select(f => f.Id + " -> " + CommandBuilder.FormatTextArg(f.ArgTemplate, "VALUE"))
            .ToList();
        Check(badTemplates.Count == 0, "all text arg templates format cleanly", string.Join("; ", badTemplates));
    }

    private static void Add(SortedSet<string> set, string token, string id)
    {
        string? flag = LeadingFlag(token);
        if (flag == null)
            Check(false, $"field '{id}' references a flag", $"bad token [{token}]");
        else
            set.Add(flag);
    }

    // ------------------------------------------------------------------------
    // 2. Quick Start command builder
    // ------------------------------------------------------------------------
    private static void RunSimpleBuilderTests()
    {
        Section("BuildSimple");

        var mirror = new SimpleTaskRequest { TaskKey = "mirror", DeviceSerial = "ABC123", Quality = "balanced", Audio = true, Awake = true };
        Eq(CommandBuilder.BuildSimple(mirror).Arguments, "-s ABC123 --max-size=1600 --video-bit-rate=8M --stay-awake", "mirror defaults");

        var mirrorAll = new SimpleTaskRequest
        {
            TaskKey = "mirror", DeviceSerial = "ABC123", Quality = "smooth", Audio = false, Awake = false,
            ScreenOff = true, Fullscreen = true, AlwaysOnTop = true, ShowTaps = true
        };
        string m = CommandBuilder.BuildSimple(mirrorAll).Arguments;
        Eq(m, "-s ABC123 --max-size=1280 --video-bit-rate=4M --max-fps=60 --no-audio --turn-screen-off --fullscreen --always-on-top --show-touches", "mirror all toggles");

        var view = new SimpleTaskRequest { TaskKey = "view", DeviceSerial = "ABC123", Quality = "original", Audio = true, Awake = false };
        string v = CommandBuilder.BuildSimple(view).Arguments;
        Has(v, "--no-control", "view has --no-control");
        NotHas(v, "--max-size", "original quality has no size limit");

        // View-only mode must never emit control-dependent flags (scrcpy rejects them).
        var viewControlFlags = new SimpleTaskRequest
        {
            TaskKey = "view", DeviceSerial = "ABC123", Quality = "original", Audio = true,
            Awake = true, ScreenOff = true, ShowTaps = true, Fullscreen = true, AlwaysOnTop = true
        };
        string vcf = CommandBuilder.BuildSimple(viewControlFlags).Arguments;
        Eq(vcf, "-s ABC123 --no-control --fullscreen --always-on-top", "view ignores stay-awake/screen-off/show-touches");

        // Recording
        var rec = new SimpleTaskRequest
        {
            TaskKey = "record", DeviceSerial = "ABC123", Quality = "balanced",
            RecordPath = @"C:\Users\Sam\Videos\My Clip", RecordFormat = "mp4", Audio = true, Awake = true
        };
        BuildResult r = CommandBuilder.BuildSimple(rec);
        Check(r.Error == null, "record mp4 has no error", r.Error);
        Eq(r.RecordPath ?? "", @"C:\Users\Sam\Videos\My Clip.mp4", "record path gets .mp4");
        Has(r.Arguments, "--record=\"C:\\Users\\Sam\\Videos\\My Clip.mp4\"", "record path with spaces is quoted");
        Check(r.IsRecording && !r.IsAudioOnlyRecording && r.HasWindow, "record mp4 flags");
        Has(r.Arguments, "--stay-awake", "record keeps awake");

        var recMkv = new SimpleTaskRequest { TaskKey = "record", DeviceSerial = "ABC123", RecordPath = @"C:\Temp\clip.mp4", RecordFormat = "mkv", Awake = false };
        BuildResult rm = CommandBuilder.BuildSimple(recMkv);
        Eq(rm.RecordPath ?? "", @"C:\Temp\clip.mkv", "record format overrides extension");

        var recOpus = new SimpleTaskRequest { TaskKey = "record", DeviceSerial = "ABC123", RecordPath = @"C:\Temp\voice", RecordFormat = "opus", Awake = false };
        BuildResult ro = CommandBuilder.BuildSimple(recOpus);
        Check(ro.IsAudioOnlyRecording && !ro.HasWindow, "opus recording is audio-only, no window");
        Has(ro.Arguments, "--no-video --no-control --record=C:\\Temp\\voice.opus", "opus recording args");

        // Audio-only recording must drop window/control toggles even if the UI had them switched on.
        var recOpusToggles = new SimpleTaskRequest
        {
            TaskKey = "record", DeviceSerial = "ABC123", RecordPath = @"C:\Temp\voice", RecordFormat = "opus",
            Awake = true, ScreenOff = true, ShowTaps = true, Fullscreen = true, AlwaysOnTop = true, Audio = true
        };
        Eq(CommandBuilder.BuildSimple(recOpusToggles).Arguments, "-s ABC123 --no-video --no-control --record=C:\\Temp\\voice.opus", "opus recording ignores window/control toggles");

        var recEmpty = new SimpleTaskRequest { TaskKey = "record", DeviceSerial = "ABC123", RecordPath = "  " };
        Check(CommandBuilder.BuildSimple(recEmpty).Error != null, "record without path returns error");

        // Wi-Fi
        var wifiIp = new SimpleTaskRequest { TaskKey = "wifi", DeviceSerial = "ABC123", WifiIp = "192.168.1.42", Quality = "balanced", Audio = true };
        string wi = CommandBuilder.BuildSimple(wifiIp).Arguments;
        Has(wi, "--tcpip=192.168.1.42:5555", "wifi IP gets default port");
        NotHas(wi, "-s ", "wifi with IP does not pass -s");

        var wifiForce = new SimpleTaskRequest { TaskKey = "wifi", WifiIp = "+192.168.1.42:5556", Quality = "balanced", Audio = true };
        Has(CommandBuilder.BuildSimple(wifiForce).Arguments, "--tcpip=+192.168.1.42:5556", "wifi force reconnect keeps + and port");

        var wifiBad = new SimpleTaskRequest { TaskKey = "wifi", WifiIp = "not an ip!", Quality = "balanced", Audio = true };
        Check(CommandBuilder.BuildSimple(wifiBad).Error != null, "wifi invalid address returns error");

        var wifiAuto = new SimpleTaskRequest { TaskKey = "wifi", DeviceSerial = "ABC123", WifiIp = "", Quality = "balanced", Audio = true };
        Eq(CommandBuilder.BuildSimple(wifiAuto).Arguments, "-s ABC123 --tcpip --max-size=1600 --video-bit-rate=8M", "wifi with blank IP uses --tcpip auto-detect");

        Check(CommandBuilder.NormalizeWifiAddress(" 192.168.0.7 ", out _) == "192.168.0.7:5555", "NormalizeWifiAddress trims and adds port");
        Check(CommandBuilder.NormalizeWifiAddress("phone.local:5560", out _) == "phone.local:5560", "NormalizeWifiAddress accepts hostname");
        Check(CommandBuilder.NormalizeWifiAddress("192.168.1.5:99999", out _) == null, "NormalizeWifiAddress rejects bad port");
        Check(CommandBuilder.NormalizeWifiAddress("", out _) == null, "NormalizeWifiAddress rejects empty");

        // Camera
        var cam = new SimpleTaskRequest
        {
            TaskKey = "camera", DeviceSerial = "ABC123", CameraFacing = "back", CameraSize = "1920x1080",
            CameraFps = "60", CameraBitrate = "16M", CameraTorch = true, CameraMic = false
        };
        string c = CommandBuilder.BuildSimple(cam).Arguments;
        Eq(c, "-s ABC123 --video-source=camera --camera-facing=back --camera-size=1920x1080 --camera-fps=60 --video-bit-rate=16M --camera-torch --no-audio", "camera args");

        var camAuto = new SimpleTaskRequest { TaskKey = "camera", DeviceSerial = "ABC123", CameraFacing = "auto", CameraSize = "", CameraFps = "", CameraBitrate = "8M", CameraMic = true };
        string ca = CommandBuilder.BuildSimple(camAuto).Arguments;
        Eq(ca, "-s ABC123 --video-source=camera", "camera auto defaults omit extra flags");

        // Virtual display
        var virt = new SimpleTaskRequest
        {
            TaskKey = "virtual", DeviceSerial = "ABC123", VirtualSize = "1920x1080", VirtualApp = "com.android.settings",
            VirtualRestart = true, VirtualKeepActive = true, VirtualAudio = true
        };
        Eq(CommandBuilder.BuildSimple(virt).Arguments, "-s ABC123 --new-display=1920x1080 --start-app=+com.android.settings --keep-active", "virtual display args");

        var virt2 = new SimpleTaskRequest { TaskKey = "virtual", DeviceSerial = "ABC123", VirtualSize = "", VirtualApp = "+com.app", VirtualRestart = true, VirtualKeepActive = false, VirtualAudio = false };
        Eq(CommandBuilder.BuildSimple(virt2).Arguments, "-s ABC123 --new-display --start-app=+com.app --no-audio", "virtual display match-screen args");

        // FPS
        var fps = new SimpleTaskRequest { TaskKey = "fps", DeviceSerial = "ABC123", Quality = "low", Audio = false, Awake = true };
        string f = CommandBuilder.BuildSimple(fps).Arguments;
        Has(f, "--print-fps", "fps task prints fps");
        Has(f, "--max-size=1024 --video-bit-rate=2M --max-fps=30", "fps low quality args");

        // Audio only
        var audio = new SimpleTaskRequest { TaskKey = "audio", DeviceSerial = "ABC123", AudioSource = "output", AudioDup = false };
        BuildResult a = CommandBuilder.BuildSimple(audio);
        Eq(a.Arguments, "-s ABC123 --no-video --no-control --audio-buffer=200", "audio only args");
        Check(!a.HasWindow, "audio only has no window");

        var audioDup = new SimpleTaskRequest { TaskKey = "audio", DeviceSerial = "ABC123", AudioSource = "output", AudioDup = true };
        Has(CommandBuilder.BuildSimple(audioDup).Arguments, "--audio-dup", "audio dup flag");

        var audioMic = new SimpleTaskRequest { TaskKey = "audio", DeviceSerial = "ABC123", AudioSource = "mic", AudioDup = true };
        string am = CommandBuilder.BuildSimple(audioMic).Arguments;
        Has(am, "--audio-source=mic", "mic source flag");
        NotHas(am, "--audio-dup", "mic ignores audio-dup");

        // Every simple command uses only flags known to scrcpy
        HashSet<string> helpFlags = LoadHelpFlags();
        var unknown = new List<string>();
        foreach (string cmd in new[] { m, v, r.Arguments, rm.Arguments, ro.Arguments, wi, c, ca, CommandBuilder.BuildSimple(virt).Arguments, CommandBuilder.BuildSimple(virt2).Arguments, f, a.Arguments, CommandBuilder.BuildSimple(audioDup).Arguments, am })
        {
            foreach (string token in Tokenize(cmd))
            {
                string? flag = LeadingFlag(token);
                if (flag != null && flag.StartsWith("--", StringComparison.Ordinal) && !helpFlags.Contains(flag))
                    unknown.Add(flag);
            }
        }
        Check(unknown.Count == 0, "all flags emitted by BuildSimple exist in scrcpy --help", string.Join(", ", unknown.Distinct()));
    }

    private static IEnumerable<string> Tokenize(string arguments)
    {
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        foreach (char ch in arguments)
        {
            if (ch == '"') { inQuotes = !inQuotes; continue; }
            if (ch == ' ' && !inQuotes)
            {
                if (current.Length > 0) { yield return current.ToString(); current.Clear(); }
                continue;
            }
            current.Append(ch);
        }
        if (current.Length > 0) yield return current.ToString();
    }

    // ------------------------------------------------------------------------
    // 3. Advanced command builder
    // ------------------------------------------------------------------------
    private static void RunAdvancedBuilderTests()
    {
        Section("BuildAdvanced");

        Dictionary<string, object> def = OptionCatalog.CreateDefaults();
        AdvancedBuildResult r = CommandBuilder.BuildAdvanced(def, "ABC123");
        Check(r.Error == null && r.Warning == null, "defaults have no error/warning", r.Error ?? r.Warning);
        Eq(r.Arguments, "-s ABC123", "defaults only select device");
        Eq(r.FullCommand, "scrcpy.exe -s ABC123", "FullCommand prefixes exe");
        Check(r.HasWindow, "defaults have window");

        Dictionary<string, object> noSerial = OptionCatalog.CreateDefaults();
        Eq(CommandBuilder.BuildAdvanced(noSerial, null).Arguments, "", "no serial and no options -> empty args");

        // tcpip with address suppresses -s
        Dictionary<string, object> tcp = OptionCatalog.CreateDefaults();
        tcp["tcpip"] = "--tcpip=192.168.1.42:5555";
        string t = CommandBuilder.BuildAdvanced(tcp, "ABC123").Arguments;
        Eq(t, "--tcpip=192.168.1.42:5555", "tcpip with address replaces -s");
        Check(CommandBuilder.AdvancedUsesTcpipWithAddress(tcp), "AdvancedUsesTcpipWithAddress true for --tcpip=addr");

        Dictionary<string, object> tcpAuto = OptionCatalog.CreateDefaults();
        tcpAuto["tcpip"] = "--tcpip";
        Eq(CommandBuilder.BuildAdvanced(tcpAuto, "ABC123").Arguments, "-s ABC123 --tcpip", "tcpip auto still passes -s");

        // Numeric validation
        Dictionary<string, object> badNum = OptionCatalog.CreateDefaults();
        badNum["max-size"] = "abc";
        Check(CommandBuilder.BuildAdvanced(badNum, "ABC123").Error != null, "non-numeric max-size is rejected");

        Dictionary<string, object> zeroNum = OptionCatalog.CreateDefaults();
        zeroNum["max-size"] = "0";
        Check(CommandBuilder.BuildAdvanced(zeroNum, "ABC123").Error == null, "zero max-size is accepted (means full resolution)");

        Dictionary<string, object> negNum = OptionCatalog.CreateDefaults();
        negNum["max-size"] = "-5";
        Check(CommandBuilder.BuildAdvanced(negNum, "ABC123").Error != null, "negative max-size is rejected");

        Dictionary<string, object> goodNum = OptionCatalog.CreateDefaults();
        goodNum["max-size"] = "1024";
        goodNum["max-fps"] = "60";
        goodNum["window-title"] = "My Phone";
        goodNum["video-codec"] = "--video-codec=h265";
        goodNum["always-on-top"] = true;
        string g = CommandBuilder.BuildAdvanced(goodNum, "ABC123").Arguments;
        Eq(g, "-s ABC123 --video-codec=h265 --max-size=1024 --max-fps=60 --always-on-top --window-title=\"My Phone\"", "advanced mix of text/choice/flag");

        // Cross checks
        Dictionary<string, object> camConflict = OptionCatalog.CreateDefaults();
        camConflict["video-source"] = "--video-source=camera";
        camConflict["camera-facing"] = "--camera-facing=back";
        camConflict["camera-id"] = "0";
        Check(CommandBuilder.BuildAdvanced(camConflict, "ABC123").Error != null, "camera-facing + camera-id rejected");

        Dictionary<string, object> camBoth = OptionCatalog.CreateDefaults();
        camBoth["video-source"] = "--video-source=camera";
        camBoth["camera-size"] = "1920x1080";
        camBoth["max-size"] = "1024";
        Check(CommandBuilder.BuildAdvanced(camBoth, "ABC123").Error != null, "camera-size + max-size rejected");

        Dictionary<string, object> highSpeed = OptionCatalog.CreateDefaults();
        highSpeed["video-source"] = "--video-source=camera";
        highSpeed["camera-high-speed"] = true;
        Check(CommandBuilder.BuildAdvanced(highSpeed, "ABC123").Error != null, "high-speed without fps rejected");
        highSpeed["camera-fps"] = "240";
        Check(CommandBuilder.BuildAdvanced(highSpeed, "ABC123").Error == null, "high-speed with fps accepted");

        // Semantic rules verified against the real scrcpy 5.2 binary
        Dictionary<string, object> camNoSource = OptionCatalog.CreateDefaults();
        camNoSource["camera-torch"] = true;
        Check(CommandBuilder.BuildAdvanced(camNoSource, "ABC123").Error != null, "camera option without camera source rejected");

        Dictionary<string, object> vdCamera = OptionCatalog.CreateDefaults();
        vdCamera["video-source"] = "--video-source=camera";
        vdCamera["new-display"] = "--new-display=1920x1080";
        Check(CommandBuilder.BuildAdvanced(vdCamera, "ABC123").Error != null, "new-display + camera source rejected");

        Dictionary<string, object> vdNoVideo = OptionCatalog.CreateDefaults();
        vdNoVideo["new-display"] = "--new-display=1920x1080";
        vdNoVideo["no-video"] = true;
        Check(CommandBuilder.BuildAdvanced(vdNoVideo, "ABC123").Error != null, "new-display + no-video rejected");

        Dictionary<string, object> vdDisplayId = OptionCatalog.CreateDefaults();
        vdDisplayId["new-display"] = "--new-display=1920x1080";
        vdDisplayId["display-id"] = "1";
        Check(CommandBuilder.BuildAdvanced(vdDisplayId, "ABC123").Error != null, "new-display + display-id rejected");

        Dictionary<string, object> noControlAwake = OptionCatalog.CreateDefaults();
        noControlAwake["no-control"] = true;
        noControlAwake["stay-awake"] = true;
        Check(CommandBuilder.BuildAdvanced(noControlAwake, "ABC123").Error != null, "no-control + stay-awake rejected");
        noControlAwake["stay-awake"] = false;
        noControlAwake["turn-screen-off"] = true;
        Check(CommandBuilder.BuildAdvanced(noControlAwake, "ABC123").Error != null, "no-control + turn-screen-off rejected");
        noControlAwake["turn-screen-off"] = false;
        noControlAwake["show-touches"] = true;
        Check(CommandBuilder.BuildAdvanced(noControlAwake, "ABC123").Error != null, "no-control + show-touches rejected");

        Dictionary<string, object> dupNoAudio = OptionCatalog.CreateDefaults();
        dupNoAudio["audio-dup"] = true;
        dupNoAudio["no-audio"] = true;
        Check(CommandBuilder.BuildAdvanced(dupNoAudio, "ABC123").Error != null, "audio-dup + no-audio rejected");

        Dictionary<string, object> otgRec = OptionCatalog.CreateDefaults();
        otgRec["otg"] = true;
        otgRec["record"] = @"C:\Temp\clip.mp4";
        Check(CommandBuilder.BuildAdvanced(otgRec, "ABC123").Error != null, "otg + record rejected");

        Dictionary<string, object> otgAwake = OptionCatalog.CreateDefaults();
        otgAwake["otg"] = true;
        otgAwake["stay-awake"] = true;
        Check(CommandBuilder.BuildAdvanced(otgAwake, "ABC123").Error != null, "otg + stay-awake rejected");

        Dictionary<string, object> validCamera = OptionCatalog.CreateDefaults();
        validCamera["video-source"] = "--video-source=camera";
        validCamera["camera-facing"] = "--camera-facing=back";
        validCamera["camera-fps"] = "60";
        validCamera["camera-torch"] = true;
        validCamera["no-audio"] = true;
        AdvancedBuildResult vc = CommandBuilder.BuildAdvanced(validCamera, "ABC123");
        Check(vc.Error == null, "valid camera-only combo accepted", vc.Error);

        Dictionary<string, object> validVd = OptionCatalog.CreateDefaults();
        validVd["new-display"] = "--new-display=1920x1080";
        validVd["flex-display"] = true;
        validVd["start-app"] = "com.android.settings";
        validVd["keep-active"] = true;
        AdvancedBuildResult vv = CommandBuilder.BuildAdvanced(validVd, "ABC123");
        Check(vv.Error == null, "valid virtual-display combo accepted", vv.Error);

        // Recording
        Dictionary<string, object> recNoExt = OptionCatalog.CreateDefaults();
        recNoExt["record"] = @"C:\Temp\clip";
        Check(CommandBuilder.BuildAdvanced(recNoExt, "ABC123").Error != null, "record without extension or format rejected");

        Dictionary<string, object> recFmt = OptionCatalog.CreateDefaults();
        recFmt["record"] = @"C:\Temp\clip";
        recFmt["record-format"] = "--record-format=mkv";
        AdvancedBuildResult rf = CommandBuilder.BuildAdvanced(recFmt, "ABC123");
        Check(rf.Error == null, "record with format accepted", rf.Error);
        Eq(rf.RecordPath ?? "", @"C:\Temp\clip.mkv", "record format appends extension to RecordPath");
        Has(rf.Arguments, "--record=C:\\Temp\\clip --record-format=mkv", "record args with format");

        Dictionary<string, object> recNoWin = OptionCatalog.CreateDefaults();
        recNoWin["record"] = @"C:\Temp\clip.mp4";
        recNoWin["no-window"] = true;
        AdvancedBuildResult rn = CommandBuilder.BuildAdvanced(recNoWin, "ABC123");
        Check(rn.Error == null && rn.Warning != null && !rn.HasWindow, "no-window recording warns and has no window", rn.Warning);

        Dictionary<string, object> dupMic = OptionCatalog.CreateDefaults();
        dupMic["audio-dup"] = true;
        dupMic["audio-source"] = "--audio-source=mic";
        Check(CommandBuilder.BuildAdvanced(dupMic, "ABC123").Warning != null, "audio-dup with mic warns");

        Dictionary<string, object> otg = OptionCatalog.CreateDefaults();
        otg["otg"] = true;
        AdvancedBuildResult o = CommandBuilder.BuildAdvanced(otg, "ABC123");
        Check(!o.HasWindow && o.Error == null, "otg has no window");

        // QuoteValue / FormatTextArg
        Eq(CommandBuilder.QuoteValue(@"C:\a b\c.mp4"), "\"C:\\a b\\c.mp4\"", "QuoteValue quotes spaces");
        Eq(CommandBuilder.QuoteValue("plain"), "plain", "QuoteValue leaves simple value");
        Eq(CommandBuilder.FormatTextArg("--push-target={0}", @"C:\My Folder"), "--push-target=\"C:\\My Folder\"", "FormatTextArg quotes");
        Eq(CommandBuilder.FormatTextArg("--record={0}", @"C:\Temp\clip.mp4"), "--record=C:\\Temp\\clip.mp4", "FormatTextArg without spaces");
    }

    // ------------------------------------------------------------------------
    // 4. Emit generated commands for validation against the real scrcpy.exe
    //    (executed by run-tests.sh because the sandbox blocks child processes here)
    // ------------------------------------------------------------------------
    private static void WriteCommands(string file)
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "scrcpy-studio-tests");
        Directory.CreateDirectory(tmpDir);
        string tmpMp4 = Path.Combine(tmpDir, "test-recording.mp4");
        string tmpMkv = Path.Combine(tmpDir, "test-recording.mkv");

        var commands = new List<(string Name, string Args)>
        {
            ("mirror", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "mirror", DeviceSerial = "ABC123", Quality = "balanced", Audio = true, Awake = true }).Arguments),
            ("mirror-all", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "mirror", DeviceSerial = "ABC123", Quality = "smooth", Audio = false, Awake = false, ScreenOff = true, Fullscreen = true, AlwaysOnTop = true, ShowTaps = true }).Arguments),
            ("view", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "view", DeviceSerial = "ABC123", Quality = "low", Audio = true, Awake = true }).Arguments),
            ("record", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "record", DeviceSerial = "ABC123", Quality = "balanced", RecordPath = tmpMp4, RecordFormat = "mp4", Audio = true, Awake = true }).Arguments),
            ("record-opus", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "record", DeviceSerial = "ABC123", RecordPath = Path.Combine(tmpDir, "voice"), RecordFormat = "opus", Awake = false }).Arguments),
            ("camera", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "camera", DeviceSerial = "ABC123", CameraFacing = "front", CameraSize = "1280x720", CameraFps = "30", CameraBitrate = "4M", CameraMic = true }).Arguments),
            ("virtual", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "virtual", DeviceSerial = "ABC123", VirtualSize = "1920x1080", VirtualApp = "com.android.settings", VirtualKeepActive = true, VirtualAudio = true }).Arguments),
            ("fps", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "fps", DeviceSerial = "ABC123", Quality = "low", Audio = true, Awake = true }).Arguments),
            ("audio", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "audio", DeviceSerial = "ABC123", AudioSource = "output" }).Arguments),
            ("audio-mic", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "audio", DeviceSerial = "ABC123", AudioSource = "mic" }).Arguments),
            ("wifi-auto", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "wifi", DeviceSerial = "ABC123", Quality = "balanced", Audio = true }).Arguments)
        };

        Dictionary<string, object> adv = OptionCatalog.CreateDefaults();
        adv["video-codec"] = "--video-codec=h265";
        adv["max-size"] = "1280";
        adv["max-fps"] = "60";
        adv["hwdec"] = "--hwdec=auto";
        adv["window-title"] = "My Phone";
        adv["always-on-top"] = true;
        adv["audio-codec"] = "--audio-codec=aac";
        adv["record"] = tmpMkv;
        adv["record-format"] = "--record-format=mkv";
        adv["time-limit"] = "5";
        commands.Add(("advanced-mix", CommandBuilder.BuildAdvanced(adv, "ABC123").Arguments));

        commands.Add(("view-toggles-ignored", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "view", DeviceSerial = "ABC123", Quality = "original", Audio = true, Awake = true, ScreenOff = true, ShowTaps = true }).Arguments));
        commands.Add(("record-opus-toggles-ignored", CommandBuilder.BuildSimple(new SimpleTaskRequest { TaskKey = "record", DeviceSerial = "ABC123", RecordPath = Path.Combine(tmpDir, "voice"), RecordFormat = "opus", Awake = true, ScreenOff = true, ShowTaps = true }).Arguments));

        Dictionary<string, object> adv2 = OptionCatalog.CreateDefaults();
        adv2["video-source"] = "--video-source=camera";
        adv2["camera-facing"] = "--camera-facing=back";
        adv2["camera-fps"] = "60";
        adv2["camera-torch"] = true;
        adv2["no-audio"] = true;
        commands.Add(("advanced-camera", CommandBuilder.BuildAdvanced(adv2, "ABC123").Arguments));

        Dictionary<string, object> adv2b = OptionCatalog.CreateDefaults();
        adv2b["new-display"] = "--new-display=1920x1080";
        adv2b["flex-display"] = true;
        adv2b["start-app"] = "com.android.settings";
        adv2b["keep-active"] = true;
        commands.Add(("advanced-virtual", CommandBuilder.BuildAdvanced(adv2b, "ABC123").Arguments));

        Dictionary<string, object> adv3 = OptionCatalog.CreateDefaults();
        adv3["record"] = @"C:\Temp\clip";
        adv3["record-format"] = "--record-format=mkv";
        adv3["audio-dup"] = true;
        adv3["window-x"] = "100";
        adv3["window-y"] = "-50";
        adv3["push-target"] = "/sdcard/My Folder";
        commands.Add(("advanced-record-path", CommandBuilder.BuildAdvanced(adv3, "ABC123").Arguments));

        // Each line: name <TAB> shell-quoted arguments (so spaces inside values survive bash).
        File.WriteAllLines(file, commands.Select(c => c.Name + "\t" + string.Join(" ", Tokenize(c.Args).Select(BashQuote))), new System.Text.UTF8Encoding(false));
        Console.WriteLine($"Wrote {commands.Count} commands for real-scrcpy validation to {file}");
    }

    private static string BashQuote(string token) => "'" + token.Replace("'", "'\\''") + "'";

    // ------------------------------------------------------------------------
    // 5. UI harness: instantiate the real window off-screen and render pages.
    //    No dispatcher pumping and no external processes: everything needed for
    //    the screenshots completes synchronously.
    // ------------------------------------------------------------------------
    private static void RunUiHarness(string outDir)
    {
        Section("UI harness (off-screen render)");
        Directory.CreateDirectory(outDir);

        try
        {
            // Seed settings so the window opens on the Quick Start / mirror task.
            SettingsStore.Save(new AppSettings
            {
                ScrcpyFolder = ScrcpyDir,
                DefaultQuality = "balanced",
                RecordFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Scrcpy Studio"),
                LastTask = "mirror",
                LastDeviceSerial = ""
            });

            var app = new ScrcpyStudio.App();
            app.InitializeComponent();

            var win = new ScrcpyStudio.MainWindow();
            Check(win != null, "MainWindow constructed without errors");

            // Simulate the startup path synchronously (no external processes).
            SetField(win, "_loaded", true);
            Call(win, "SetPage", "quick");

            object scrcpy = GetField(win, "_scrcpy")!;
            MethodInfo trySet = scrcpy.GetType().GetMethod("TrySetFolder")!;
            object?[] setArgs = { ScrcpyDir, null };
            bool folderOk = (bool)trySet.Invoke(scrcpy, setArgs)!;
            Check(folderOk, "TrySetFolder accepts the bundled scrcpy folder", setArgs[1] as string);
            typeof(ScrcpyService).GetField("<Version>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(scrcpy, "5.2");
            typeof(ScrcpyService).GetField("<VersionLine>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(scrcpy, "scrcpy 5.2 <https://github.com/Genymobile/scrcpy>");

            Call(win, "UpdateFolderUi");
            Call(win, "AppendLog", "Scrcpy Studio started. Using scrcpy in " + ScrcpyDir);
            Call(win, "ApplyDevices", new List<DeviceInfo>());

            var taskCombo = Find<ComboBox>(win, "TaskCombo");
            var commandText = Find<TextBox>(win, "SessionCommandText");
            Check(taskCombo.Items.Count == 9, $"task dropdown lists 9 tasks ({taskCombo.Items.Count})");
            Eq(taskCombo.SelectedItem?.ToString(), TaskPreset.Find("mirror")?.ToString(), "mirror task selected by default");

            // Default = mirror
            string mirrorCmd = commandText.Text;
            Has(mirrorCmd, "scrcpy.exe", "mirror preview starts with scrcpy.exe");
            Has(mirrorCmd, "--max-size=1600", "mirror preview uses balanced quality");
            Has(mirrorCmd, "--stay-awake", "mirror preview stays awake");
            NotHas(mirrorCmd, "}", "mirror preview has no stray braces");
            Render(win, Path.Combine(outDir, "01_quick_mirror.png"));

            var settingsText = Find<TextBlock>(win, "SettingsVersionText");
            Has(settingsText.Text, "scrcpy 5.2", "settings shows detected scrcpy version");
            var headerText = Find<TextBlock>(win, "HeaderStatusText");
            Check(headerText.Text.Length > 0, "header status chip has text", headerText.Text);

            // Each task preset updates the preview
            var expectations = new (string Key, string Needle)[]
            {
                ("view", "--no-control"),
                ("record", "--record="),
                ("wifi", "--tcpip"),
                ("camera", "--video-source=camera"),
                ("virtual", "--new-display=1920x1080"),
                ("fps", "--print-fps"),
                ("audio", "--audio-buffer=200")
            };

            int shot = 2;
            foreach ((string key, string needle) in expectations)
            {
                TaskPreset? preset = TaskPreset.Find(key);
                Check(preset != null, $"preset exists: {key}");
                taskCombo.SelectedItem = preset;
                Has(commandText.Text, needle, $"task '{key}' preview contains {needle}");
                NotHas(commandText.Text, "}", $"task '{key}' preview has no stray braces");
                Render(win, Path.Combine(outDir, $"{shot++:00}_quick_{key}.png"));
            }

            // View task must not emit control-dependent flags
            taskCombo.SelectedItem = TaskPreset.Find("view");
            NotHas(commandText.Text, "--stay-awake", "view preview omits --stay-awake");
            NotHas(commandText.Text, "--turn-screen-off", "view preview omits --turn-screen-off");

            // Record: switching the format to opus yields an audio-only command without window/control flags
            taskCombo.SelectedItem = TaskPreset.Find("record");
            var formatCombo = Find<ComboBox>(win, "RecordFormatCombo");
            formatCombo.SelectedValue = "opus";
            Has(commandText.Text, "--no-video --no-control", "opus record preview is audio-only");
            NotHas(commandText.Text, "--stay-awake", "opus record preview omits --stay-awake");
            NotHas(commandText.Text, "--fullscreen", "opus record preview omits window flags");
            Check(Find<CheckBox>(win, "RecordAwakeSwitch").IsEnabled == false, "record toggles are disabled for opus");
            formatCombo.SelectedValue = "mp4";
            Has(commandText.Text, "--record=", "mp4 record preview has --record");
            Check(Find<CheckBox>(win, "RecordAwakeSwitch").IsEnabled, "record toggles re-enabled for mp4");

            // Show command panel
            taskCombo.SelectedItem = TaskPreset.Find("mirror");
            Call(win, "ShowCommand_Click", win, new RoutedEventArgs());
            var cmdPanel = Find<FrameworkElement>(win, "SessionCommandPanel");
            Check(cmdPanel.Visibility == Visibility.Visible, "Show command reveals command panel");
            Render(win, Path.Combine(outDir, "09_quick_show_command.png"));
            Call(win, "ShowCommand_Click", win, new RoutedEventArgs());

            // Advanced page (clean state: nothing has run yet)
            Call(win, "NavigateTo", "advanced");
            var advCmd = Find<TextBox>(win, "AdvancedCommandText");
            Eq(advCmd.Text, "scrcpy.exe", "advanced preview with defaults and no device");
            var advSession = Find<TextBlock>(win, "AdvancedSessionText");
            Has(advSession.Text, "Ready", "advanced idle text invites the user to run");
            Render(win, Path.Combine(outDir, "11_advanced.png"));

            // Simulate editing a few advanced options through the backing dictionary
            var advValues = (Dictionary<string, object>)GetField(win, "_advancedValues")!;
            advValues["max-size"] = "1024";
            advValues["window-title"] = "My Phone";
            advValues["always-on-top"] = true;
            advValues["video-codec"] = "--video-codec=h265";
            Call(win, "RefreshAdvancedPreview");
            Has(advCmd.Text, "--video-codec=h265", "advanced preview reflects choice field");
            Has(advCmd.Text, "--max-size=1024", "advanced preview reflects text field");
            Has(advCmd.Text, "--window-title=\"My Phone\"", "advanced preview quotes text with spaces");
            NotHas(advCmd.Text, "}", "advanced preview has no stray braces");
            Render(win, Path.Combine(outDir, "12_advanced_custom.png"));

            // Invalid value shows an inline error
            advValues["max-size"] = "abc";
            Call(win, "RefreshAdvancedPreview");
            var advMsgPanel = Find<FrameworkElement>(win, "AdvancedMessagePanel");
            var advMsg = Find<TextBlock>(win, "AdvancedMessageText");
            Check(advMsgPanel.Visibility == Visibility.Visible, "advanced invalid value shows message");
            Has(advMsg.Text, "whole number", "advanced error explains the problem");
            Render(win, Path.Combine(outDir, "13_advanced_error.png"));

            // Reset restores defaults
            Call(win, "AdvancedReset_Click", win, new RoutedEventArgs());
            Eq(advCmd.Text, "scrcpy.exe", "advanced reset restores default command");

            // Search filter
            var search = Find<TextBox>(win, "AdvSearchBox");
            search.Text = "camera";
            var advHost = Find<Panel>(win, "AdvancedGroupsHost");
            Check(advHost.Children.Count > 0 && advHost.Children.Count < 9, $"search narrows option groups ({advHost.Children.Count} shown)");
            Render(win, Path.Combine(outDir, "14_advanced_search.png"));
            search.Text = "";
            Check(advHost.Children.Count == 9, $"clearing search shows all 9 groups ({advHost.Children.Count})");

            // Back to Quick Start: Start with no phone -> friendly error, no process launched
            Call(win, "NavigateTo", "quick");
            Call(win, "StartSession_Click", win, new RoutedEventArgs());
            var errPanel = Find<FrameworkElement>(win, "SessionErrorPanel");
            var errText = Find<TextBlock>(win, "SessionErrorText");
            var sessionTitle = Find<TextBlock>(win, "SessionTitleText");
            Check(errPanel.Visibility == Visibility.Visible, "Start without a phone shows friendly error panel");
            Eq(sessionTitle.Text, "No phone detected", "session title explains no phone was detected");
            Has(errText.Text, "USB", "error panel explains what to do");
            Console.WriteLine("       error text: " + errText.Text.Replace("\n", " / "));
            Render(win, Path.Combine(outDir, "10_quick_no_phone_error.png"));

            // Error link navigates to the Setup Guide
            Call(win, "SessionErrorLink_Click", win, new RoutedEventArgs());
            var guidePage = Find<FrameworkElement>(win, "GuidePage");
            Check(guidePage.Visibility == Visibility.Visible, "error link opens the Setup Guide");

            // Other pages
            Call(win, "NavigateTo", "guide");
            Render(win, Path.Combine(outDir, "15_guide.png"));
            if (guidePage is ScrollViewer gs)
            {
                gs.ScrollToVerticalOffset(700);
                Render(win, Path.Combine(outDir, "16_guide_troubleshooting.png"));
                gs.ScrollToVerticalOffset(0);
            }

            Call(win, "NavigateTo", "shortcuts");
            Render(win, Path.Combine(outDir, "17_shortcuts.png"));

            Call(win, "NavigateTo", "settings");
            Render(win, Path.Combine(outDir, "18_settings.png"));
            var settingsFolder = Find<TextBlock>(win, "SettingsFolderText");
            Eq(settingsFolder.Text, ScrcpyDir, "settings shows scrcpy folder path");
            var serverCheck = Find<TextBlock>(win, "SettingsServerCheckText");
            Eq(serverCheck.Text, "Found", "settings file check shows scrcpy-server found");

            // Log drawer
            Call(win, "NavigateTo", "quick");
            Call(win, "OpenLog_Click", win, new RoutedEventArgs());
            var drawer = Find<FrameworkElement>(win, "LogDrawer");
            Check(drawer.Visibility == Visibility.Visible, "log drawer opens");
            var logBox = Find<TextBox>(win, "LogTextBox");
            Has(logBox.Text, "Scrcpy Studio started", "activity log captured the start message");
            Render(win, Path.Combine(outDir, "19_log_drawer.png"));

            // Leave the app in a clean state (mirror task)
            taskCombo.SelectedItem = TaskPreset.Find("mirror");

            Console.WriteLine("       screenshots written to: " + outDir);
        }
        catch (Exception ex)
        {
            _failures++;
            Console.WriteLine("  FAIL UI harness crashed: " + ex);
        }
    }

    private static object? Call(object target, string method, params object?[] args)
    {
        MethodInfo mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                        ?? throw new InvalidOperationException("Method not found: " + method);
        try
        {
            return mi.Invoke(target, args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            throw new Exception($"Method {method} threw: {ex.InnerException}", ex.InnerException);
        }
    }

    private static T Find<T>(Window win, string name) where T : class
        => win.FindName(name) as T ?? throw new InvalidOperationException("Control not found: " + name);

    private static object? GetField(object target, string name)
        => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target);

    private static void SetField(object target, string name, object? value)
    {
        FieldInfo fi = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                       ?? throw new InvalidOperationException("Field not found: " + name);
        fi.SetValue(target, value);
    }

    private static void Render(Window win, string file, int width = 1270, int height = 850)
    {
        var root = (FrameworkElement)win.Content;
        root.Width = width;
        root.Height = height;
        for (int i = 0; i < 3; i++)
        {
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
        }

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using FileStream fs = File.Create(file);
        encoder.Save(fs);
    }
}
