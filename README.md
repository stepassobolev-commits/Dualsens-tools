# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.5.1

- Builds on the installed 0.5.0 release.
- Adds custom lightbar RGB input using HEX values (for example `36A2FF`) in addition to the preset colors.
- Adds a process-priority mode that gives the application more CPU scheduling priority while it is running.
- Important: Windows process priority does not provide exclusive HID access and cannot prevent Steam, DSX, or another controller utility from sending commands to the same controller.
- Bluetooth audio/haptics requires a separate Opus/HID streaming transport; the current USB audio API cannot provide it. This is being handled as a dedicated implementation rather than pretending USB playback works wirelessly.

## Retained legacy capabilities

The repository retains the earlier Bluetooth HID/Opus transport and the local DualSense API source project, including its license. Bluetooth speaker output is experimental and must be validated on physical hardware. The USB HD-audio/haptics path and MP3 conversion require the Windows Wireless Controller audio endpoint.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.


## Historical versions

The complete source history for versions 0.2.0, 0.3.0, 0.4.x, 0.5.0 and 0.5.1 is retained in the Git history and version tags.