# Changelog — WebSdrCatSync

## 0.3.2 — 2026-12-16

- Sync now establishes the initial WebSDR state from the radio and ignores transient WebSDR updates until that initialization completes, preventing an opening page from retuning the radio.
- Build verification: PASS with `dotnet build WebSdrCatSync.csproj --configuration Release -p:Platform=x86`; artifact: `bin/x86/Release/net10.0-windows/WebSdrCatSync.dll`. One pre-existing `WindowsBase` assembly-version conflict warning remains. Packaging verification: PASS with `dotnet publish WebSdrCatSync.csproj --configuration Release --runtime win-x86 --self-contained true -p:Platform=x86 --output artifacts\\publish\\win-x86` and `ISCC.exe installer\\WebSdrCatSync.iss`; installer: `artifacts/installer/WebSdrCatSync-0.3.2-Setup.exe`. Manual validation: pending; verify that enabling Sync or starting with saved Sync enabled never writes the initial WebSDR state to the radio.
- Published the unsigned Inno Setup installer and self-contained `win-x86` ZIP with GitHub Release `v0.3.2`.
- Added a Favorites editor in the Web SDR Control panel, with add, remove, and move-up/move-down actions. Favorites no longer receive a fixed default entry.
- Build verification: PASS with `dotnet build WebSdrCatSync.csproj --configuration Release -p:Platform=x86`; artifact: `bin/x86/Release/net10.0-windows/WebSdrCatSync.dll`. One pre-existing `WindowsBase` assembly-version conflict warning remains. Manual UI validation: pending.
- Packaging verification: PASS with `dotnet publish WebSdrCatSync.csproj --configuration Release --runtime win-x86 --self-contained true -p:Platform=x86 --output artifacts\\publish\\win-x86` and `ISCC.exe installer\\WebSdrCatSync.iss`; installer: `artifacts/installer/WebSdrCatSync-0.3.1-Setup.exe`. Manual installation validation: pending.
- Added a top-level `Release/` folder and prominent download links so the Inno
  Setup installer is discoverable from the repository home page. Generated
  installer binaries remain GitHub Release assets and are not committed.

## 0.3.1 — 2026-12-01

- Removed the temporary "Browser Compatibility Test" wording from the application window title.
- Build verification: PASS with one pre-existing `WindowsBase` assembly-version conflict warning.
- Generated the unsigned Inno Setup installer `WebSdrCatSync-0.3.1-Setup.exe` and published it with the `win-x86` ZIP package.
- Manual UI validation: pending.

## 0.3.0 — 2026-12-01

- Added the MIT license.
- Removed generated build output, temporary logs, and pre-Git source snapshots from the project tree.
- Consolidated public documentation.
- Disabled WebView2 DevTools in the distribution build because the development command was removed from the UI.
- Shortened the window title to the semantic application version, without publish metadata.
- Added the application icon to the executable, installer, shortcuts, and Windows installed-app entry.
- Generated the unsigned Inno Setup installer `WebSdrCatSync-0.3.0-Setup.exe`.
- Manual validation: installation, installed-app registration, window title, shortcuts, and icon — PASS, as reported by the maintainer.

## 0.3.0-preview.20 — 2026-12-01

- Browser panel language follows `CultureInfo.CurrentUICulture`: Portuguese for `pt-*`, English fallback for other cultures.
- CAT terminology remains in English.
- Navigation-arrow buttons use automatic sizing and DPI-aware padding.
- Manual validation: PASS, as reported by the maintainer.

## 0.3.0-preview.19 — 2026-11-29

- Mute on TX remains enabled and retains its saved preference before the first TX/RX status read.

## 0.3.0-preview.18 — 2026-11-29

- Sync retains its saved state and remains enabled across ordinary web pages and incompatible receivers.

## Historical note

Development before the first Git commit used numbered preview builds from `0.2.0` through `0.3.0-preview.20`. The validated features above supersede older, incremental UI and diagnostic notes.
