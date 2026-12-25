# PurrPointer

A lightweight, native Windows desktop cat cursor companion built from scratch in C# (Win32 per-pixel alpha layered overlay + custom vector renderer + Core Audio volume reactions — **zero external runtime dependencies**).

![PurrPointer Poses & Coat Presets](docs/preview.png)

## Features

- **13+ Expressive Cat Behaviors**:
  - **Walk, Sprint & Zoomie Dash**: Naturally trails behind your movement direction and breaks into an aerodynamic zoomie dash with airplane ears, speed streaks, light air puffs, and a brake skid-stop when you flick your mouse fast.
  - **Left & Right Click Swats**: Crisp alternating left/right paw swats right onto your click point.
  - **Click & Hold Laser Catch**: Holding left-click turns your cursor dot into a glowing red laser dot while the cat raises both front paws to tap, pin, and pounce-chase it until you release.
  - **Middle Click Pounce**: Joyful airborne star-pounce hop.
  - **Mouse Wheel Scroll**: Curls into a happy spinning fuzzball synced to your scroll wheel.
  - **Busy / Loading Cursor**: Chases its own tail inside a spinning orbit ring whenever Windows shows the busy cursor.
  - **Petting (Gentle Shake)**: Stands completely still with happy `^ ^` closed eyes, rosy cheeks, floating hearts, and a warm rumbling purr.
  - **Dizzy Flop (Hard Shake)**: Gets dizzy with `@ @` spiral eyes, orbiting golden stars, and flops onto its back!
  - **Windows Volume Reactions**: Reads your live Windows Master Volume & Mute state (keyboard keys, headset dial, or taskbar slider) to play a soft, medium, or loud meow with floating `♪` notes — or 3 silent floating dots (`• • •`) when muted.
  - **Cozy Nap**: Curls into a sleeping cinnamon roll with floating `zZz` and a soft sleeping purr after ~8 seconds of stillness.
- **8 Coat Presets + Full Customizer Studio**:
  - *Midnight*, *Marmalade Tabby*, *Tuxedo*, *Snowball*, *Calico*, *Siamese*, *Russian Blue*, and *Mochi*, plus custom Fur, Markings, Eye, and Collar color pickers, Coat Pattern selector, Size (`60%–180%`), Walk Speed, and Cat Resting Side (`Follow Movement`, `Always Right`, `Always Left`).
  - Built-in **Live Playground** with a draggable golden Yarn Ball toy and one-click action testers.
- **3 Pointer Modes**:
  - *Minimal Dot + Cat* (swaps standard arrow/hand for a crisp target dot; automatically restores Windows defaults on pause, exit, or shutdown)
  - *Keep Normal Windows Arrow* (leaves your Windows cursor untouched)
  - *Tiny Pinpoint + Cat*
- **Tiny Footprint**: Standalone ~230 KB `.exe`, ~0.1% average CPU, ~32 MB RAM, 0 network access, 0 GDI leaks.

## Quick Start

### Option 1: Download Prebuilt Zip (Releases)
1. Download `PurrPointer-v1.0.0-Windows.zip` from the [**Releases**](../../releases) page and extract it.
2. Double-click `PurrPointer.exe` *(if Windows SmartScreen prompts because the executable is unsigned, click **More info → Run anyway**)*.
3. *(Optional)* Run `InstallLauncher.ps1` to create Desktop and Start Menu shortcuts with the custom cat icon.

### Option 2: Build from Source (Windows 10 / 11 — No SDK Required!)
Uses the built-in Windows .NET Framework C# compiler (`csc.exe`):

```powershell
git clone https://github.com/Kzumaa/PurrPointer.git
cd PurrPointer
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\InstallLauncher.ps1
```

To pack a shareable Windows `.zip` bundle locally:
```powershell
powershell -ExecutionPolicy Bypass -File .\pack.ps1
```

## Shortcuts & Controls

| Action | Trigger |
|---|---|
| Pause / Resume (restores normal cursor) | `Ctrl + Alt + P` or Tray → Pause |
| Manual Meow | `Ctrl + Alt + M` or Tray → Meow! |
| Open Customizer & Playground | Double-click system tray cat icon |
| Start silently in tray | `PurrPointer.exe --minimized` |
| Emergency cursor restore | `PurrPointer.exe --restore-cursor` or `RestoreCursor.ps1` |

## Safety & Antivirus Notes
- **Zero internet / telemetry**: PurrPointer never accesses the network and requires no administrator privileges.
- **Cursor safety**: Cursor replacement exists only in memory (`SetSystemCursor`) and automatically resets via `SPI_SETCURSORS` on pause, exit, crash, or Windows shutdown.
- **SmartScreen / Anti-Cheat**: Because this is a self-built unsigned executable using a global mouse hook (`WH_MOUSE_LL`), Windows SmartScreen may prompt on first download. Before playing competitive online games with strict kernel anti-cheat, click **Quit App** (or Tray → **Exit PurrPointer**) to fully unhook it.

## License
Source code and original vector artwork are licensed under the [MIT License](LICENSE). Note: custom `.wav` clips in `sounds/` can be freely swapped with your own audio files before running `build.ps1`.
