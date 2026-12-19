# Changelog

[Čeština](CHANGELOG.md) · **English**

All notable changes to Gluko Widget.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow [Semantic Versioning](https://semver.org/).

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

[1.3.1]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.3.1
[1.3.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.3.0
[1.2.0]: https://github.com/markobohunsky/gluko-widget/releases/tag/v1.2.0
