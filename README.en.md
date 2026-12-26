# TouchTab

[中文](README.md) | **English**

Turn your Windows Precision Touchpad into **native touch input / a pen tablet**. In tablet mode the touchpad stops moving the cursor and injects real touch events. In pen mode, touching the touchpad hovers the pen and pressing the touchpad puts the pen down, so you can draw with it.

Single-file C# program. No installer, no third-party dependencies — only .NET Framework 4.x, which ships with Windows.

> Built from the author's requirements, hands-on testing and feedback. All code written by Doubao (Doubao AI). Pen mode is an addition on top of v1.0.0.

## Features

- **Tablet mode** — converts raw touchpad contacts into native touch (`CreateSyntheticPointerDevice` / `InjectSyntheticPointerInput`, falling back to `InitializeTouchInjection`)
- **Pen mode** — injects a pen pointer (`PT_PEN`): touching the touchpad hovers the pen (moves without drawing), pressing the touchpad (clickpad Button 1) puts the pen down, releasing the press lifts back to hover, and lifting the finger takes the pen out of range. If the system refuses to create a synthetic pen device, it falls back to a mouse-compatible mode (absolute move + left button, no pressure)
- **Pen-down style (Settings → 笔模式)** — three choices: **hold to draw** (normal, release to lift), **press once to latch down, press again to lift** (for stiff touchpads), and **tap twice then hold to draw** (tap the touchpad twice and keep the finger down — the pen goes down without any pressing; lift the finger to lift the pen)
- **Global hotkey** — `Ctrl+Alt+F9` by default; toggles the currently selected mode (tablet / pen). Click the box to record a new combination
- **Active area** — crop width/height by percentage; only the middle block of the touchpad maps linearly to the whole screen, anything outside clamps to the screen edge (shared by both modes)
- **Block other pointer input** — optional in tablet mode; always on in pen mode so the touchpad's own mouse cannot fight the injected pen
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
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /platform:x64 /optimize+ /nowarn:0169,0414 /codepage:65001 /win32manifest:app.manifest ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:TouchTab.exe TouchTab.cs
```

`app.manifest` is required: it requests administrator rights (needed for touch/pen injection and the low-level hook) and declares DPI awareness (without it the UI is bitmap-stretched and blurry at 150% scaling).

## Usage

1. Run `TouchTab.exe` (it will ask for administrator rights)
2. Pick **平板模式（触摸）** (tablet, touch) or **笔模式（悬停 / 落笔）** (pen, hover / tip down) in the "模式" dropdown, then click the toggle button or press the hotkey
3. Pen mode: move a finger on the touchpad to hover the pen; **press the touchpad** (push it down — clickpad Button 1) to put the pen down; release the press to lift back to hover; lift the finger to take the pen out of range. The status line shows 悬停 (hover) / 落笔 (down) and the current engine (synthetic pen / mouse-compatible)
   - If pressing the touchpad is too strenuous, open "设置…" → "笔模式" → "落笔方式" and pick a compatibility mode:
     - **按一下锁定落笔，再按一下抬笔**: the first press starts a stroke that stays down after you release; the second press lifts it back to hover; lifting the finger off the touchpad also lifts the pen and clears the latch; the status line shows 落笔（锁定） while latched
     - **连点两下后按住不放，识别为落笔**: no need to keep pressing — lightly tap the touchpad twice (or quickly click twice), then keep the finger down (moving it draws); lifting the finger lifts the pen; the status line shows 落笔（点按）. If both taps are lifted and you then put the finger down, the pen engages immediately; if the second tap itself is kept down, it engages after about 0.16s; a single tap followed by keeping the finger down also engages the pen after about 0.16s. Recognition is deliberately forgiving: one "tap" may last up to 350ms and move up to 80px, taps may be up to 700ms apart, and both light contacts and quick Button 1 clicks count as taps — so double-clicking and then holding (or touching again) also works
4. Open "设置…" (settings) to pick the target display and tune the active area
5. Use "测试死区" (dead-zone test) to verify where contacts land, `ESC` to exit

Pen mode always blocks real mouse / native touchpad pointer events, so exit with the hotkey or the window button. The "设备" line shows whether the touchpad reports a clickpad press (`按压 支持/不支持`).

`TouchTab.ini` lives next to the exe and is created on first run:

| Key | Meaning |
| --- | --- |
| `Hotkey` | Toggle combination for the current mode, e.g. `Ctrl+Alt+F9` |
| `BlockOthers` | Block other pointer input in tablet mode (pen mode always blocks) |
| `ScreenIndex` | Target display index (0-based) |
| `AreaWidth` / `AreaHeight` | Active area percentage, 20–100, decimals allowed |
| `ShowDots` | Show touch dots in tablet / pen mode |
| `HideDotsFullscreen` | Hide touch dots in fullscreen apps |
| `PenMode` | Currently selected mode: `False` = tablet touch, `True` = pen mode (saved when switched in the dropdown) |
| `PenClickMode` | Pen-down style: `0` = hold to draw (default); `1` = press once to latch down, press again to lift; `2` = tap twice then keep the finger down to draw (no pressing) |

> The old `PenLatch=True` key is still read and maps to `PenClickMode=1`; saving writes both `PenLatch` (True only when `PenClickMode=1`) and `PenClickMode`.

## How it works

1. `RegisterRawInputDevices` with `RIDEV_INPUTSINK` captures the Precision Touchpad (Usage Page `0x0D` / Usage `0x05`) HID reports
2. Contact collections are found from the X/Y usages in the descriptor; each contact's Tip Switch (`0x0D/0x42`) decides whether it is touching or lifted, instead of guessing with a timeout. The old flag-byte scan is kept as a fallback when button usages are unavailable. This also handles devices with 16-bit Contact IDs (e.g. Apple)
3. Coordinates are normalized, cropped to the active area, mapped to screen pixels
4. Tablet mode injects touch through the Synthetic Pointer API / `InjectTouchInput`
5. Pen mode injects a pen through `CreateSyntheticPointerDevice(PT_PEN)` + `InjectSyntheticPointerInput`:
   - finger contact → hover: `INRANGE | UPDATE`, pressure=0
   - clickpad Button 1 (Button page `0x09` usage `0x01`) pressed → pen down: `DOWN | INRANGE | INCONTACT`, fixed pressure=512 (50%; no pressure/tilt/rotation input)
   - moving while down: `UPDATE | INRANGE | INCONTACT`; releasing the press → `UP`, followed immediately by a hover frame if the finger is still on the pad; lifting the finger → `UP` then a final `UPDATE` frame without `INRANGE`
   - the pen hover/down state is re-sent about every 50 ms, otherwise Windows cancels it as stale
   - if Windows refuses to create a synthetic pen device (`CreateSyntheticPointerDevice` returns null — seen on some Windows Server / trimmed installs), it automatically falls back to a **mouse-compatible mode**: hover = `SendInput` absolute move, down = left button down, up = left button up. The feel is the same, but apps see a mouse rather than a pen, with no pressure
   - pen-down style (`PenClickMode`): `0` = Button 1 held puts the pen down; `1` = only the **press edge** of Button 1 toggles a latch, while latched the pen is injected as down continuously (moving draws) and releasing the physical button does not lift it — the next press or lifting the finger off the touchpad lifts the pen; `2` = "taps" are recognised both from light touch contacts and from quick Button 1 clicks (one tap: ≤350ms, movement ≤80px; taps up to 700ms apart): after two taps, the next contact engages the pen immediately (it can move right away; if the second tap itself is kept down, it engages after ≥160ms); a single tap followed by holding ≥160ms also engages the pen (a single Button 1 click alone does not — two are needed, to avoid accidental drawing when resting the finger after a click); lifting the finger lifts the pen; holding Button 1 still draws as before

## Limitations

- Only apps that handle touch/pen messages respond (Explorer, browsers, drawing apps, Windows Ink apps…); **most games read no touch or pen input at all**, so tablet/pen mode does nothing there
- Administrator rights required
- Pen mode prefers a native synthetic pen; when the system disallows it, the mouse-compatible fallback has no pressure/tilt and appears to apps as a mouse
- "Press" is the clickpad's Button 1 (activation force reaches the click threshold). If the device does not report Button 1, the main window shows `按压 不支持` and pen mode cannot put the pen down; pure Tip-Switch devices are not supported
- Pressure is a fixed 50% (512/1024); no tilt, rotation or eraser
- The physical button layout (left/right click zones) is not mapped: the finger position on the pad is the pen position

## License

MIT
