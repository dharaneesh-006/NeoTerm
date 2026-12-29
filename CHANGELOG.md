# Changelog

## NeoTerm 1.0.0 · First stable release

Use your Android phone as a wireless PowerShell display while you code in Zed. Switch keyboard focus with Ctrl + Alt + T and use Esc to return to the editor.

- Install NeoTerm from the Windows x64 MSI or use the portable ZIP.
- Pair once over a shared network and remember your phone and project directory.
- Read the probua.minimal prompt in landscape, scroll with touch or your laptop keyboard and return to live output.
- The pairing label stays white even when the saved choice is locked.
- Existing v0.4 installations can upgrade in place. Close the desktop companion first.

Windows requires the .NET 10 Desktop Runtime x64. The MSI is unsigned. SHA256SUMS lists all three downloads.

## Preview history

## 0.4.0

- Install NeoTerm for the current user with a Windows x64 MSI. Open it from Start or Windows Search.
- Use matching NeoTerm icons on Windows and Android. Minimize to the Windows tray and reopen the running app from Start.
- Refresh the laptop address list automatically and pause when the selected adapter disappears. Reconnect without ending PowerShell.
- Get clearer guidance for invalid addresses, firewall or hotspot problems and saved pairing mismatches.
- Keep existing Android pairings and the probua.minimal prompt. Close the old desktop companion before starting this version.

Windows requires .NET 10 Desktop Runtime x64. The Windows installer is unsigned. Compare downloaded files with SHA256SUMS.

## 0.3

- Bundle Oh My Posh v33.6.1 and the probua.minimal configuration for Windows x64.
- Match the Android palette to the theme's gold, blue, green and red.
- Restore the last project selected on Start. Fall back to the current directory when the saved path is missing.
- Keep existing v0.2 device pairings and the Android signing identity.

## 0.2

- Remember a paired phone and laptop across restarts.
- Browse console history with keyboard shortcuts, the mouse wheel or touch.

## 0.1

- Connect a Windows PowerShell session to a native landscape Android display over local TLS.
- Switch keyboard focus with Ctrl + Alt + T and toggle the Zed terminal when disconnected.
