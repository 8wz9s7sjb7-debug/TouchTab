# TouchTab

[中文](README.md) | **English**

Turn your Windows Precision Touchpad into **native touch input**. When enabled, the touchpad stops moving the cursor and instead injects real touch events, so multi-finger gestures, drawing apps and tablet-style software all work.

Single-file C# program. No installer, no third-party dependencies — only .NET Framework 4.x, which ships with Windows.

> Built from the author's requirements, hands-on testing and feedback. All code written by Doubao (Doubao AI).

## Features

- **Tablet mode** — converts raw touchpad contacts into native touch (`CreateSyntheticPointerDevice` / `InjectSyntheticPointerInput`, falling back to `InitializeTouchInjection`)
- **Global hotkey** — `Ctrl+Alt+F9` by default; click the box to record a new combination
- **Active area** — crop width/height by percentage; only the middle block of the touchpad maps linearly to the whole screen, anything outside clamps to the screen edge
- **Block other pointer input** — swallows real mouse events while tablet mode is on, letting only injected touch through
- **Touch dots** — overlay showing where each contact lands, optionally hidden in fullscreen
- **Dead-zone test** — draws dots without injecting, for calibrating the active area; mouse is blocked while testing, arrow keys adjust width/height, `ESC` exits
- **Tray** — closing the window minimizes to tray, hotkeys keep working

## Build

Uses the .NET Framework 4 compiler bundled with Windows — no Visual Studio needed:

```bat
build.cmd
```

Equivalent command:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /platform:x64 ^
  /optimize+ /nowarn:0169,0414 /codepage:65001 /win32manifest:app.manifest ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:TouchTab.exe TouchTab.cs
```

`app.manifest` is required: it requests administrator rights (needed for touch injection and the low-level hook) and declares DPI awareness (without it the UI is bitmap-stretched and blurry at 150% scaling).

## Usage

1. Run `TouchTab.exe` (it will ask for administrator rights)
2. Click "开启平板模式" (tablet mode) or press the hotkey
3. Open "设置…" (settings) to pick the target display and tune the active area
4. Use "测试死区" (dead-zone test) to verify where contacts land, `ESC` to exit

`TouchTab.ini` lives next to the exe and is created on first run:

| Key | Meaning |
| --- | --- |
| `Hotkey` | Toggle combination, e.g. `Ctrl+Alt+F9` |
| `BlockOthers` | Block other pointer input while active |
| `ScreenIndex` | Target display index (0-based) |
| `AreaWidth` / `AreaHeight` | Active area percentage, 20–100, decimals allowed |
| `ShowDots` | Show touch dots in tablet mode |
| `HideDotsFullscreen` | Hide touch dots in fullscreen apps |

## How it works

1. `RegisterRawInputDevices` with `RIDEV_INPUTSINK` captures the Precision Touchpad (Usage Page `0x0D` / Usage `0x05`) HID reports
2. Each contact's flag byte is parsed per the PTP report layout: the low two bits are `in range` / `contact`, so lifts are detected from the protocol instead of guessed with a timeout
3. Coordinates are normalized, cropped to the active area, mapped to screen pixels
4. Touch is injected through the Synthetic Pointer API

## Limitations

- Only apps that handle touch messages respond (Explorer, browsers, drawing tools…); **most games read no touch input at all**, so tablet mode does nothing there
- Administrator rights required
- Injects touch, not pen — no pressure or tilt

## License

MIT