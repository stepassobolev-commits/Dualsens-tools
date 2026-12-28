# Changelog

## 0.2.0

- Replaced WMI-only detection with HID discovery for the standard DualSense over USB and Bluetooth.
- Added real controller output commands for standard rumble, adaptive trigger test effects, lightbar color and microphone LED.
- Added a custom application icon and redesigned the Russian control dashboard.
- Added automatic controller scanning and reconnect attempts.

Known limitation: high-definition audio haptics from WAV are not implemented in this version; the current API supports those over USB only.
