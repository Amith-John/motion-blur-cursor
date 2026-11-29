# Motion Blur Cursor: mouse cursor motion blur for Windows 11 & macOS

**Free, open-source app that adds motion blur to your mouse cursor** on Windows 10/11 and macOS. Your mouse pointer, app windows you drag, and dragged files/icons get a soft smear while they move. It's the look you get when high-refresh-rate footage (240 Hz / 144 Hz / 120 Hz) is blended down to 60 fps, the "cursor motion blur" you see in YouTube videos and edits.

Website: **https://amith-john.github.io/motion-blur-cursor/** · Download: **[Windows](../../releases/latest)** · **[macOS (beta)](../../releases)**

- **Frame-blend blur**, not a cursor trail: the smear covers only the last ~25 ms of movement and disappears the moment you stop.
- **Uses your real cursor** (any scheme, size or shape).
- **Dragged windows and items** get the same smear, clipped so the window itself stays sharp.
- **Starts right at the cursor tip**: it predicts a few milliseconds ahead to cancel the display delay overlays normally have.
- **Light**: ~0.2% CPU when the mouse is still, pauses in fullscreen apps and games.
- Single small `.exe`, no installer, no admin rights.

## Download & run

1. Download `MotionBlurCursor.zip` from the [latest release](../../releases/latest) and unzip it anywhere (for example `%LOCALAPPDATA%\MotionBlurCursor`).
2. Run `MotionBlurCursor.exe`. A tray icon appears near the clock.
3. Optional: to start it with Windows, press `Win + R`, type `shell:startup`, and put a shortcut to the `.exe` in that folder.

Windows SmartScreen may warn because the app isn't code-signed. Choose **More info → Run anyway**, or build it yourself from source (below).

## macOS (beta)

A cursor-only version for macOS 13 or later (Apple Silicon and Intel) is available as a **beta** on the [Releases page](../../releases): download `MotionBlurCursor-macOS.zip` from the newest **Pre-release**.

1. Unzip it and move **Motion Blur Cursor.app** to your **Applications** folder.
2. Open it. macOS will block it the first time because the app isn't notarised by Apple: go to **System Settings → Privacy & Security**, scroll down, and click **Open Anyway** next to "Motion Blur Cursor".
3. A cursor icon appears in the menu bar: **Pause**, **Edit Settings…**, **Reload Settings**, **Open at Login**, **Quit**.

Settings live in `~/Library/Application Support/MotionBlurCursor/settings.ini`. With `Auto=1` (default) the blur length and prediction are picked from your display's refresh rate (60 Hz, 120 Hz ProMotion, …); just adjust `Strength`. No special permissions are needed.

## Tray menu

Right-click the tray icon: **Pause / Resume**, **Edit settings**, **Reload settings**, **Exit**.

## Settings (`settings.ini`, created next to the exe)

| Setting | Default | What it does |
|---|---|---|
| `Mode` | `cursor` | `cursor` = smear of your pointer, `circle` = round dots |
| `ShutterMs` | `25` | Blur length. 17 ≈ one 60 fps frame (subtle), 33 ≈ 30 fps (stronger) |
| `Strength` | `45` | How visible the cursor smear is (10–90 %) |
| `Count` | `20` | Copies used to draw the smear (more = smoother) |
| `LeadMs` | `6` | Predict ahead to close the gap at the cursor. Raise if there's a gap, lower if the smear pokes out in front |
| `WindowBlur` | `1` | Smear for dragged windows and items (1/0) |
| `WindowShutterMs` | `17` | Blur length for windows |
| `WindowStrength` | `25` | How visible the window smear is |
| `WindowCopies` | `8` | Copies used for the window smear |
| `WindowLeadMs` | `4` | Predict ahead for windows |
| `PauseInFullscreen` | `1` | Turn the effect off while a fullscreen app/game is in front |

Save the file, then choose **Reload settings** from the tray menu.

## Match the settings to your refresh rate

> **The defaults were tuned on a 240 Hz display.** On a different refresh rate, use the matching row below as a starting point, then adjust `Strength` to taste.

The overlay redraws once per display frame, so on a lower refresh rate each copy has to cover a longer step (`ShutterMs`), and the screen delay the smear has to make up for is longer (`LeadMs` ≈ 1.5 frames).

| Your display | `ShutterMs` | `Count` | `LeadMs` | `WindowShutterMs` | `WindowLeadMs` |
|---|---|---|---|---|---|
| **240 Hz** (defaults) | 25 | 20 | 6 | 17 | 4 |
| 144–165 Hz | 25 | 16 | 10 | 20 | 7 |
| 120 Hz | 30 | 16 | 12 | 25 | 8 |
| 60 Hz | 33 | 12 | 20 | 33 | 16 |

- **Gap between the cursor and the smear?** Raise `LeadMs` (and `WindowLeadMs` for windows).
- **Smear pokes out in front of the cursor when you stop?** Lower `LeadMs`.
- **Too strong or too faint?** Change `Strength` / `WindowStrength` (around 25 = subtle, 45 = clear, 65 = bold).
- Not sure of your refresh rate? **Settings → System → Display → Advanced display → Choose a refresh rate.**

## Build from source

Needs only Windows (uses the C# compiler that ships with .NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The exe is written to `dist\MotionBlurCursor.exe`.

## How it works

- **Cursor:** a ring buffer records the pointer position every display frame. Each frame, copies of the current cursor image are placed along the path from the last `ShutterMs`, each as a tiny click-through layered window with equal low opacity, so they merge into one smear. Opacity adapts to how many copies overlap at the current speed.
- **Windows / items:** a WinEvent hook detects window drags (`EVENT_SYSTEM_MOVESIZESTART`) and drag images (`SysDragImage`). Live DWM thumbnails of the window are placed along its recent path, just below it in z-order, and clipped with a window region so they never draw under the real window.
- Frames are paced with `DwmFlush`, so it runs at your display's refresh rate and sleeps when nothing moves.

## Known issues & planned

These are known and on the list. They'll be fixed in a future version:

- [ ] **Smear looks slightly rotated when moving in circles.** During circular movement, the trail leans a little to the right of the actual path.
- [ ] **"Shake to locate" (macOS) / enlarged cursor looks bad.** When the cursor grows while you shake the mouse, the trail doesn't follow the size change cleanly.
- [ ] **Better icons.** A nicer app icon and menu bar / tray icon.
- [ ] **Refresh-rate picker.** A menu option to choose your display's refresh rate instead of editing `settings.ini`:
  - Windows: **60 Hz / 120 Hz / 240 Hz**
  - macOS: **60 Hz / 120 Hz**
- [ ] **Settings app / clickable settings window.** A proper settings UI with sliders and toggles (strength, blur length, refresh rate, window blur…) that apply live, instead of opening a text file. Windows and macOS.
- [ ] **Separate on/off switches for cursor blur and window blur.** Turn either one off without the other, right from the tray / menu bar.
- [ ] **Donations.** A way to support the project (e.g. a Sponsor / donate button on GitHub and in the app).
- [ ] **macOS: "Edit Settings…" doesn't open anything.** Will be replaced by the settings window above.

Found something else? Open an [issue](../../issues).

## Contributors

- [Amith-John](https://github.com/Amith-John)
- [Claude](https://claude.ai)

## License

MIT — see [LICENSE](LICENSE).
