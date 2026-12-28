# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.2.0

- Finds the standard DualSense through HID (USB and Bluetooth), instead of relying on the WMI VID_054C string.
- Automatically connects to the first detected controller and reconnects when it appears.
- Sends standard rumble commands.
- Sends adaptive-trigger effects: resistance, pulse and reset.
- Changes the lightbar color.
- Turns the microphone LED on and off.
- Includes a custom application and installer icon.
- Russian dark PS-style interface.

## Bluetooth notes

Bluetooth HID is detected separately from USB by the HID report length. The current controller API supports standard rumble, trigger effects, lightbar and microphone LED over Bluetooth. Full-resolution audio haptics from WAV are USB-only in the current API; they are not advertised as working over Bluetooth.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.
