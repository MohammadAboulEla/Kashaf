# Ocri

Lightweight Windows 11 tray utility for instant on-screen OCR and translation. Hold a shortcut key (default: **Shift**), move your cursor across a word or region, and release to capture, recognize text via Windows 11 built-in OCR, and translate it into Arabic (or other supported languages) in a floating overlay.

## Features

- **Hold-and-Drag Capture:** Supports single keys (`Shift`, `F9`, etc.) or multi-key chords (`Alt + Shift + R`, `Ctrl + Shift`) via a low-level keyboard hook.
- **Built-in Windows 11 OCR:** Uses `Windows.Media.Ocr` with zero external OCR models or heavy runtimes.
- **Google Translate Public Endpoint:** Translates recognized text directly without API keys.
- **Fullscreen Game Friendly:** Non-activating topmost overlay (`WS_EX_NOACTIVATE`) works over **Borderless Fullscreen** and **Windows 11 Fullscreen Optimizations** games, with one-click **Restart as Administrator** for elevated games.
- **Game-Safe Triggering:** Optional **Require visible mouse cursor** check (prevents accidental triggers while sprinting with Shift when the cursor is hidden; disable for games with custom software cursors) and **Per-Application Scope** (`All Applications`, `Only Listed Apps`, `All Except Listed Apps`) with a 3-second **Pick** button.
- **Customizable Widget & Live Preview:**
  - 6 built-in widget themes (**Midnight Card**, **Frosted Light**, **Gaming HUD**, **Emerald Accent**, **Minimal Pill**, **Warm Paper**)
  - System fonts + curated **Google Fonts** (`Cairo`, `Tajawal`, `Noto Sans Arabic`, `IBM Plex Sans Arabic`, `Almarai`, `Readex Pro`, `Amiri`, `Inter`, `Roboto`, `Poppins`) cached locally
  - Configurable font size, font weight, shadow toggle, original text toggle, and popup placement (default: **Centered Over Selected Area**)
  - Icon-only **Refresh** button to re-OCR and re-translate the last selected region

## Requirements

- Windows 11 (or Windows 10 19041+)
- [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) (to run) / .NET 9 SDK (to build from source)
- Windows OCR language pack installed for your source language (e.g., `en-US`)

## Usage

1. Launch `Ocri.exe` — it runs quietly in the system tray (**O** icon).
2. Hold **Shift** (or your configured **Hold Button(s)**), drag across any word or text on screen, and release.
3. Press **Esc** while holding to cancel a selection, or click **✕** / **Esc** to close the popup.
4. Double-click or right-click the tray icon to open **Settings**:
   - Record a custom single or multi-key **Hold Button(s)** shortcut
   - Choose **OCR Language**, **Translate To**, **Widget Style**, **Popup Position**, **Font**, **Font Weight**, and **Font Size**
   - Use **Restart as Admin** if you want Ocri to work over games running as Administrator

> **Note on Fullscreen Games:** Works over **Borderless Fullscreen** and **Windows 11 Fullscreen Optimizations**. Games running in **True Exclusive Fullscreen** bypass DWM and block external overlays; switch those games to **Borderless Fullscreen** in their video settings.
>
> **Note on Anti-Cheat & Privacy:** Some online anti-cheat systems may flag global keyboard hooks or overlays. Recognized OCR text is sent over HTTPS to Google Translate (`translate.googleapis.com`).

## Building from Source

```powershell
dotnet build -c Release
```

Output executable: `bin\Release\net9.0-windows10.0.19041.0\Ocri.exe`

## Configuration & Custom Themes

- **Settings:** `%AppData%\Ocri\settings.json`
- **Cached Google Fonts:** `%AppData%\Ocri\fonts_v2\`
- **Custom Widget Themes (optional):** Create `%AppData%\Ocri\themes.json` to add or override widget styles:

```json
[
  {
    "Id": "crimson-hud",
    "Name": "Crimson HUD",
    "Background": "#EB180D12",
    "BorderBrush": "#CCEF4444",
    "BorderThickness": 1.5,
    "CornerRadius": 6,
    "SourceForeground": "#FFFCA5A5",
    "TranslationForeground": "#FFFFFFFF",
    "ButtonForeground": "#FFFFFFFF",
    "ButtonBackground": "#22EF4444",
    "AccentBarBrush": "#FFEF4444",
    "Padding": "14,10",
    "ShadowOpacity": 0.45,
    "ShadowBlur": 16
  }
]
```
