using System.Text.RegularExpressions;

namespace ScrcpyStudio.Services;

public sealed record FriendlyError(string Message, string? LinkAction = null, string? LinkLabel = null);

/// <summary>Turns raw scrcpy / adb errors into plain-English explanations.</summary>
public static class FriendlyErrors
{
    private static readonly Regex AnsiRegex = new(@"\x1B\[[0-9;?]*[A-Za-z]", RegexOptions.Compiled);

    public static string StripAnsi(string text) => AnsiRegex.Replace(text ?? "", "");

    public static FriendlyError Interpret(string log, int exitCode, string taskKey, string? command = null)
    {
        string text = StripAnsi(log ?? "");
        string lower = text.ToLowerInvariant();
        string cmd = (command ?? "").ToLowerInvariant();

        bool Has(params string[] needles) => needles.Any(n => lower.Contains(n, StringComparison.Ordinal));

        if (Has("could not find any adb device", "no adb device", "no devices/emulators found"))
        {
            return new FriendlyError(
                "No phone was detected. Plug your phone in with a USB cable, unlock it, and make sure USB debugging is turned on. The Setup Guide walks you through it in 3 short steps.",
                "guide", "Open setup guide");
        }

        if (Has("unauthorized"))
        {
            return new FriendlyError(
                "Your phone hasn't given this PC permission yet. Unlock the phone and tap “Allow” on the “Allow USB debugging?” popup — tick “Always allow” so it won't ask again.",
                "guide", "Show me how");
        }

        if (Has("device offline", "device is offline", "error: device offline"))
        {
            return new FriendlyError(
                "The phone is connected but offline. Unplug the USB cable, plug it back in, unlock the phone, then press Refresh and try again.",
                "guide", "Troubleshooting tips");
        }

        if (Has("more than one device", "multiple (", "select a device via -s", "more than one device/emulator"))
        {
            return new FriendlyError(
                "More than one phone is connected. Choose the phone you want from the “Choose your phone” list in Step 1, then press Start again.",
                null, null);
        }

        if (Has("could not find adb", "adb not found", "failed to execute adb", "could not execute adb", "adb.exe") &&
            Has("not found", "no such file", "failed", "could not"))
        {
            return new FriendlyError(
                "Scrcpy Studio couldn't find a working adb.exe. Open Settings and check that the scrcpy folder is correct.",
                "settings", "Open settings");
        }

        if (Has("could not find scrcpy", "scrcpy.exe was not found", "scrcpy-server"))
        {
            return new FriendlyError(
                "Part of scrcpy is missing. Open Settings and point Scrcpy Studio at the folder that contains scrcpy.exe, adb.exe and scrcpy-server.",
                "settings", "Open settings");
        }

        if (Has("failed to initialize audio/opus", "opus", "audio encoder", "could not initialize audio", "audio capture") &&
            Has("error", "failed", "could not", "exception"))
        {
            return new FriendlyError(
                "Your phone had trouble sending sound. Turn off “Play phone sound on PC” in Step 3 and try again — or open All Options and pick AAC as the audio codec.",
                null, null);
        }

        bool wifiTask = taskKey == "wifi" || cmd.Contains("--tcpip");
        if (wifiTask && Has("could not connect", "failed to connect", "connection refused", "timed out", "no route", "unable to connect", "failed to connect to"))
        {
            return new FriendlyError(
                "Couldn't reach the phone over Wi-Fi. Keep the phone and this PC on the same Wi-Fi network. First-time setup needs the USB cable plugged in — or type the phone's IP address in Step 3.",
                "guide", "Wi-Fi setup help");
        }

        if ((taskKey == "camera" || cmd.Contains("--video-source=camera")) &&
            Has("error", "failed", "could not", "exception", "not supported", "unsupported", "android 12"))
        {
            return new FriendlyError(
                "Camera mode didn't work on this phone. It needs Android 12 or newer, and not every phone supports every camera or resolution. Try “Let scrcpy choose”, another resolution, or the back camera.",
                null, null);
        }

        if (Has("mediacodec", "could not open video stream", "failed to start video", "video encoder", "codec") &&
            Has("error", "failed", "could not", "exception"))
        {
            return new FriendlyError(
                "The phone's video encoder had a problem. In Step 3 choose the “Smooth & responsive” or “Low bandwidth” quality and try again — that lowers the resolution and bit rate.",
                null, null);
        }

        if (Has("address already in use", "could not listen", "failed to bind", "port is already", "bind: "))
        {
            return new FriendlyError(
                "A network port needed by scrcpy is already in use. Close any other scrcpy or phone-mirroring windows, then try again.",
                null, null);
        }

        if (Has("device disconnected", "disconnected while", "connection closed") ||
            (exitCode == 2 && taskKey != "wifi"))
        {
            return new FriendlyError(
                "The phone disconnected while the session was running. Reconnect it (or check your Wi-Fi) and press Start again.",
                "guide", "Connection tips");
        }

        if (Has("no such device", "device not found", "device '" ) && Has("not found", "no such"))
        {
            return new FriendlyError(
                "The phone that was selected is no longer connected. Reconnect it, press Refresh, and choose it again.",
                "guide", "Connection tips");
        }

        if ((taskKey == "record" || cmd.Contains("--record")) &&
            Has("permission denied", "could not open", "failed to open", "no such file", "read-only file system"))
        {
            return new FriendlyError(
                "Scrcpy Studio couldn't write the recording file. Choose another folder in Step 3 (for example your Videos folder) and try again.",
                null, null);
        }

        if (Has("no video stream", "no audio stream", "no stream"))
        {
            return new FriendlyError(
                "The phone didn't send any video or audio. If you're using audio-only mode, make sure the phone runs Android 11 or newer and its screen is unlocked.",
                null, null);
        }

        // Fall back to the last clear error line from scrcpy.
        string detail = ExtractLastError(text);
        if (!string.IsNullOrWhiteSpace(detail))
        {
            if (detail.Length > 260) detail = detail[..257] + "…";
            return new FriendlyError($"scrcpy reported: “{detail}”. Open the Activity log for the full output.", null, null);
        }

        return new FriendlyError(
            $"scrcpy stopped unexpectedly (exit code {exitCode}). Open the Activity log for details.",
            null, null);
    }

    private static string ExtractLastError(string text)
    {
        string? last = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.Contains("ERROR:", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("FATAL:", StringComparison.OrdinalIgnoreCase))
            {
                int idx = line.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase);
                if (idx < 0) idx = line.IndexOf("FATAL:", StringComparison.OrdinalIgnoreCase);
                string value = line[(idx + 6)..].Trim();
                if (value.Length > 0) last = value;
            }
        }
        return last ?? "";
    }
}
