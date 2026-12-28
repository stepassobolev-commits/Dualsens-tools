# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.4.0 (development)

- HID discovery and automatic connection over USB/Bluetooth.
- Standard rumble test at maximum motor strength.
- Machine-gun profile with strong pulsed motor recoil and adaptive-trigger pulses.
- Adaptive-trigger profiles: resistance, pulse, bow draw, machine gun, pistol, shotgun and heavy trigger.
- Bluetooth output report layout corrected using the documented DualSense 0x31 report structure: sequence/tag, valid flags, lightbar setup, player LEDs, RGB positions and CRC.
- USB melodies and microphone LED control retained.
- Bluetooth speaker audio is still under development; do not treat it as available in this development build.

## Audio limitation

The current USB haptics implementation requires the Windows Wireless Controller audio endpoint. A separate Bluetooth audio transport is being developed; it is not yet included in this development build.

## Build

GitHub Actions restores the projects, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.
