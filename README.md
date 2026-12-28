# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.3.0

- HID discovery and automatic connection over USB/Bluetooth.
- Standard rumble test.
- Adaptive-trigger profiles: resistance, pulse, bow draw, machine gun, pistol, shotgun and heavy trigger.
- Lightbar color presets, including blue, purple, red, white, green, cyan and orange.
- Bluetooth lightbar update flag is re-armed for subsequent color changes.
- Generated short melodies for the controller speaker and HD haptics over USB.
- Microphone LED control.

## Audio limitation

The current Wujek Dualsense API implementation plays WAV audio haptics only when the controller is connected over USB. Windows must expose the controller's "Wireless Controller" audio output device. Audio over Bluetooth is not supported by this library.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.
