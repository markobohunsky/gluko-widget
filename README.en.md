<p align="center">
  <a href="README.md">Čeština</a> · <b>English</b>
</p>

<p align="center">
  <img src="docs/ikona.png" width="96" alt="Gluko Widget icon">
</p>

<h1 align="center">Gluko Widget</h1>

<p align="center">
  A widget for Windows 10 and 11 that shows your current glucose from a <b>FreeStyle Libre</b> sensor via a <b>LibreLinkUp</b> account:
  on the desktop, right on the taskbar and as an icon next to the clock. It can follow several children at once.
</p>

<p align="center">
  <a href="https://github.com/markobohunsky/gluko-widget/releases/latest"><b>⬇ Download the installer</b></a> ·
  <a href="CHANGELOG.en.md">Changelog</a> ·
  <a href="#building-from-source">Building</a>
</p>

---

<p align="center">
  <img src="docs/en/widget.png" width="300" alt="Widget with one person">
  &nbsp;&nbsp;
  <img src="docs/en/widget-multi.png" width="390" alt="Widget with three children">
</p>

<p align="center">
  <img src="docs/en/taskbar.png" height="40" alt="Values on the taskbar">
  &nbsp;&nbsp;
  <img src="docs/en/tray-icons.png" height="40" alt="Number icons next to the clock">
</p>

<sub>Screenshots are from demo mode with made-up data.</sub>

## Features

### Glucose display
- **Large value with a trend arrow** (↓ ↘ → ↗ ↑) and the age of the reading (“2 min ago”).
- **Text colour by value.** You set the limit and the colour for five ranges (very low, low, target, high, very high). Pick colours from a palette or type a `#RRGGBB` code.
- **mmol/L or mg/dL.** You can switch with one click from the menu; the thresholds are converted automatically.
- **History graph** for the last 3, 6 or 12 hours, with the target range marked and points coloured by range.
- **Blinking** on very low or very high values (can be turned off).
- **Stale data warning:** a reading older than 15 minutes turns grey and is struck through, so it can't be mistaken for a current one.

### Alerts
- **Very low value** (on by default): a prominent window at the top centre of the screen, a Windows notification and a sound. The window appears even over a full-screen video or windowed full-screen game. It cannot cover a game in exclusive full-screen mode, but the sound still plays.
- Optionally also **low** and **very high** values and **missing sensor data** (after 30 minutes by default).
- An alert repeats while the condition lasts and ends only once the value is a little past the threshold. Everything is set in the **Alerts** section of Settings, which also has a button to test it.

### Where you see glucose
- **Floating desktop widget.** Move it with the mouse and resize it by dragging the corner; the text adapts. It can stay on top and be locked. Opacity and background colour are adjustable.
- **Right on the Windows taskbar**, where Windows 11 shows the weather. The panel follows the taskbar alignment (centred: on the left; left-aligned: on the right next to the clock), can be dragged with the mouse and hides during full-screen games or videos. Open program buttons never cover it: on the classic taskbar it reserves its own space, and on a full Windows 11 taskbar the value moves to the icon by the clock.
- **Number icon next to the clock**, coloured by range. Hover over it to see the name, value, trend and time of the reading.
- Clicking the panel or the icon hides or shows the floating widget, so you can keep glucose on the taskbar only.

### Several children at once
- For parents who follow several people in LibreLinkUp. In Settings or in the **People** menu, tick who you want to see and give them your own names.
- The widget shows **one row per child**: name, value, arrow, small graph and age of the reading.
- On the taskbar the values sit side by side with an initial (`A 7.3 →  T 11.3 ↗  E 3.4 ↘`), and **each child has its own icon by the clock**.
- All children's values are loaded with a single server request.

### Other
- **The password is stored encrypted** in Windows Credential Manager, never in a file.
- **Account protection:** after a wrong password the widget does not keep retrying. If LibreLinkUp temporarily locks the account, the widget waits until the lock expires. During a server outage it keeps trying with a growing delay.
- **Diagnostic log** in `%LOCALAPPDATA%\GlukoWidget\log.txt` helps find the cause of a problem. It contains no e-mail, password or glucose values.
- **Start with Windows** with a single tick.
- **Single-file installer** including the full .NET 10. It installs for the current user only, without administrator rights, and uninstalls the usual way through Windows Settings.
- **10 languages:** Czech, Slovak, English, Polish, German, Hungarian, Spanish, French, Italian and Ukrainian. You choose the language in the installer and can change it later in Settings or in the 🌐 menu.

## Installation

1. Download `GlukoWidget-Setup.exe` from the [latest release](https://github.com/markobohunsky/gluko-widget/releases/latest).
2. Run it. Windows may show “Windows protected your PC” because the program is not digitally signed. Click **More info → Run anyway**.
3. At the top, choose your language (the default is Czech, the list is labelled “Jazyk (Language)”) and click **Install**.
4. In Settings, enter your **LibreLinkUp app e-mail and password** (the follower app, not LibreView), click **Check sign-in and load people**, then **Save**.

**Requirements:** Windows 10 or 11 (64-bit) and a LibreLinkUp account that glucose is shared with from the FreeStyle Libre app. Sensors paired only with a reader or an insulin pump do not send data to LibreLinkUp.

**Updating:** run a newer `GlukoWidget-Setup.exe` and click **Update**. Your settings are kept.

**Uninstalling:** Windows Settings → Apps → Installed apps → Gluko Widget → Uninstall.

## Controls

| Action | How |
|---|---|
| Move the widget | drag it with the mouse |
| Resize | drag the bottom-right corner |
| Refresh now | double-click the widget |
| Menu (people, units, where to show, settings…) | right-click the widget, the taskbar panel or an icon |
| Move the taskbar panel | drag it left or right |
| Hide or show the widget | click the taskbar panel or the icon by the clock |

**Tip:** Windows hides new clock icons under the **^** arrow. Drag them from there onto the taskbar. If the panel covers the weather, turn the weather off in Windows Settings → Personalisation → Taskbar → **Widgets**.

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
# development build and run
dotnet run --project GlukoWidget -- --portable

# demo mode with made-up data (1 to 6 children), in English
dotnet run --project GlukoWidget -- --demo --demo-people 3 --lang en

# installer (a single exe with .NET 10) into the Instalator folder
.\build-installer.ps1
```

| Option | Meaning |
|---|---|
| `--portable` | runs the widget without offering to install |
| `--demo` | demo data, no sign-in |
| `--demo-people N` | number of made-up children in demo mode |
| `--lang code` | demo mode language (`cs`, `sk`, `en`, `pl`, `de`, `hu`, `es`, `fr`, `it`, `uk`) |
| `--demo-mg N` | value of the first child in mg/dL (to test colours) |
| `--demo-alerts` | in demo mode, turns on alerts and adds a gap to the graph |
| `--snapshot file.png` | in demo mode, saves images of the widget, panel and icons, then exits |
| `--uninstall` | uninstalls (used by Windows) |

Project structure:

| File | Contents |
|---|---|
| `LibreLinkClient.cs` | LibreLinkUp communication (sign-in, regions, people, history) |
| `Loc.cs` | languages (all texts and translations) |
| `MainWindow.xaml(.cs)` | floating widget, data refresh, menu |
| `TaskbarPanel.cs` | values on the taskbar |
| `TrayIcon.cs` | number icons by the clock |
| `Alerts.cs` | low/high value and missing data alerts |
| `Log.cs` | diagnostic log |
| `SettingsWindow.cs` | settings window |
| `AppSettings.cs` | settings (`%APPDATA%\GlukoWidget\settings.json`) |
| `CredentialStore.cs` | storing the password in Windows Credential Manager |
| `Installer.cs` | built-in installer and uninstaller |

Code comments are in Czech.

## How it works

The widget signs in the same way as the LibreLinkUp mobile app, through its **unofficial** API (`api.libreview.io`). The account is redirected to the right region automatically (only to servers on an allow-list). Current values for everyone you follow arrive in a single request at the chosen interval (1 minute by default). Graph history is loaded once every 5 minutes.

## Disclaimer

> [!WARNING]
> Gluko Widget **is not a medical device** and is for information only. Make treatment decisions based on your reader, the FreeStyle Libre app or your doctor's advice. Data may be delayed or unavailable.

The project uses an unofficial API that the manufacturer may change at any time. It is not affiliated with Abbott in any way. FreeStyle Libre and LibreLinkUp are trademarks of Abbott.

## License

[MIT](LICENSE)
