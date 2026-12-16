# WebSdrCatSync

WebSdrCatSync is a Windows desktop application that keeps a local amateur-radio transceiver and a remote WebSDR receiver synchronized through OmniRig and an embedded WebView2 browser.

The application preserves the receiver's native web interface. Tuning, mode selection, bands, filters, waterfall controls, and audio remain functions of the WebSDR page itself.

Portuguese documentation: [README.pt-BR.md](README.pt-BR.md).

## Download and install

The current installer and portable package are available from the
[Release](Release/README.md) folder and the
[GitHub Releases page](https://github.com/ptarsobastos/WebSdrCatSync/releases).

For a normal Windows installation, download
[WebSdrCatSync-0.3.2-Setup.exe](https://github.com/ptarsobastos/WebSdrCatSync/releases/download/v0.3.2/WebSdrCatSync-0.3.2-Setup.exe).
The Inno Setup installer is unsigned; Windows may display a SmartScreen warning.



## Features

- Embedded HTTP/HTTPS browser powered by Microsoft Edge WebView2 Evergreen.
- Native WebSDR interaction: no application-created click-to-tune control.
- Automatic WebSDR state monitoring after each navigation.
- OmniRig Rig1/Rig2 selection and access to the official OmniRig Settings dialog.
- Bidirectional frequency and mode synchronization when **Sync** is enabled.
- Supported initial modes: LSB, USB, AM, CW, and FM.
- Optional **Mute on TX** that mutes only embedded-browser audio after OmniRig confirms TX.
- Persistent local preferences: favorites, last address, zoom, Rig selection, Sync, Mute on TX, and window geometry.
- Favorite editor: add HTTP/HTTPS addresses, remove entries, and reorder the menu. No fixed favorite is inserted.
- Browser panel localization from `CultureInfo.CurrentUICulture`: Portuguese for `pt-*`, English fallback for other cultures. CAT terminology remains in English.

## Safety boundaries

- WebSdrCatSync never sends PTT or transmit commands.
- It does not open the serial port directly; OmniRig is the only CAT path.
- Split, TX VFO, RIT, XIT, bandwidth synchronization, and raw CAT commands are outside the current scope.
- The page never receives native/COM access. Browser scripts are fixed by the application and operate only on the active document.

## Requirements

- Windows 10 or Windows 11.
- Microsoft Edge WebView2 Evergreen Runtime.
- OmniRig, configured by the operator, only when CAT synchronization is needed.
- A radio supported by the installed OmniRig driver.

The current distribution target is self-contained `win-x86`, matching the OmniRig registration found in the validated FT-891 environment.

## Basic use

1. Configure the radio in OmniRig and select **RIG1** or **RIG2** in WebSdrCatSync.
2. Open a WebSDR address in the central browser panel.
3. Wait for the radio status to show **On-line**.
4. Enable **Sync** to synchronize supported frequency and mode changes in both directions.
5. Optionally enable **Mute on TX** to prevent loudspeaker feedback while transmitting.

When Sync starts, the radio's current frequency and mode establish the initial WebSDR state. WebSDR changes detected while its page is still settling do not write back to the radio.

With Sync cleared, both sides remain independent while CAT readings continue to update.

## Local data

User preferences are stored in `%LOCALAPPDATA%\WebSdrCatSync\settings.json`.
OmniRig serial-port, radio-model, and CAT settings are never stored by this application. Diagnostic logs, when generated, remain under `%LOCALAPPDATA%\WebSdrCatSync\diagnostics`.

## Build

Requires the .NET 10 SDK:

```powershell
dotnet build WebSdrCatSync.csproj --configuration Release -p:Platform=x86
dotnet publish WebSdrCatSync.csproj --configuration Release --runtime win-x86 --self-contained true -p:Platform=x86
```

## License

Licensed under the [MIT License](LICENSE).
