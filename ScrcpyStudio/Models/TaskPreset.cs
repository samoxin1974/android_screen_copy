namespace ScrcpyStudio.Models;

/// <summary>One entry in the "What do you want to do?" drop-down.</summary>
public sealed class TaskPreset
{
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string ShortDescription { get; init; } = "";
    public string Icon { get; init; } = "";
    public string Tip { get; init; } = "";
    public string StartLabel { get; init; } = "Start";
    public string RunningTitle { get; init; } = "";
    public string RunningSubtitle { get; init; } = "";

    public override string ToString() => Title;

    public static IReadOnlyList<TaskPreset> All { get; } = new List<TaskPreset>
    {
        new()
        {
            Key = "mirror",
            Title = "Mirror & control my phone",
            ShortDescription = "See your phone on the PC and use it with your mouse and keyboard.",
            Icon = "\uE8EA",
            Tip = "Right-click acts as Back, middle-click as Home, and Alt+F toggles fullscreen.",
            StartLabel = "Start mirroring",
            RunningTitle = "Mirroring your phone",
            RunningSubtitle = "Your phone window is open. Use your mouse and keyboard on it — press Alt+F for fullscreen."
        },
        new()
        {
            Key = "view",
            Title = "View my phone (no control)",
            ShortDescription = "Watch the phone screen without being able to tap or type on it.",
            Icon = "\uE890",
            Tip = "View-only mode ignores clicks and key presses, so you can't tap anything by accident.",
            StartLabel = "Start viewing",
            RunningTitle = "Viewing your phone",
            RunningSubtitle = "The phone window is read-only — clicks and typing on the PC won't reach it."
        },
        new()
        {
            Key = "record",
            Title = "Record my phone screen",
            ShortDescription = "Save the screen and sound to a video file while you use the phone.",
            Icon = "\uE714",
            Tip = "Closing the phone mirror window — or pressing Stop — finishes and saves the recording.",
            StartLabel = "Start recording",
            RunningTitle = "Recording in progress",
            RunningSubtitle = "Keep the mirror window open while recording. Closing it, or pressing Stop, saves the video."
        },
        new()
        {
            Key = "wifi",
            Title = "Connect over Wi-Fi",
            ShortDescription = "Cut the USB cable and keep mirroring wirelessly.",
            Icon = "\uE701",
            Tip = "For the first connection, keep the phone plugged in by USB and on the same Wi-Fi as this PC.",
            StartLabel = "Connect over Wi-Fi",
            RunningTitle = "Connecting over Wi-Fi",
            RunningSubtitle = "Your phone window should appear in a moment. You can unplug the USB cable once it does."
        },
        new()
        {
            Key = "camera",
            Title = "Use my phone as a camera",
            ShortDescription = "View the phone's front or back camera on your PC.",
            Icon = "\uE722",
            Tip = "Camera mode needs Android 12 or newer. If the image is black, try another camera or resolution.",
            StartLabel = "Open camera view",
            RunningTitle = "Camera view is open",
            RunningSubtitle = "Use the camera window on your PC. Press Alt+T to toggle the flashlight (torch)."
        },
        new()
        {
            Key = "virtual",
            Title = "Open an app in its own window",
            ShortDescription = "Run an app on a separate virtual screen — great for games and videos.",
            Icon = "\uE7F4",
            Tip = "Closing the second-screen window closes the apps running in it. Your phone's main screen is untouched.",
            StartLabel = "Open second screen",
            RunningTitle = "Second screen is open",
            RunningSubtitle = "Use the new window on your PC. Your phone's main screen stays free for other things."
        },
        new()
        {
            Key = "fps",
            Title = "Check performance (FPS)",
            ShortDescription = "Mirror with a live frames-per-second counter in the session card.",
            Icon = "\uE945",
            Tip = "If the number is low, try the “Smooth” or “Low bandwidth” quality in Step 3.",
            StartLabel = "Start FPS test",
            RunningTitle = "Measuring performance",
            RunningSubtitle = "The FPS counter updates live while the phone screen changes. Move around on the phone to see it."
        },
        new()
        {
            Key = "audio",
            Title = "Play phone audio on my PC",
            ShortDescription = "Hear phone sound or the phone's microphone through the PC.",
            Icon = "\uE767",
            Tip = "Phone sound forwarding requires Android 11 or newer. No mirror window is shown in this mode.",
            StartLabel = "Start audio",
            RunningTitle = "Playing phone audio",
            RunningSubtitle = "Sound is playing through your PC. Press Stop when you're done."
        },
        new()
        {
            Key = "custom",
            Title = "Something else (all options)",
            ShortDescription = "Open the full options screen and build your own command.",
            Icon = "\uE8FD",
            Tip = "",
            StartLabel = ""
        }
    };

    public static TaskPreset Find(string? key) =>
        All.FirstOrDefault(t => t.Key == key) ?? All[0];
}
