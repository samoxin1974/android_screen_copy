# Scrcpy Studio — a friendly Windows UI for scrcpy

**Mirror, control and record your Android phone from your PC — without typing a single command.**

Scrcpy Studio is a visual, beginner-friendly **Windows desktop app that acts as a user interface (front-end) for the original [scrcpy](https://github.com/Genymobile/scrcpy) by Genymobile**. All the heavy lifting — screen mirroring, mouse/keyboard control, audio forwarding, camera capture and recording — is done by **scrcpy itself**. This project only adds a graphical, easy-to-use layer on top of it and bundles the **unmodified scrcpy 5.2 Windows release** so you can start with one double-click.

![Scrcpy Studio — Quick Start](docs/screenshots/01-quick-start.png)

<p align="center"><em>Windows 10/11 (64-bit) · bundles scrcpy 5.2 · no command line, no terminal window, no .NET install required</em></p>

---

## Why this project?

[scrcpy](https://github.com/Genymobile/scrcpy) is a brilliant, fast and open-source tool — but it is **command-line only**. To use it you have to remember switches such as `--video-bit-rate=8M`, `--camera-facing=back`, `--new-display=1920x1080` or `--record=C:\...`.

Scrcpy Studio turns all of that into a **3-step visual flow**:

1. **Choose your phone** (detected automatically over USB or Wi-Fi)
2. **Pick what you want to do from a drop-down** (9 ready-made tasks)
3. **Fine-tune if you want** — then press **Start**

scrcpy runs in the background with **no black terminal window**. Live progress, FPS, recording location, plain-English errors and a full activity log are shown right inside the app.

---

## Features

- **Quick Start in 3 steps** — phone → task → optional tweaks. Everything has a sensible default, so a first mirror is two clicks away.
- **9 ready-made tasks** in one drop-down: mirror & control, view only, record the screen, connect over Wi-Fi, use the phone as a camera, open an app on a second virtual screen, check FPS, play phone audio on the PC, or jump to *All Options*.
- **All Options page** — every Windows-relevant scrcpy 5.2 switch (**96 options in 9 groups**) in plain English, with instant search, a **live command preview**, friendly validation of conflicting options, and a device inspector (installed apps, cameras, camera sizes, displays, encoders).
- **Session card** — Start / Stop, live elapsed time, FPS badge, where a recording is being saved (with an “open folder” button), and clear error panels that link straight to the fix.
- **Built-in Setup Guide** — 3 short USB-debugging steps, Wi-Fi instructions and 8 troubleshooting expanders (phone not showing up, permission popup, lag, no sound, Wi-Fi fails, camera mode, recordings…).
- **Shortcuts page** — a cheat sheet of keyboard and mouse shortcuts while mirroring.
- **Activity log** — every scrcpy message with timestamps, searchable by eye, copyable, plus a **Show command** preview so you can learn what scrcpy is actually running.
- **Settings** — scrcpy folder, default quality, recordings folder, config file location.
- **Zero setup** — a single self-contained `Scrcpy Studio.exe`; the download package already includes the complete, untouched scrcpy 5.2 Windows files.

---

## Download & run (recommended)

1. Open the **[Releases](../../releases/latest)** page and download **`ScrcpyStudio-v1.0.0-win64.zip`**.
2. Unzip it anywhere you like (for example `D:\Tools\Scrcpy Studio`).
3. Double-click **`Scrcpy Studio.exe`**.

That’s it. No installer, no admin rights, no separate scrcpy download, no .NET runtime to install — the zip contains `Scrcpy Studio.exe` together with the official scrcpy 5.2 files (`scrcpy.exe`, `adb.exe`, `scrcpy-server`, DLLs and `LICENSE.txt`).

> **Requirements:** Windows 10 or Windows 11, 64-bit. A USB cable for the first connection with your phone.
>
> Prefer a single file? The release page also has the standalone **`ScrcpyStudio-v1.0.0-standalone.exe`** — rename it to `Scrcpy Studio.exe` and place it in the same folder as your existing scrcpy 5.2 files.

---

## Connect your phone

### First time — USB

1. On the phone: **Settings → About phone → tap “Build number” 7 times** to unlock Developer options.
2. **Settings → System → Developer options → turn on “USB debugging”**.
3. Plug the phone into the PC with a USB cable and **unlock the screen**.
4. When the phone shows **“Allow USB debugging?”**, tap **Allow** (tick *Always allow*).
5. In Scrcpy Studio press **Refresh** in Step 1 — the status turns green **Ready** — then press **Start mirroring**.

### Then, optionally — Wi-Fi

Wi-Fi works **after** USB has worked once:

- Keep the phone connected by USB and on the **same Wi-Fi network** as the PC.
- In Step 2 choose **“Connect over Wi-Fi”**, leave the IP address box blank, and press Start. Scrcpy Studio finds the phone’s address, switches it to wireless automatically and you can unplug the cable.
- Next time the phone appears in the Step 1 drop-down as a **Wi-Fi** device — or type its IP address (e.g. `192.168.1.42`) in Step 3.

| | USB | Wi-Fi |
|---|---|---|
| First connection / authorizing the phone | **Required** | Not available yet |
| Speed and stability | Best | Good — depends on your router |
| Convenience | Cable needed | Untethered after one USB setup |

The in-app **Setup Guide** page walks through the same steps and fixes the most common hiccups.

---

## What you can do — the 9 tasks

| Task in the drop-down | What it does | Example command Scrcpy Studio runs |
|---|---|---|
| **Mirror & control my phone** | See the phone on the PC and use it with mouse and keyboard. | `scrcpy -s <serial> --max-size=1600 --video-bit-rate=8M --stay-awake` |
| **View my phone (no control)** | Watch the screen read-only — clicks and typing never reach the phone. | `scrcpy -s <serial> --no-control --max-size=1600 --video-bit-rate=8M` |
| **Record my phone screen** | Save screen and sound to MP4, MKV, or audio-only OPUS while you use the phone. | `scrcpy -s <serial> --max-size=1600 --video-bit-rate=8M --record="…\Recording.mp4" --stay-awake` |
| **Connect over Wi-Fi** | Cut the USB cable and keep mirroring wirelessly. | `scrcpy -s <serial> --tcpip` or `scrcpy --tcpip=192.168.1.42:5555` |
| **Use my phone as a camera** | View the front or back camera (or an external one) on the PC. | `scrcpy -s <serial> --video-source=camera --camera-facing=back --camera-fps=60 --camera-torch` |
| **Open an app in its own window** | Run an app on a separate virtual screen — great for games and videos. | `scrcpy -s <serial> --new-display=1920x1080 --start-app=<package> --keep-active` |
| **Check performance (FPS)** | Mirror with a live frames-per-second counter in the session card. | `scrcpy -s <serial> --max-size=1024 --video-bit-rate=2M --max-fps=30 --print-fps` |
| **Play phone audio on my PC** | Hear phone sound or the phone’s microphone through the PC (no window). | `scrcpy -s <serial> --no-video --no-control --audio-buffer=200` |
| **Something else (all options)** | Opens the full All Options screen to build a custom command. | — |

### Quality presets (Step 3)

| Preset | What it passes to scrcpy |
|---|---|
| Balanced (recommended) | `--max-size=1600 --video-bit-rate=8M` |
| Best quality | `--video-bit-rate=16M` |
| Smooth & responsive | `--max-size=1280 --video-bit-rate=4M --max-fps=60` |
| Low bandwidth | `--max-size=1024 --video-bit-rate=2M --max-fps=30` |
| Original (no limits) | *(nothing — the phone’s full resolution)* |

### Recording

- Default folder: `Videos\Scrcpy Studio\Recording_YYYYMMDD_HHMMSS.mp4` (change it in Step 3 or in Settings).
- **MP4** is recommended; **MKV** is more crash-tolerant; **audio only (.opus)** records just the sound (Android 11+).
- Pressing **Stop** — or closing the mirror window — finishes and saves the recording. The saved file is shown in the session card with an “open folder” button.

---

## All Options — every switch, in plain English

![All Options](docs/screenshots/05-all-options.png)

- **96 options in 9 groups:** Video & quality · Window & orientation · Audio · Modes & playback · Controls & input · Device & connection · Camera · Recording · Virtual display.
- **Search** filters options as you type (try `bit rate`, `camera`, `audio`).
- **Live command preview** shows exactly what will run; text options are quoted correctly for Windows.
- **Friendly validation** catches combinations scrcpy rejects before you press Run — for example camera options without the camera video source, `--new-display` with the camera, `--no-control` with “keep awake”, `--audio-dup` with audio disabled, OTG with recording, and more.
- **Device inspector** buttons list installed apps, cameras, camera sizes, displays and encoders from the connected phone.
- Linux-only `--v4l2-*` switches are intentionally not shown — they do not exist on Windows.

---

## Screenshots

| | |
|---|---|
| ![Record](docs/screenshots/02-record.png) **Record my phone screen** | ![Camera](docs/screenshots/03-camera.png) **Use my phone as a camera** |
| ![Second screen](docs/screenshots/04-second-screen.png) **Open an app in its own window** | ![Setup Guide](docs/screenshots/06-setup-guide.png) **Setup Guide** |
| ![Shortcuts](docs/screenshots/07-shortcuts.png) **Shortcuts cheat sheet** | ![Settings](docs/screenshots/08-settings.png) **Settings** |
| ![Activity log](docs/screenshots/09-activity-log.png) **Activity log & command preview** | ![No phone help](docs/screenshots/10-no-phone-help.png) **Friendly error with a way forward** |

---

## Keyboard & mouse shortcuts while mirroring

**MOD** is the shortcut modifier key — **Alt or Super** by default (configurable in *All Options → Controls & input → Shortcut modifier key*).

| Action | Shortcut |
|---|---|
| Fullscreen | `MOD+F` or `F11` |
| Back / Home / Recent apps | Right-click · Middle-click or `MOD+H` · `MOD+S` |
| Power button · Notifications | `MOD+P` · `MOD+N` |
| Turn phone screen off / on | `MOD+O` · `MOD+Shift+O` |
| Rotate phone screen · Rotate display | `MOD+R` · `MOD+←` / `MOD+→` |
| Volume up / down | `MOD+↑` / `MOD+↓` |
| Pause / resume picture | `MOD+Z` / `MOD+Shift+Z` |
| Resize to 1:1 · Remove black borders | `MOD+G` · `MOD+W` or double-click borders |
| FPS counter · Menu / unlock | `MOD+I` · `MOD+M` |
| Close the phone window | `MOD+Q` |
| Copy / cut / paste | `Ctrl+C` / `Ctrl+X` / `Ctrl+V` (or with `MOD`) |
| Pinch / tilt gestures | `Ctrl`+drag · `Shift`+drag · `Ctrl+Shift`+drag |
| Install APK / copy file | Drag & drop onto the phone window |
| Camera: torch · zoom | `MOD+T` / `MOD+Shift+T` · `MOD+↑` / `MOD+↓` |

The full list is on the **Shortcuts** page inside the app.

---

## Settings & where things are stored

- **Settings file:** `%APPDATA%\ScrcpyStudio\settings.json` — scrcpy folder, default quality, recordings folder, last task and last device.
- Scrcpy Studio automatically finds the scrcpy folder **next to the exe**. You can point it at another scrcpy folder in **Settings → Scrcpy location**.
- **Recordings:** default `%USERPROFILE%\Videos\Scrcpy Studio`.

---

## Build from source

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows.

```powershell
git clone https://github.com/samoxin1974/android_screen_copy.git
cd android_screen_copy

dotnet publish ScrcpyStudio\ScrcpyStudio.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

`dist\ScrcpyStudio.exe` is a self-contained single file (~69 MB). Put it next to the official scrcpy 5.2 Windows files (rename it to `Scrcpy Studio.exe` if you like) and double-click it. If the scrcpy files live elsewhere, choose their folder in **Settings**.

### Repository layout

```
android_screen_copy/
├─ ScrcpyStudio/                     # the WPF app (.NET 8)
│  ├─ App.xaml / App.xaml.cs         # theme, brushes, control styles
│  ├─ MainWindow.xaml                # all pages and the log drawer
│  ├─ MainWindow.xaml.cs             # shell, device polling, session lifecycle, log
│  ├─ MainWindow.QuickStart.cs       # Quick Start tasks, options, app-list loading
│  ├─ MainWindow.Advanced.cs         # All Options form, search, preview, inspector
│  ├─ MainWindow.Pages.cs            # Shortcuts page
│  ├─ Models/                        # DeviceInfo, TaskPreset, ChoiceItem, AppSettings
│  ├─ Services/
│  │  ├─ CommandBuilder.cs           # UI choices → scrcpy arguments (pure, testable)
│  │  ├─ OptionCatalog.cs            # 96 scrcpy 5.2 switches in plain English
│  │  ├─ ScrcpyService.cs            # find scrcpy, run adb / scrcpy helpers
│  │  ├─ FriendlyErrors.cs           # scrcpy log → plain-English guidance
│  │  └─ SettingsStore.cs            # %APPDATA%\ScrcpyStudio\settings.json
│  └─ Assets/                        # app icon and scrcpy logo
├─ ScrcpyStudio.Tests/               # automated checks + off-screen UI renderer
├─ docs/screenshots/                 # screenshots rendered by the test harness
├─ LICENSE                           # MIT (Scrcpy Studio)
└─ LICENSE-scrcpy.txt                # Apache-2.0 (scrcpy, Genymobile)
```

---

## Testing

`ScrcpyStudio.Tests` is a console harness with **183 automated checks**:

```bash
cd ScrcpyStudio.Tests
./run-tests.sh        # Git Bash on Windows
```

1. **Option catalog vs. reality** — every flag referenced by the 96 options and all choice values must exist in the real `scrcpy.exe --help` output (captured in `scrcpy_help.txt`).
2. **Command builder** — expected command lines for every task, every quality preset, quoting of paths with spaces, recording extensions, Wi-Fi address normalisation, numeric validation and all cross-option conflict rules.
3. **Off-screen UI render** — instantiates the real `MainWindow`, drives the task drop-down, pages, search, error path and log drawer, and renders every page to `shots/` (these are the screenshots in `docs/screenshots/`).
4. **Real parser check** — 17 generated command lines are executed against the bundled `scrcpy.exe` 5.2 and must not be rejected by its argument parser.

The rules encoded in the builder were verified against the real scrcpy 5.2 binary, for example: `--no-control` rejects `--stay-awake`, `--turn-screen-off` and `--show-touches`; camera options require `--video-source=camera`; `--new-display` requires the screen source and cannot be combined with `--no-video` or `--display-id`; `--audio-dup` requires audio; OTG cannot record or stay awake.

---

## How it works

- **WPF on .NET 8** (`net8.0-windows`), a single window, no third-party packages.
- Scrcpy Studio never re-implements mirroring: it **builds a scrcpy command line** (`CommandBuilder`) and starts the bundled `scrcpy.exe` in the background with `ADB` and `SCRCPY_SERVER_PATH` pointing at the bundled `adb.exe` and `scrcpy-server`.
- `adb devices -l` is polled every 3 seconds to keep the phone list fresh (USB, Wi-Fi and emulators, with `unauthorized` / `offline` states explained in plain English).
- scrcpy’s output is captured (UTF-8, ANSI stripped) into the **Activity log**; FPS lines update the live badge.
- **Stop** first asks the scrcpy window to close (so recordings are finalised cleanly) and only force-closes it if it does not exit within a few seconds.
- Long-running commands are time-limited and every failure is mapped to a helpful message with a link to the Setup Guide or Settings.

---

## Compatibility & limitations

- **Windows 10 / 11, 64-bit.** The interface is in English.
- Bundles the **unmodified scrcpy 5.2 Windows release** (see `LICENSE-scrcpy.txt`). Linux-only options (`--v4l2-*`) are not exposed.
- Feature availability depends on your Android version: audio forwarding needs Android 11+, camera mirroring needs Android 12+, virtual displays need a recent Android version (see the [scrcpy documentation](https://github.com/Genymobile/scrcpy/tree/master/doc)).
- Some phone makers require an extra setting such as “USB debugging (Security settings)” or a manufacturer USB driver.
- Scrcpy Studio is built for scrcpy 5.2. If you point it at a different scrcpy version, some options may differ.

---

## Credits & license

- **[scrcpy](https://github.com/Genymobile/scrcpy)** © Genymobile — licensed under the **Apache License 2.0**. Scrcpy Studio is a **UI for Windows for the original scrcpy**; all mirroring, control, audio, camera and recording functionality belongs to the scrcpy project and its contributors. The bundled `scrcpy.exe`, `adb.exe`, `scrcpy-server`, DLLs, `scrcpy.png` logo and `LICENSE.txt` come from the official scrcpy 5.2 Windows release.
- **Scrcpy Studio** (this user interface) — **MIT License**, see [LICENSE](LICENSE).
- This project is **not affiliated with or endorsed by Genymobile**. “Android” is a trademark of Google LLC.
