<p align="center">
  <img src="Assets/appicon.png" alt="Kashaf Logo" width="200" />
</p>

<p align="center" style="font-size: 2em; font-weight: bold; margin: 15px 0 0 0;">Kashaf — كشّاف</p>

<p align="center">
  A lightweight, fast Windows 10 &amp; 11 utility for instant on-screen text capture, optical character recognition (OCR), and real-time translation in a customizable floating overlay. Hold your shortcut key (default: <strong>Shift</strong>), drag over any text, and release to translate immediately — built with <strong>C# (.NET)</strong>, <strong>WPF</strong>, and <strong>Windows.Media.Ocr</strong>.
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
* Requires **Windows 10 (19041+) / Windows 11 (x64)** and [.NET 10 Desktop Runtime (LTS)](https://dotnet.microsoft.com/download/dotnet/10.0) (also runs automatically on **.NET 9 / 10 / 11** via `RollForward=Major`).
* Built-in GitHub Releases updater with an in-app update badge, optional Windows tray notification, and **SHA-256** archive verification before applying updates.

---

## Key Features

### Profiles & Automatic App/Game Switching
* **Dedicated `Profiles` Tab & Quick Top Bar:** Create, duplicate, rename, or reset built-in profiles (with a modern confirmation modal), plus quick switching from the System Tray menu.
* **4 Built-In Profiles Included:**
  * **Default:** Standard general-purpose overlay with Close & Refresh buttons and timer auto-hide.
  * **Petit Planet:** Tailored for game dialogue boxes (hidden action buttons, Smart Colors + Highlight Colors, Cover Selected Area, dismiss by timer or moving the mouse away).
  * **Web Browsers:** Linked to `chrome.exe`, `brave.exe`, `msedge.exe`, `firefox.exe`, `opera.exe`, and `vivaldi.exe` (positioned below selection so the page remains readable).
  * **Reading & PDF:** Linked to `Acrobat.exe`, `SumatraPDF.exe`, `WINWORD.EXE`, and `Obsidian.exe` (wider card below selection with manual dismissal while reading long paragraphs).
* **Auto-Switch & Profile Notes:** Link any executable (or capture it in 3 seconds with **Pick App**) so Kashaf automatically activates the matching profile, and document dismissal tips in **Profile Instructions & Notes**.

### Smart Capture & Application Scope
* **Flexible Hold-and-Drag Shortcuts:** Supports single keys (`Shift`, `F9`, etc.) or multi-key combinations (`Alt + Shift + R`, `Ctrl + Shift`) via a low-level keyboard hook (`WH_KEYBOARD_LL`).
* **Fast Off-UI Capture:** Captures the selected screen region directly in memory via `LockBits` to `SoftwareBitmap` with zero temp files, plus a **Show in screen recordings / screenshots** toggle (`WDA_EXCLUDEFROMCAPTURE`).
* **Cover Selected Area:** Expands the translation card to cover the selected region while keeping card padding and the action header cleanly aligned with the Settings preview.
* **Animated Loading Indicator:** Centered 3-dot typing animation during translation that adapts to the active theme's text color and font size.
* **Application Scope & Gaming Safeguards:** Run across **All Apps**, **Only Listed Apps**, or **All Except Listed Apps**, with **Require visible mouse cursor** to prevent accidental triggers in-game and **Restart as Admin** for elevated games.

### Smart Colors, Unified Style Presets & Modern Frameless UI
* **Smart Color System:** Samples dominant background and text colors from each captured region, automatically graying out overridden Background and Translation Text color inputs in Settings.
* **Highlight Color Preservation:** Detects colored/highlighted words in OCR output and preserves their colors in the translated result using `<span id="k...">` tags (works best with **Bing**, **Microsoft**, or **Local LLM**).
* **Unified Style Presets:** Widget appearance and selection rectangle styles are saved together as one **Style Preset** (`Midnight Card`, `Frosted Light`, `Gaming HUD`, `Emerald Accent`, `Minimal Pill`, `Petit Planet`, plus custom presets).
* **Modern Frameless Fluent UI:** Shared custom `WindowTitleBar` across all windows/dialogs, a custom WPF **Color Picker** (`Hex` / `RGB` / HSV / quick swatches), customizable **UI Font**, and crisp `Display` / `ClearType` text rendering for `125%+` DPI scaling.
* **Smart Font Resolution & Fallback:** Defaults to `Rubik` — uses the locally installed Windows font first if available, otherwise downloads Google Fonts once into `%AppData%\Kashaf\fonts_v2\`, with `Tahoma` → `Segoe UI` fallback.
* **Simplified `Dismiss Mode`:** Choose cleanly between `After timer`, `When mouse moves away`, `Timer or mouse away`, or `Manual only (Close / Esc)`.

### Translation Providers & Offline Local LLM
* **Free Built-In Providers (No API Key Required):** **Bing** (default), **Microsoft Translator** (default fallback), and **Google Translate**, with chunking for long text and an in-memory LRU cache.
* **Built-In `llama-server.exe` Runner:** Start and stop `llama.cpp`'s server directly from Settings with configurable `Port`, `GPU Layers (-ngl)`, `Ctx Size (-c)`, `Extra CLI Args`, and auto-start on launch.

---

## Requirements
* **Windows 10 (19041+)** or **Windows 11**
* [.NET 10 Desktop Runtime (LTS)](https://dotnet.microsoft.com/download/dotnet/10.0) (or `.NET 9` / `.NET 11` Desktop Runtime)
* At least one **Windows OCR** language pack installed for your source language (e.g. `en-US`)

---

## Running Offline Local LLM with `llama.cpp` (Examples)

You can run any `GGUF` model completely offline using [llama.cpp](https://github.com/ggml-org/llama.cpp):

### Option 1: Built-In Runner in Kashaf Settings (Recommended)
1. Open **Settings → General → Languages & Translator**.
2. Select **Local LLM (llama-server)** as the `Translation Provider`.
3. Under **Local `llama.cpp` Server Runner**:
   * Set the path to `llama-server.exe` (e.g. `C:\src\llama\b12387\bin\llama-server.exe`).
   * Browse to your `.gguf` model file.
   * Set `Port` to `8080`, `GPU Layers (-ngl)` to `99`, and `Ctx Size (-c)` to `4096`.
   * Click **Start Server** (or enable **Auto-start**).

### Option 2: Manual CLI Launch

**Example 1 — `gemma-4-E4B-it-Q4_K_M.gguf` (general instruction-tuned model):**
```powershell
C:\src\llama\b12387\bin\llama-server.exe -m "E:\GGUFs\gemma-4-E4B-it\gemma-4-E4B-it-Q4_K_M.gguf" --host 127.0.0.1 --port 8080 -ngl 99 -c 4096
```

**Example 2 — `plamo-3-translate-0.8b-Q4_K_M.gguf` (dedicated fast translation model):**
This model reads the target language from `chat-template-kwargs` rather than the system prompt, so pass `--chat-template-kwargs` (also works in Kashaf's **Extra CLI Args** field):
```powershell
C:\src\llama\b12387\bin\llama-server.exe -m "E:\GGUFs\plamo-3-translate-0.8b\plamo-3-translate-0.8b-Q4_K_M.gguf" --host 127.0.0.1 --port 8080 -ngl 99 -c 4096 --chat-template-kwargs "{\"target_lang\":\"ar\"}"
```

### Benchmarking & Testing Models
Use the included PowerShell test script to measure translation latency, newline preservation, and `<span id="k...">` highlight tag preservation:
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\test-llama-translation.ps1" -ModelFilter "plamo" -ExtraArgs '--chat-template-kwargs "{\"target_lang\":\"ar\"}"'
```

---

## Usage
1. Launch `Kashaf.exe` — Settings opens on launch (enable **Start minimized to tray** if preferred).
2. Select a profile or leave **Auto-Switch** enabled to switch automatically per game/browser.
3. Hold **Shift** (or your custom shortcut), drag over the text you want to translate, and release.
4. Press **Esc** while dragging to cancel, or dismiss the translation popup according to the active profile's **Dismiss Mode**.

> **Fullscreen Games Note:** Kashaf works over **Borderless Fullscreen** and **Windows 11 Fullscreen Optimizations**. Games running in **True Exclusive Fullscreen** block external floating overlays; switch the game's display mode to **Borderless Fullscreen** for best results.

---

## Building from Source

```powershell
dotnet build Kashaf.csproj -c Release
```

Output executable: `bin\Release\net9.0-windows10.0.19041.0\Kashaf.exe`

---

## Configuration & Data Files
* **Settings & Profiles:** `%AppData%\Kashaf\settings.json` (export/import via **Backup & Restore**)
* **Google Fonts cache:** `%AppData%\Kashaf\fonts_v2\`
* **Error log:** `%AppData%\Kashaf\log.txt`

---

## Security, Anti-Cheat & Privacy
* **Anti-Cheat:** Kashaf uses a global low-level keyboard hook (`WH_KEYBOARD_LL`) and topmost transparent overlay windows. Strict kernel-level anti-cheat systems in competitive online games may flag these mechanisms; use with caution or restrict usage via **App Scope**.
* **Privacy:** When using cloud providers (`Bing` / `Microsoft` / `Google`), captured text is sent over HTTPS strictly for translation. For 100% offline privacy, use **Local LLM**.

---

## Architecture

```mermaid
graph TD
    A[GlobalHookService WH_KEYBOARD_LL] --> P[Profiles & Auto-Switch]
    P --> B[App Scope & Cursor Visibility]
    B --> C[SelectionOverlayWindow]
    C --> D[ScreenCaptureService LockBits]
    D --> E[OcrService Windows.Media.Ocr]
    D --> S[SmartColorService & HighlightColorService]
    E --> F[TranslationService Manager & Fallback]
    F --> G[Bing / Microsoft / Google / Local LLM]
    L[LlamaServerService] -.-> G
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
