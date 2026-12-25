# Tasky

A dock-style replacement for the Windows taskbar, with desktop widgets, a control panel and its own start menu.

## Install
Run `Kur.bat`. Tasky is built from source and installed to `C:\taskybydannoglobal`.

## Changes made to your system
- Hides the Windows taskbar while running and restores it on exit.
- Adds itself to Windows startup (can be turned off from the dock menu).
- Opens the Tasky menu when the Windows key is pressed alone (keyboard hook; keys are not recorded).

## Uninstall
Run `Kaldir.bat`.

## Privacy
Tasky collects no personal data. For weather, it sends the selected city name and coordinates
to [open-meteo.com](https://open-meteo.com). To disable this, add `weather=0` to
`%APPDATA%\Tasky\settings.ini`. Clicking the weather button opens a web search in your browser.

## Code signing policy
Releases are not signed yet. An application to the SignPath Foundation is planned.

- Author, reviewer and approver: [hudopl](https://github.com/hudopl)
