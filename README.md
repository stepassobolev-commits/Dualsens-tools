# DualSense tools

Windows 10/11 x64 application for controlling a Sony DualSense controller.

## Version 0.4.0 (development)

- Based on the working 0.3.0 controller connection and HID command path.
- Existing USB/Bluetooth connection, standard rumble, trigger profiles, lightbar and microphone LED controls retained.
- Added extra adaptive-trigger strength presets and additional lightbar colors.
- Added selectable interface palettes: blue, purple, green and red.
- Added MP3 file selection and conversion to a 48 kHz stereo float WAV for the existing DualSense haptic playback path.
- Added drag-and-drop installer update: drop a file named `DualSense-tools-Setup-*.exe` onto the application, confirm, and the helper closes the app, runs the installer silently over the existing installation, then restarts the app.

## Audio limitation

The current Wujek Dualsense API implementation plays WAV audio haptics only when the controller is connected over USB. Windows must expose the controller's "Wireless Controller" audio output device. Audio over Bluetooth is not supported by this library. MP3 support converts the selected file for that same USB audio/haptics path; it does not create full-frequency tactile playback on the ordinary rumble motors.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The installer is attached to the GitHub Release.
