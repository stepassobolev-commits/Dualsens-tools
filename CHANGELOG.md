# Changelog

## 0.4.0 (development)

- Replaced the prebuilt NuGet API dependency with a locally maintained source project so Bluetooth HID output reports can be corrected and audited.
- Corrected the Bluetooth DualSense output report header, sequence/tag bytes, lightbar/player-LED flags, RGB field offsets and CRC placement.
- Removed the previous reflection-based `bt_initialized` workaround; it did not repair the malformed Bluetooth report.
- Increased the standard rumble test to maximum motor values.
- Added strong pulsed motor recoil to the machine-gun profile; press the profile button again or use Stop to turn it off.
- Added an experimental direct Bluetooth audio transport using Opus-encoded DualSense audio reports; it must still be validated on a physical controller.
- Bluetooth melody playback temporarily releases and reconnects the regular HID controller session to avoid competing output writers.

## 0.3.0

- Added additional adaptive-trigger presets: bow draw, machine gun, pistol, shotgun and heavy trigger.
- Added more lightbar color presets and re-armed the Bluetooth lightbar update flag before sending a new color.
- Added generated short melodies for the DualSense speaker and haptic feedback channel over USB.
- Added an explicit Bluetooth limitation notice for speaker audio.

## 0.2.0

- Replaced WMI-only detection with HID discovery for the standard DualSense over USB and Bluetooth.
- Added real controller output commands for standard rumble, adaptive trigger test effects, lightbar color and microphone LED.
- Added a custom application icon and redesigned the Russian control dashboard.
- Added automatic controller scanning and reconnect attempts.
