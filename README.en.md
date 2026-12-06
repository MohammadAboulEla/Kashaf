<p align="center">
  <img src="Assets/appicon.png" alt="Kashaf Logo" width="200" />
</p>

<p align="center" style="font-size: 2em; font-weight: bold; margin: 15px 0 0 0;">Kashaf — كشّاف</p>

<p align="center">
  A lightweight, fast Windows 10 &amp; 11 utility for instant on-screen text capture, optical character recognition (OCR), and real-time translation in a customizable floating overlay. Hold your shortcut key (default: <strong>Shift</strong>), drag over any text, and release to translate immediately — built with <strong>C# (.NET 9)</strong>, <strong>WPF</strong>, and <strong>Windows.Media.Ocr</strong>.
</p>

<p align="center">
  <a href="README.md">العربية</a> | <strong>English</strong>
</p>

> No manual copy-pasting, no game file modification, and no heavy external OCR runtimes required. Kashaf uses Windows' built-in OCR engine and works smoothly over desktop apps and games (including **Borderless Fullscreen**).

---

## Demo Video

https://github.com/user-attachments/assets/ae303dc9-a917-46e4-abba-6a24e79d7baf

---

## Download

Download the latest portable Windows build (`Kashaf-v*-win-x64.zip`) from [GitHub Releases (Latest)](https://github.com/MohammadAboulEla/Kashaf/releases/latest):

* Extract the archive to any folder and run `Kashaf.exe`.
* Requires **Windows 10 (19041+) / Windows 11 (x64)** and [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0).
* Built-in GitHub Releases updater with an in-app update badge, optional Windows tray notification, and **SHA-256** archive verification before applying updates.

---

## Key Features

### Smart Capture & Application Scope
* **Flexible Hold-and-Drag Shortcuts:** Supports single keys (`Shift`, `F9`, etc.) or multi-key combinations (`Alt + Shift + R`, `Ctrl + Shift`) via a low-level keyboard hook (`WH_KEYBOARD_LL`).
* **Fast Off-UI Capture:** Captures the selected screen region directly in memory via `LockBits` to `SoftwareBitmap` with zero temp files, plus a **Show in screen recordings / screenshots** toggle for video demos or screen-capture exclusion (`WDA_EXCLUDEFROMCAPTURE`).
* **Cover Selected Area:** Optionally expands the translation card to cover the exact selected region (both while loading and once translated) so the original text underneath is cleanly hidden with vertically centered translation text.
* **Application Scope Control:** Run Kashaf across **All Apps**, **Only Listed Apps**, or **All Except Listed Apps**, checking both the active foreground window and the window under the cursor, with a **Pick (3s)** helper button.
* **Accidental-Trigger Protection:** **Require visible mouse cursor** prevents accidental activation when a game hides the cursor (e.g. holding `Shift` to sprint), and **Restart as Admin** supports elevated games.

### Smart Color System, Widget Design & Selection Rectangle
* **Smart Color System:** Automatically samples the dominant background and text colors from each captured region and applies them to the widget background and translation text with readability safeguards, adapting the overlay to every UI card or game dialog.
* **Presets & Custom Theme Management:** Includes 6 built-in widget presets (**Midnight Card**, **Frosted Light**, **Gaming HUD**, **Emerald Accent**, **Minimal Pill**, **Warm Paper**) and 6 selection rectangle presets (**Ocean Blue**, **Neon Cyan**, **Emerald Focus**, **Amber Gold**, **Crimson Frame**, **Minimal Dashed**). Any edit switches to `Custom`, and you can save, overwrite by name, or delete custom presets.
* **Full Visual Customization:** Customize corner radius (up to `64 px`), border width, dashed selection border, max width, padding, line spacing (`1.00x`–`2.20x`), background/border opacity, accent bar, drop shadow blur/opacity, and hide close/refresh buttons with centered text and RTL punctuation anchoring.
* **System & Google Fonts:** Supports all installed Windows fonts plus on-demand local caching of curated Google Fonts (`Cairo`, `Tajawal`, `Noto Sans Arabic`, `IBM Plex Sans Arabic`, `Almarai`, `Readex Pro`, `Amiri`, `Inter`, `Roboto`, `Poppins`).
* **Flexible Dismissal & Persistence:** Auto-hide on mouse movement, configurable auto-hide timer, `Esc` dismissal, one-click refresh/re-translate, auto-copy to clipboard, collapsible settings sections with remembered state, and **Export / Import** settings backup.

### Translation Providers & Offline Local LLM
* **Free Built-In Providers (No API Key Required):** Supports **Bing** (default), **Microsoft Translator**, and **Google Translate**, with chunking for long text and an in-memory LRU cache.
* **Automatic Fallback:** Automatically switches to your chosen fallback provider if the primary provider fails or rate-limits.
* **Local LLM Support (`llama-server` / OpenAI-Compatible):** Fully offline translation via `http://127.0.0.1:8080/v1` or any OpenAI Chat Completions endpoint with customizable `Model`, `Temperature`, and `System Prompt`.

---

## Requirements
* **Windows 10 (19041+)** or **Windows 11**
* [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) to run (or .NET 9 SDK to build from source)
* At least one **Windows OCR** language pack installed for your source language (e.g. `en-US`)

---

## Usage
1. Launch `Kashaf.exe` — the settings window opens on first launch (enable **Start minimized to tray** if preferred).
2. Hold **Shift** (or your custom shortcut), drag over the text you want to translate, and release.
3. Press **Esc** while dragging to cancel, or dismiss the translation popup using **✕**, **Esc**, moving the mouse away, or the auto-hide timer.
4. Re-open settings anytime by double-clicking or right-clicking the Kashaf tray icon.

> **Fullscreen Games Note:** Kashaf works over **Borderless Fullscreen** and **Windows 11 Fullscreen Optimizations**. Games running in **True Exclusive Fullscreen** block external floating overlays; switch the game's display mode to **Borderless Fullscreen** for best results.

---

## Building from Source

```powershell
dotnet build Kashaf.csproj -c Release
```

Output executable: `bin\Release\net9.0-windows10.0.19041.0\Kashaf.exe`

---

## Configuration & Data Files
* **Settings file:** `%AppData%\Kashaf\settings.json` (can also be exported/imported via **Backup & Restore** in Settings)
* **Google Fonts cache:** `%AppData%\Kashaf\fonts_v2\`
* **Error log:** `%AppData%\Kashaf\log.txt`
* **Custom widget themes (optional):** Create `%AppData%\Kashaf\themes.json` to add or override built-in themes:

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
    "ShadowBlur": 16,
    "ShowActionButtons": true
  }
]
```

---

## Security, Anti-Cheat & Privacy
* **Anti-Cheat:** Kashaf uses a global low-level keyboard hook (`WH_KEYBOARD_LL`) and topmost transparent overlay windows. Strict kernel-level anti-cheat systems in competitive online games may flag these mechanisms; use with caution or restrict usage via **App Scope**.
* **Privacy:** When using cloud providers (`Bing` / `Microsoft` / `Google`), captured text is sent over HTTPS strictly for translation. For 100% offline privacy, use **Local LLM**.

---

## Architecture

```mermaid
graph TD
    A[GlobalHookService WH_KEYBOARD_LL] --> B[App Scope & Cursor Visibility]
    B --> C[SelectionOverlayWindow]
    C --> D[ScreenCaptureService LockBits]
    D --> E[OcrService Windows.Media.Ocr]
    D --> S[SmartColorService]
    E --> F[TranslationService Manager & Fallback]
    F --> G[Bing / Microsoft / Google / Local LLM]
    S --> H[TranslationPopupWindow & WidgetCard]
    F --> H
    U[UpdateService GitHub Releases] --> H
```

---

## License

Copyright (c) 2026 Mohammad Aboul Ela.  
Licensed under the [GNU General Public License v3.0 (GPL-3.0)](LICENSE).

---

Support via PayPal

[![Donate](https://img.shields.io/badge/Support-PayPal-blue.svg)](https://paypal.me/mohammadmoustafa1)
