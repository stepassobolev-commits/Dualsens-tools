# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.5.1

- Builds on the installed 0.5.0 release.
- Adds custom lightbar RGB input using HEX values (for example `36A2FF`) in addition to the preset colors.
- Adds a process-priority mode that gives the application more CPU scheduling priority while it is running.
- Important: Windows process priority does not provide exclusive HID access and cannot prevent Steam, DSX, or another controller utility from sending commands to the same controller.
- Bluetooth audio/haptics requires a separate Opus/HID streaming transport; the current USB audio API cannot provide it. This is being handled as a dedicated implementation rather than pretending USB playback works wirelessly.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.
