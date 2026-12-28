# Changelog

## 0.5.0

- Continued development from the 0.3.0 baseline to preserve the established HID/controller command path.
- Added four additional trigger presets: soft resistance, maximum resistance, spring resistance and double pulse.
- Added pink, yellow, lime and warm-white lightbar colors.
- Added blue, purple, green and red interface themes.
- Added MP3 selection and conversion to the WAV format used by the existing USB HD-audio/haptics playback.
- Added drag-and-drop installer update workflow with confirmation, silent in-place installation and application restart.
- Fixed a compile error in the updater process launch.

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
