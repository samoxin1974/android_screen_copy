namespace ScrcpyStudio.Models;

/// <summary>User preferences stored in %APPDATA%\ScrcpyStudio\settings.json.</summary>
public sealed class AppSettings
{
    public string ScrcpyFolder { get; set; } = "";
    public string DefaultQuality { get; set; } = "balanced";
    public string RecordFolder { get; set; } = "";
    public string LastTask { get; set; } = "mirror";
    public string LastDeviceSerial { get; set; } = "";
}
