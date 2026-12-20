# Changelog

[Čeština](CHANGELOG.md) · **English**

All notable changes to Gluko Widget.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow [Semantic Versioning](https://semver.org/).

## [1.4.0] – 2026-12-20

Fixes and alerts based on the audit in [issue #1](https://github.com/markobohunsky/gluko-widget/issues/1). Thank you!

### Added
- **Very low glucose alert** that stays visible even over full-screen apps: a prominent window at the top centre of the screen, a Windows notification and a sound. On by default.
- Optional alerts for low and very high values and for missing sensor data (after 30 minutes by default).
- An alert repeats while the condition lasts (every 15 minutes by default) and ends only once the value is a little past the threshold, so it doesn't flicker around the limit. Settings are in the new **Alerts** section, with a button to test them.
- Diagnostic log in `%LOCALAPPDATA%\GlukoWidget\log.txt` (only the kind of operation and errors, never the e-mail, password, token or glucose values).
- Starting the program a second time opens the running widget's Settings instead of quietly exiting.
- Values load right away after waking from sleep.

### Fixed
- Refreshing no longer stops after a short server outage or an expired session. It stops for good only on a wrong password or unaccepted terms. Other errors are retried with a growing delay (at most 15 minutes).
- Account lock: the widget respects the lock time sent by the server (otherwise it waits 5, 10, 20 and 30 minutes) and does not contact the server at all in the meantime, not even on double-click.
- The account region is checked against a list of allowed servers. The Russian region (`api.libreview.ru`) now works too.
- An incomplete or unexpected server response no longer crashes; you get a clear message instead.
- LibreLinkUp requests are told apart: new terms, new privacy policy and e-mail verification.
- Saving Settings while data is loading can no longer fail, and the new refresh is not dropped.
- The API version now comes from the program, so every update refreshes it.
- Settings are saved safely (to a temporary file first, with a backup), so a crash while writing can't corrupt them. Nonsensical values in `settings.json` are corrected.
- The graph breaks its line where data is missing (sensor warm-up, signal loss).
- A recurring unexpected error shows its dialog only once and is written to the log.
- Sharp rendering with different scaling on multiple monitors (PerMonitorV2 manifest).
- The taskbar panel is lighter on the computer: it reacts to window switches and polls less often.
- Small fixes: network connections are recycled (DNS changes apply without a restart), the password is not kept in memory as part of a key, tray icons release their fonts.

## [1.3.1] – 2026-12-19

### Fixed
- The taskbar panel no longer gets covered by open program buttons when the taskbar fills up.
  - On the classic taskbar (Windows 10 and Windows 10-style taskbars), the panel reserves its own space and the program buttons make room for it. They get the full width back when the widget exits.
  - On the Windows 11 taskbar, the panel hides when the taskbar is full and the value temporarily appears as an icon by the clock. The panel comes back once there is room.
- On the classic taskbar, the panel's default position is always on the right next to the clock (previously it could end up over the Start button).

## [1.3.0] – 2026-12-19

### Added
- **Languages:** Czech, Slovak, English, Polish, German, Hungarian, Spanish, French, Italian and Ukrainian.
- Language choice right in the installer (Czech by default, labelled “Jazyk (Language)”). The installer window switches immediately.
- Language change in Settings (the window switches at once and anything you typed is kept) or quickly from the 🌐 menu.
- Numbers follow the conventions of the chosen language (decimal comma or point).

### Changed
- Uninstalling asks two simple questions (uninstall? also delete settings?), so the texts match the Windows buttons in any language.

## [1.2.0] – 2026-12-19

### Added
- **Following several children at once.** Choose who to show in Settings or in the *People* menu, and give each person your own name.
- With several people, the widget shows a row per child with name, value, trend arrow, small graph and age of the reading.
- On the taskbar the values sit side by side with an initial (more letters are used when initials clash).
- Each child has its own number icon by the clock.
- Blinking on very low or very high values works for each child separately.
- Checking the sign-in in Settings shows the current values of everyone found.
- Demo mode with several children (`--demo-people N`).

### Changed
- Current values for everyone are loaded with a single request and graph history only once every 5 minutes, so the account is under less load.
- When switching between one and several people, the widget grows or shrinks by itself (unless you resized it).
- The “Followed person” and “Display name” options were replaced by a list of people. Settings from older versions are converted automatically.

## 1.1.0 – 2026-12-18

### Added
- **Value right on the Windows taskbar**, where Windows 11 shows the weather. The panel follows the taskbar alignment, can be dragged with the mouse and hides during full-screen apps.
- **Glucose number icon by the clock**, coloured by range, with details on hover.
- *Where to show* option: floating widget, taskbar panel, clock icon (at least one always stays on).
- Clicking the panel or the icon hides or shows the floating widget.
- The same menu on the widget, the panel and the icon.

## 1.0.0 – 2026-12-18

### Added
- First release.
- LibreLinkUp sign-in (automatic region selection, clear error messages).
- Floating widget with a large value, trend arrow, age of the reading and history graph.
- Text colour by five adjustable ranges, mmol/L or mg/dL units.
- Blinking on very low or very high values, stale data warning.
- Adjustable background opacity and colour, always on top, position lock, start with Windows.
- Password stored encrypted in Windows Credential Manager.
- Account protection: sign-in is not retried automatically after a wrong password.
- Single-file installer including .NET 10 (no administrator rights), entry in *Installed apps* and uninstaller.
- Custom app icon.

### Fixed
- Crash when opening Settings on first start (window position not yet saved).

[1.4.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.4.0
[1.3.1]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.3.1
[1.3.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.3.0
[1.2.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.2.0
