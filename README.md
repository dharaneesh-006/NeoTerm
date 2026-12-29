<p align="center">
  <img src="docs/neoterm.svg" width="100%" alt="NeoTerm. Code on your laptop and read PowerShell output on your phone." />
</p>

<p align="center">
  <a href="#get-started"><strong>Get started</strong></a> ·
  <a href="#controls">Controls</a> ·
  <a href="#under-the-hood">How it works</a> ·
  <a href="#build-from-source">Build from source</a>
</p>

**NeoTerm turns an Android phone into a wireless display for a Windows PowerShell session.** Keep Zed full-screen, send a command with your laptop keyboard, then switch back to editing while the phone follows the output.

## Get started

| Platform | Download v0.3 | Requirements |
| --- | --- | --- |
| Laptop | [Windows companion](dist/NeoTerm-Windows-0.3.zip?raw=true) | Windows 11 x64 and [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) |
| Phone | [Android APK](dist/NeoTerm-0.3.apk?raw=true) | Android 9 or newer |

[SHA-256 checksums](dist/SHA256SUMS) · [Release notes](CHANGELOG.md)

1. **Join the same network.** Your phone’s hotspot works. Start with a trusted network that allows devices to reach each other.
2. **Start the companion.** Extract the entire ZIP, launch `NeoTerm.exe`, select your Zed project and the laptop's Wi-Fi IPv4 address. For future connections, select **Remember this phone** before clicking **Start**.
3. **Connect the display.** Install the APK, enter the laptop IP and pairing code, select **Remember this laptop**, then tap **Connect display**. Rotate the phone to landscape if needed.
4. **Try the terminal.** Focus Zed, press **Ctrl + Alt + T** and wait for the mint **PHONE INPUT** strip. Type `1..65 | ForEach-Object { echo LINE-$_ }` to try scrolling. Press **Esc** to resume editing.

On your next connection, start the Windows companion and confirm the IP on Android. Leave the pairing code blank. If you already paired both devices in v0.2, install the APK over the old version and start the new companion after closing the old one.

## Controls

| Input | Result |
| --- | --- |
| Ctrl + Alt + T | Switch keyboard focus between your editor and the phone terminal |
| Esc | Return focus to the previous window |
| Ctrl + ↑ / ↓ | Scroll one line while phone input is active |
| Laptop wheel | Scroll three lines per notch while phone input is active |
| Phone swipe or phone mouse wheel | Browse previous output |
| Ctrl + End or tap the history footer | Jump to live output |
| Android Back | Disconnect the display and keep the Windows shell running |

When the phone is unavailable and Zed has focus, the shortcut sends Zed’s default terminal panel toggle. The mobile session is independent of Zed’s integrated terminal. Closing the Windows companion stops its shell and child processes.

## The prompt

NeoTerm ships with [Oh My Posh](https://ohmyposh.dev/) and its [probua.minimal configuration](src/probua.minimal.omp.json). The first line shows the user, host, working directory and Git context. The second line changes from gold to blue after a failed command. The prompt is scoped to NeoTerm and leaves your PowerShell profile alone.

Windows saves the folder selected at **Start** in `%LOCALAPPDATA%\NeoTerm\project.txt`. Drop a folder on the executable to override it. If a saved directory disappears, the companion uses its working directory. Running `cd` in the shell leaves the saved selection unchanged.

## Under the hood

| Component | Implementation |
| --- | --- |
| [Windows host](src/Desk.cs) | C# and WinForms handle focus, hotkeys and pairing |
| [Shell](src/Shell.cs) | Win32 console buffer holds 500 rows, including the 90 × 21 viewport |
| [Transport](src/Network.cs) | TLS over TCP sends changed rows, cursor position and connection checks |
| [Android display](src/DisplayActivity.java) | Native Canvas renders the visible cells and sends scroll requests |

Only the laptop supplies shell input. The Android app has no remote command interface. It disconnects when backgrounded and respects the phone’s screen timeout. Unchanged frames carry no display payload. Connection checks still run while idle.

### Pairing and privacy

The Windows app listens on the selected interface at TCP port 48765. Keep the pairing code private and avoid port forwarding. Windows stores a remembered pairing with current-user DPAPI. Android encrypts its saved credential using an Android Keystore key and checks the laptop certificate when reconnecting.

To revoke a lost phone, use **Forget phone** on Windows. To replace a pairing, forget both devices and pair again. The folder preference is stored separately.

### Troubleshooting

- **Connection fails** — Check the laptop’s hotspot address, Windows firewall rule and hotspot client isolation. If the certificate changed, reset the pairing on both devices.
- **Shortcut unavailable** — Quit the old companion or any other application that registered Ctrl + Alt + T.
- **Plain PowerShell prompt** — Extract the complete ZIP. Keep the theme JSON and Oh My Posh executable next to NeoTerm.
- **Output looks different** — The display uses 16 colours. Wide glyphs and full-screen terminal interfaces can render differently from a desktop terminal.

## Build from source

Use Windows, .NET 10 SDK, Python 3, JDK 21 and Android SDK platform 34 with build-tools 34.0.0. Run the following from the repository root.

```powershell
python fetch-posh.py
dotnet build src -c Release -o outputs/windows
```

The fetch script verifies the SHA-256 digest of Oh My Posh v33.6.1 before writing the portable executable. For Android, set `JAVA_HOME` and `ANDROID_HOME` to your installed tools. With PowerShell 7, supply a private local signing password of at least six characters.

```powershell
$env:NEOTERM_SIGN_PASS = Read-Host "Local signing password" -MaskInput
try {
    .\src\android.ps1 -sdk $env:ANDROID_HOME
} finally {
    Remove-Item Env:NEOTERM_SIGN_PASS
}
```

Keep `build/local.p12` private and backed up. A self-signed build cannot replace an APK signed by a different key.

### Run the checks

```powershell
Start-Process .\outputs\windows\NeoTerm.exe -ArgumentList '--test' -Wait
Start-Process .\outputs\windows\NeoTerm.exe -ArgumentList '--loopback' -Wait
Get-Content .\outputs\windows\test.log, .\outputs\windows\link.log
```

The checks exercise folder restoration, PowerShell input, idle frames, TLS pairing, rejection of an unknown credential, reconnection and scrolling. The loopback test uses a disposable pairing. Test hotkeys, gestures and orientation on physical devices before distributing a new build.

---

Built by [Dharaneesh S P](https://github.com/dharaneesh-006). Oh My Posh and the bundled theme are distributed under the [upstream MIT license](src/OhMyPosh-LICENSE.txt).
