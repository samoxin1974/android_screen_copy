namespace ScrcpyStudio.Models;

/// <summary>
/// A phone reported by "adb devices -l", or a friendly placeholder when no phone is connected.
/// </summary>
public sealed class DeviceInfo
{
    public string Serial { get; init; } = "";
    public string State { get; init; } = "";
    public string Model { get; init; } = "";
    public bool IsPlaceholder { get; init; }

    public bool IsWireless => Serial.Contains(':');

    public bool IsReady => !IsPlaceholder && State == "device";

    public string ConnectionLabel
    {
        get
        {
            if (IsWireless) return "Wi-Fi";
            if (Serial.StartsWith("emulator-", StringComparison.OrdinalIgnoreCase)) return "Emulator";
            return "USB";
        }
    }

    public string FriendlyModel
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Model))
                return Model.Replace('_', ' ').Trim();
            if (IsPlaceholder) return "";
            if (ConnectionLabel == "Emulator") return "Android emulator";
            return "Android phone";
        }
    }

    public string DisplayName
    {
        get
        {
            if (IsPlaceholder) return "No phone detected — connect USB";
            if (State == "device") return $"{FriendlyModel}  ·  {ConnectionLabel}  ·  Ready";
            if (State == "unauthorized") return $"{FriendlyModel}  ·  {ConnectionLabel}  ·  Tap Allow on phone";
            if (State == "offline") return $"{FriendlyModel}  ·  {ConnectionLabel}  ·  Offline";
            if (State.StartsWith("no permissions", StringComparison.OrdinalIgnoreCase))
                return $"{FriendlyModel}  ·  {ConnectionLabel}  ·  USB permission problem";
            return $"{FriendlyModel}  ·  {ConnectionLabel}  ·  {State}";
        }
    }

    public string StatusTitle
    {
        get
        {
            if (IsPlaceholder) return "No phone detected";
            if (State == "device") return "Ready to go";
            if (State == "unauthorized") return "Waiting for your permission";
            if (State == "offline") return "Phone is offline";
            if (State.StartsWith("no permissions", StringComparison.OrdinalIgnoreCase))
                return "USB permission problem";
            return "Phone is not ready";
        }
    }

    public string StatusDetail
    {
        get
        {
            if (IsPlaceholder)
                return "Plug in a USB cable and turn on USB debugging. Tap “How to connect” for a 2-minute guide.";
            if (State == "device")
            {
                string how = ConnectionLabel == "Wi-Fi" ? "over Wi-Fi"
                    : ConnectionLabel == "Emulator" ? "in the emulator"
                    : "via USB";
                return $"{FriendlyModel} is connected {how} and ready to use.";
            }
            if (State == "unauthorized")
                return "Unlock your phone, then tap Allow on the “Allow USB debugging?” prompt. Tick “Always allow” so it won't ask again.";
            if (State == "offline")
                return "Unplug the USB cable, plug it back in, then press Refresh.";
            if (State.StartsWith("no permissions", StringComparison.OrdinalIgnoreCase))
                return "Reconnect the cable and check the phone's USB mode. You may need your phone maker's Windows USB driver.";
            return $"The phone reported “{State}”. Reconnect it and press Refresh, or open the setup guide.";
        }
    }

    /// <summary>ok, warn, error or muted — used to colour the status panel.</summary>
    public string StatusKind
    {
        get
        {
            if (IsPlaceholder) return "muted";
            if (State == "device") return "ok";
            if (State == "unauthorized") return "warn";
            return "error";
        }
    }

    public static DeviceInfo Placeholder() => new()
    {
        Serial = "",
        State = "placeholder",
        IsPlaceholder = true
    };

    public override string ToString() => DisplayName;
}
