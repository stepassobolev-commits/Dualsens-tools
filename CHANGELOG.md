# Changelog

## 0.7.0

- Reworked the interface with a restrained PlayStation 5-inspired visual style.
- Added arbitrary lightbar color selection using hue, saturation and brightness sliders.
- Preserved the v0.3.0 controller feature set and command logic.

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
