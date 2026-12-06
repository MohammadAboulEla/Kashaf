# Malwarebytes False Positive Investigation Report (`MachineLearning/Anomalous.100%`)

**Project:** Kashaf (formerly `Ocri`)  
**Date:** 2026-12-06  
**Target Framework:** `net9.0-windows10.0.19041.0` (WPF + Windows Forms, `WinExe`)  
**Flagged Binary:** `Kashaf.exe` / `Kashaf.dll` (`.NET 9` WPF)  
**Detection Name:** `MachineLearning/Anomalous.100%` (Malwarebytes `5.8.1.409`, Update Package `1.0.117854`, engine `shuriken`)

---

## 1. Problem Statement

During earlier development under the name `Ocri` in its original folder, Malwarebytes did not flag the application. Immediately after renaming the project from `Ocri` to `Kashaf`, relocating the project directory to `E:\programing\go\Kashaf`, and adding an application icon (`Assets\appicon.ico`), Malwarebytes began quarantining `Kashaf.exe` with `MachineLearning/Anomalous.100%`.

---

## 2. Environment & Build Architecture

- In `.NET 9` (without `PublishSingleFile`), C# application logic is compiled into the managed assembly `Kashaf.dll`.
- `Kashaf.exe` (~155–176 KB) is the standard Microsoft `.NET 9` native AppHost wrapper with embedded PE resources (manifest, version info, and optional icon).

---

## 3. Troubleshooting Attempts & Results

| # | Action Taken | Build Configuration | Malwarebytes Result |
|---|--------------|---------------------|---------------------|
| 1 | Renamed `Ocri.csproj` to `Kashaf.csproj`, updated all C#/XAML namespaces (`Ocri` -> `Kashaf`), removed legacy `Ocri` migration code from `SettingsService.cs` and `StartupService.cs`, deleted `bin/` and `obj/`. | Debug (`dotnet build`) | **Flagged** (`MachineLearning/Anomalous.100%`) |
| 2 | Added PE assembly metadata to `Kashaf.csproj` (`Version`, `AssemblyVersion`, `FileVersion`, `Authors`, `Company`, `Description`, `Copyright`). | Release (`dotnet build Kashaf.csproj -c Release`) | **Flagged** |
| 3 | Changed `<Product>` in `Kashaf.csproj` from Arabic/Unicode (`كشّاف (Kashaf)`) to pure ASCII (`Kashaf`). | Release | **Flagged** |
| 4 | Regenerated `Assets\appicon.ico` from `Assets\appicon.png`, shrinking it from **136,257 bytes** (with a 125.7 KB `256x256` frame) to **20,856 bytes** (`16x16`, `32x32`, `48x48`, `64x64` PNG-compressed frames). | Release | **Flagged** |
| 5 | Temporarily commented out `<ApplicationIcon>Assets\appicon.ico</ApplicationIcon>` in `Kashaf.csproj` and performed a clean `--no-incremental` build (`Kashaf.exe` = 155,648 bytes). Restored `<ApplicationIcon>` afterward. | Release (`--no-incremental`) | **Flagged** |
| 6 | Created a brand-new WPF project from scratch at `D:\programing\go\Kashaf` via `dotnet new wpf`, rewrote all 35 source/asset files cleanly from content (no file copy, no `.git`, no NTFS metadata), and built from scratch. | Release | **Flagged** |
| 7 | Audited all translation providers in `Services\Translators\` (`BingTranslationProvider.cs`, `GoogleTranslationProvider.cs`, `MicrosoftTranslationProvider.cs`, `LocalLlmTranslationProvider.cs`). | Code Audit | **Ruled out** — pure `HttpClient` requests only (no `DllImport`/`LibraryImport`, no `Process.Start`, no embedded `llama.cpp`), and C# code resides in `Kashaf.dll`, not `Kashaf.exe`. |
| 8 | **Isolation Exp 1 (`exp1_helloworld`):** Created an empty Hello-World WPF project named `Kashaf` with identical `.csproj` properties (`dotnet new wpf`). | Release | **Flagged** — `Kashaf.dll` quarantined (`MachineLearning/Anomalous.100%`, SHA-256 `99DBB3BE6EB398ACE7D66CDA56F15ED314A4280B2B12266F5A31806D2585FF52`). |
| 9 | **Isolation Exp 2 (`exp2_ocri_out`):** Built the full Kashaf application with `-p:AssemblyName=Ocri`. | Release | **Flagged** (`exp2_obj` clean; `exp2_ocri_out` flagged). |
| 10 | **Isolation Exp 3 (`exp3_noapphost_out`):** Built the full Kashaf application with `-p:UseAppHost=false` (no `.exe` generated). | Release | **Clean** (`exp3_noapphost_out` and `exp3_obj` both clean). |
| 11 | **App Scope Disabled Test:** Temporarily compiled out `OpenProcess` / `QueryFullProcessImageName` / window inspection APIs in `Services\ForegroundAppService.cs` via `#if ENABLE_APP_SCOPE` (`--no-incremental`). Restored afterward. | Release | **Flagged** — ruled out `ForegroundAppService`. |
| 12 | **Hello-World Build Variants (`variants/`):** Built 4 default-template `dotnet new wpf` variants (`v0_baseline`, `v1_nopdb`, `v2_x64`, `v3_noapphost`) without `Kashaf.csproj` extra properties. | Release | **Clean** — all 4 variants passed Malwarebytes Custom Scan. |
| 13 | **`.csproj` Property Bisect (`bisect/`):** Built 6 isolated Hello-World variants adding one `.csproj` feature each (`b1_winforms`, `b2_manifest`, `b3_icon`, `b4_metadata`, `b5_winsdk`, `b6_all`). | Release | **Isolated** — only `b3_icon` and `b6_all` were flagged; `b1`, `b2`, `b4`, `b5` were **Clean**. |
| 14 | **ICO Format Bisect (`bisect_ico/`):** Generated a standard uncompressed 32-bit BMP/DIB ICO (`16x16`, `32x32`, `48x48`, `15,086` bytes) and tested `ico_bmp`, `fullapp_no_appicon` (without `<ApplicationIcon>` but still embedding the old PNG-encoded `appicon.ico` via `<Resource>`), and `fullapp_bmp_icon` (full app with BMP/DIB `appicon.ico`). | Release | **Resolved** — `ico_bmp`, `appicon_bmp.ico`, and `fullapp_bmp_icon` were **Clean**; `fullapp_no_appicon` was **Flagged**. |

### Malwarebytes Log Excerpt (Exp 1)

- **Version / Update:** Malwarebytes `5.8.1.409`, Components `169.0.5812`, Update Package `1.0.117854`, engine `shuriken`
- **Detection:** `MachineLearning/Anomalous.100%` (Quarantined)
- **File:** `D:\programing\Go\KashafTest\exp1_helloworld\bin\Release\net9.0-windows10.0.19041.0\Kashaf.dll`
- **SHA-256:** `99DBB3BE6EB398ACE7D66CDA56F15ED314A4280B2B12266F5A31806D2585FF52`

---

## 4. Root Cause Analysis

1. **Confirmed Trigger — PNG-Encoded Frames Inside `Assets\appicon.ico`:** The bisect experiments proved that `MachineLearning/Anomalous.100%` (`shuriken`) was triggered specifically by the PNG-compressed icon frames inside `Assets\appicon.ico` embedded into `Kashaf.dll` (via `<Resource Include="Assets\appicon.ico" />`) and `Kashaf.exe` (via `<ApplicationIcon>`).
   - Removing `<ApplicationIcon>` alone (`fullapp_no_appicon`) still left the PNG-encoded `appicon.ico` embedded as a WPF `<Resource>` inside `Kashaf.dll`, which continued to trigger the heuristic.
   - Replacing `Assets\appicon.ico` with standard uncompressed 32-bit BMP/DIB frames (`16x16`, `32x32`, `48x48`, `15,086` bytes) eliminated the high-entropy PNG payload inside the PE/assembly resources.
2. **Ruled-Out Factors:** Application code (`GlobalHookService.cs`, `ForegroundAppService.cs`, `ScreenCaptureService.cs`, `StartupService.cs`, `Services\Translators\*`), project name (`Kashaf` vs. `Ocri`), folder location, `app.manifest`, `UseWindowsForms`, `WindowsSdkPackageVersion`, and assembly metadata were all proven not to be the cause.

---

## 5. Resolution & Recommendations

1. **Applied Fix:** Replaced `E:\programing\go\Kashaf\Assets\appicon.ico` with a standard uncompressed 32-bit BMP/DIB ICO (`16x16`, `32x32`, `48x48`, `15,086` bytes), cleaned `bin/` and `obj/`, and rebuilt Release cleanly (`0 Warning(s), 0 Error(s)`). Both `ico_bmp` and `fullapp_bmp_icon` scanned **Clean** in Malwarebytes.
2. **Pre-Release Verification:** Continue scanning release binaries on [VirusTotal](https://www.virustotal.com/) before publishing.
3. **Distribution Best Practice:** For public GitHub releases, consider signing release executables with a Code Signing certificate (e.g., via [SignPath.io](https://signpath.io/) for open-source projects or Azure Trusted Signing) to prevent future heuristic false positives across AV updates.
