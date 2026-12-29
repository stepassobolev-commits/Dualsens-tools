# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.7.0

Version 0.7.0 is based directly on the stable v0.3.0 source.

- Refined PlayStation 5-inspired dark interface.
- Full lightbar color selection with hue, saturation and brightness sliders.
- Existing controller features and command logic from v0.3.0 are retained.

## Audio limitation

The current Wujek Dualsense API implementation plays WAV audio haptics only when the controller is connected over USB. Windows must expose the controller's "Wireless Controller" audio output device. Audio over Bluetooth is not supported by this library.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.
