# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.4.0 (development)

- HID discovery and automatic connection over USB/Bluetooth.
- Standard rumble test at maximum motor strength.
- Machine-gun profile uses adaptive-trigger pulses only; controller vibration motors remain off.
- Adaptive-trigger profiles: resistance, pulse, bow draw, machine gun, pistol, shotgun and heavy trigger.
- Bluetooth output report layout corrected using the documented DualSense 0x31 report structure: sequence/tag, valid flags, lightbar setup, player LEDs, RGB positions and CRC.
- USB melodies and microphone LED control retained.
- Experimental Bluetooth speaker melody transport using Opus audio reports; not yet validated on physical hardware.

## Audio limitation

The current USB haptics implementation requires the Windows Wireless Controller audio endpoint. Bluetooth playback is sent through a separate HID/Opus path. It is experimental and needs confirmation on the actual controller.

## Build

GitHub Actions restores the projects, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.


## Third-party code

The locally bundled Wujek Dualsense API source is distributed under GPL-3.0; see `src/DualSenseApi/LICENSE.txt`. Third-party NuGet packages retain their own licenses.
