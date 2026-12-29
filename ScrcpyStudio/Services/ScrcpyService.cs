using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using ScrcpyStudio.Models;

namespace ScrcpyStudio.Services;

/// <summary>Finds the scrcpy folder and runs short-lived adb / scrcpy helper commands.</summary>
public sealed class ScrcpyService
{
    public string? Folder { get; private set; }
    public string Version { get; private set; } = "";
    public string VersionLine { get; private set; } = "";

    public string ScrcpyExe => Folder is null ? "" : Path.Combine(Folder, "scrcpy.exe");
    public string AdbExe => Folder is null ? "" : Path.Combine(Folder, "adb.exe");
    public string ServerPath => Folder is null ? "" : Path.Combine(Folder, "scrcpy-server");

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Folder) &&
        File.Exists(ScrcpyExe) &&
        File.Exists(AdbExe) &&
        File.Exists(ServerPath);

    public bool HasScrcpyExe => !string.IsNullOrWhiteSpace(Folder) && File.Exists(ScrcpyExe);
    public bool HasAdbExe => !string.IsNullOrWhiteSpace(Folder) && File.Exists(AdbExe);
    public bool HasServer => !string.IsNullOrWhiteSpace(Folder) && File.Exists(ServerPath);

    /// <summary>Checks that a folder contains the files Scrcpy Studio needs.</summary>
    public bool TrySetFolder(string? folder, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(folder))
        {
            error = "Choose the folder that contains scrcpy.exe.";
            return false;
        }

        string cleaned;
        try
        {
            cleaned = Path.GetFullPath(folder.Trim().Trim('"'));
        }
        catch
        {
            error = "That folder path doesn't look valid.";
            return false;
        }

        if (!Directory.Exists(cleaned))
        {
            error = "That folder doesn't exist.";
            return false;
        }

        var missing = new List<string>();
        if (!File.Exists(Path.Combine(cleaned, "scrcpy.exe"))) missing.Add("scrcpy.exe");
        if (!File.Exists(Path.Combine(cleaned, "adb.exe"))) missing.Add("adb.exe");
        if (!File.Exists(Path.Combine(cleaned, "scrcpy-server"))) missing.Add("scrcpy-server");

        if (missing.Count > 0)
        {
            error = $"This doesn't look like a complete scrcpy folder. Missing: {string.Join(", ", missing)}.";
            return false;
        }

        Folder = cleaned;
        Version = "";
        VersionLine = "";
        return true;
    }

    /// <summary>Finds a scrcpy folder from saved settings, the app's own folder, parents, or the known workspace location.</summary>
    public static string? Locate(string? savedFolder)
    {
        var candidates = new List<string>();

        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string full = Path.GetFullPath(path.Trim().Trim('"'));
                if (!candidates.Contains(full, StringComparer.OrdinalIgnoreCase))
                    candidates.Add(full);
            }
            catch
            {
                // ignore invalid candidate
            }
        }

        Add(savedFolder);

        string baseDir = AppContext.BaseDirectory;
        Add(baseDir);
        try
        {
            var dir = new DirectoryInfo(baseDir);
            for (int i = 0; i < 6 && dir?.Parent != null; i++)
            {
                dir = dir.Parent;
                Add(dir.FullName);
            }
        }
        catch
        {
            // ignore
        }

        // The folder where this copy of Scrcpy Studio was built for.
        Add(@"D:\AITools\scrcpy-win64-v5.2");

        foreach (string candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "scrcpy.exe")) &&
                File.Exists(Path.Combine(candidate, "adb.exe")) &&
                File.Exists(Path.Combine(candidate, "scrcpy-server")))
            {
                return candidate;
            }
        }
        return null;
    }

    public async Task<string> ReadVersionAsync()
    {
        if (!HasScrcpyExe)
        {
            Version = "";
            VersionLine = "";
            return "";
        }

        var result = await RunProcessAsync(ScrcpyExe, "--version", Folder ?? "", 6000).ConfigureAwait(false);
        string text = (result.Output + "\n" + result.Error).Trim();
        string firstLine = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";
        var match = Regex.Match(firstLine, @"scrcpy\s+([0-9][^\s<]*)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            Version = match.Groups[1].Value;
            VersionLine = firstLine;
            return Version;
        }

        Version = "";
        VersionLine = "";
        return "";
    }

    /// <summary>Runs "adb devices -l" and parses the result.</summary>
    public async Task<List<DeviceInfo>> ListDevicesAsync()
    {
        if (!HasAdbExe) return new List<DeviceInfo>();

        var result = await RunProcessAsync(AdbExe, "devices -l", Folder ?? "", 8000).ConfigureAwait(false);
        return ParseDevices(result.Output);
    }

    public static List<DeviceInfo> ParseDevices(string output)
    {
        var devices = new List<DeviceInfo>();
        if (string.IsNullOrWhiteSpace(output)) return devices;

        foreach (string rawLine in output.Split('\n'))
        {
            string line = rawLine.Trim('\r', ' ', '\t');
            if (line.Length == 0) continue;
            if (line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("*")) continue;
            if (line.StartsWith("adb", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("error:", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("warning:", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("daemon", StringComparison.OrdinalIgnoreCase)) continue;

            string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            string serial = parts[0];
            string state = parts[1].ToLowerInvariant();
            if (state == "no" && parts.Length > 2 && parts[2].Equals("permissions", StringComparison.OrdinalIgnoreCase))
                state = "no permissions";

            string model = "";
            for (int i = 2; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("model:", StringComparison.OrdinalIgnoreCase))
                    model = parts[i].Substring("model:".Length);
            }

            devices.Add(new DeviceInfo
            {
                Serial = serial,
                State = state,
                Model = model
            });
        }

        return devices;
    }

    /// <summary>Runs a short scrcpy command (list apps, list cameras, version...) and captures its output.</summary>
    public async Task<(int ExitCode, string Output, string Error)> RunScrcpyAsync(string arguments, int timeoutMs = 20000)
    {
        if (!HasScrcpyExe)
            return (-1, "", "scrcpy.exe was not found.");
        return await RunProcessAsync(ScrcpyExe, arguments, Folder ?? "", timeoutMs).ConfigureAwait(false);
    }

    public async Task<(int ExitCode, string Output, string Error)> RunProcessAsync(
        string fileName, string arguments, string workingDirectory, int timeoutMs)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
                    ? Path.GetDirectoryName(fileName) ?? Environment.CurrentDirectory
                    : workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            if (HasAdbExe) psi.Environment["ADB"] = AdbExe;
            if (HasServer) psi.Environment["SCRCPY_SERVER_PATH"] = ServerPath;

            using var process = new Process { StartInfo = psi };
            if (!process.Start())
                return (-1, "", "Could not start the program.");

            Task<string> outTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errTask = process.StandardError.ReadToEndAsync();

            using var cts = new CancellationTokenSource(timeoutMs);
            bool timedOut = false;
            try
            {
                await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                timedOut = true;
                try { process.Kill(entireProcessTree: true); } catch { }
                try { await process.WaitForExitAsync().ConfigureAwait(false); } catch { }
            }

            string stdout = await SafeAwait(outTask).ConfigureAwait(false);
            string stderr = await SafeAwait(errTask).ConfigureAwait(false);
            int code = timedOut ? -1 : process.ExitCode;
            if (timedOut) stderr = string.IsNullOrWhiteSpace(stderr) ? "The command timed out." : stderr + "\nThe command timed out.";
            return (code, stdout, stderr);
        }
        catch (Exception ex)
        {
            return (-1, "", ex.Message);
        }
    }

    private static async Task<string> SafeAwait(Task<string> task)
    {
        try
        {
            return await task.ConfigureAwait(false);
        }
        catch
        {
            return "";
        }
    }
}
