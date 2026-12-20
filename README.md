# LT104 TimeSync

Windows utility that synchronizes the local Windows date and time to the color display clock on the Langtu LT104 keyboard.

## Scope

This project targets the wired LT104 variant identified as USB VID `0C45`, PID `8009`. It uses the keyboard's HID control interface with Usage Page `0xFF13`, Usage `0x0001`, and 65-byte Feature Reports.

The protocol reference is the LT104-specific open source project [iiaiiappa/lt104-keyboard-linux](https://github.com/iiaiiappa/lt104-keyboard-linux). The Windows implementation uses the native `hid.dll` API and does not require a resident process, tray icon, or vendor GUI.

## Features

- `inspect` enumerates the matching HID control interface without writing to the device.
- `dry-run` builds and prints the clock packets without writing to the device.
- `sync` sends one clock synchronization sequence and exits.
- Logs are written to `%LOCALAPPDATA%\LT104-TimeSync\sync.log`.
- The login task runs as the current user with limited privileges and exits after one synchronization.

## Build

Requires the .NET 8 SDK on Windows.

```powershell
dotnet build .\src\Lt104TimeSync\Lt104TimeSync.csproj -c Release
dotnet publish .\src\Lt104TimeSync\Lt104TimeSync.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
```

## Run

```powershell
.\publish\Lt104TimeSync.exe inspect
.\publish\Lt104TimeSync.exe dry-run
.\publish\Lt104TimeSync.exe sync
```

`sync` should only be used with a confirmed LT104 wired device. A transport acknowledgement confirms the HID exchange. The display itself should be checked to confirm that the shown time changed.

## Install the login task

Run PowerShell as Administrator once to create the task:

```powershell
.\install-task.ps1
```

The task is hidden, triggers at the current user's logon with a short random delay, runs with limited privileges, and starts no background service. Remove it with:

```powershell
.\uninstall-task.ps1
```

## Privacy and safety

The repository contains no personal Windows username, local user profile path, device instance path, logs, or compiled binaries. The scripts derive paths from the checked-out project directory and the Windows local application data location at runtime.

The program does not change Windows system time, NTP settings, keyboard firmware, or the vendor driver installation.

## Compatibility

Only the wired `0C45:8009` interface has been verified. 2.4 GHz and Bluetooth modes are outside the current verification scope. Other Langtu or keyboard models must not be assumed compatible.

## License

MIT. See [LICENSE](LICENSE).
