# Changelog

## 0.6.1

- Corrected the horizontal orientation of the bundled 3D model and adjusted triangle winding after the axis conversion.
- Removed all mouse-drag rotation handlers; controller motion now drives the model through gyroscope readings with smooth frame-time integration.
- Restored the AIM reaction-training mini-game and its controller haptics/trigger feedback.
- Replaced separate microphone LED on/off buttons with a single stateful toggle control.

## 0.6.0

- Added a bundled high-detail DualSense GLB model, replacing the previous primitive-only illustration.
- Added smoothed 3D rotation driven by accelerometer readings and eased manual mouse rotation.
- Added interpolated analog-stick movement and live visual indicators for face buttons, D-pad, sticks, shoulder buttons and triggers.
- Added a render lifecycle that subscribes only while the model view is loaded.
- Added the model to the self-contained application output and installer; no runtime model download is required.
- Preserved the existing HID controls, vibration, general adaptive-trigger tests, color editions, diagnostics and audio features.
- Added explicit CC BY 4.0 attribution for the bundled 3D model.

Note: the 0.6.0 model uses the source mesh geometry with palette-based materials. Physical controller validation and further refinement of independently moving model parts remain future work.

## 0.5.3

- Added a shared, rotatable 3D DualSense model to the main panel, mini-games and controller diagnostics.
- Added saved official and popular controller color editions; the app theme follows the selected edition.
- Added live button, stick, trigger, gyro and accelerometer diagnostics.
- Reworked MP3 playback: USB uses streamed 48 kHz signed 32-bit PCM; Bluetooth MP3 uses the experimental Opus audio transport.
- Restore the selected lightbar color and trigger profile after Bluetooth audio reconnects.

## 0.5.2

- Added independent left and right motor tests with adjustable strength from 0 to 255.
- Fixed MP3 file selection so the file picker opens before checking USB-only playback support.
- Preserved the selected RGB lightbar color during Bluetooth arcade and signal melody playback.

## 0.5.1

- Added custom lightbar color input using six-digit RGB HEX values.
- Added an application process-priority mode.
- Documented the distinction between process scheduling priority and exclusive HID ownership.
- Bluetooth speaker/haptics playback remains under implementation; the USB-only audio path is not misrepresented as Bluetooth-compatible.

## 0.5.0

- Continued development from the established DualSense tools 0.5.0 baseline.
- Added additional adaptive-trigger presets, more lightbar colors, interface themes, MP3 conversion for USB HD audio/haptics, and drag-and-drop installer updates.

## 0.4.1 (development)

- Corrected the Bluetooth output CRC32 seed/final inversion and shifted adaptive-trigger payloads to their proper Bluetooth offsets.
- Added synchronized vibration accents to Bluetooth melodies, using the same HID session as the speaker stream and restoring the active trigger profile after playback.
- Prefer the supported USB HID interface when both USB and Bluetooth paths are enumerated, and display the actual HID open exception instead of assuming Steam is responsible.
- Guarded USB HD-haptics playback when the Windows Wireless Controller audio endpoint is unavailable.

## 0.4.0 (development)

- Replaced the prebuilt NuGet API dependency with a locally maintained source project so Bluetooth HID output reports can be corrected and audited.
- Corrected the Bluetooth DualSense output report header, sequence/tag bytes, lightbar/player-LED flags, RGB field offsets and CRC placement.
- Removed the previous reflection-based `bt_initialized` workaround; it did not repair the malformed Bluetooth report.
- Increased the standard rumble test to maximum motor values.
- Hardened the controller output lifecycle by removing the unused input polling thread and serializing output writes/disposal.
- Corrected USB lightbar report fields and valid flags; RGB values now occupy the documented common-report offsets.
- Added a visible selected-state highlight for the active trigger profile.
- Added an experimental direct Bluetooth audio transport using Opus-encoded DualSense audio reports; it must still be validated on a physical controller.
- Bluetooth melody playback temporarily releases and reconnects the regular HID controller session to avoid competing output writers.

## 0.3.0

- Added more lightbar color presets and re-armed the Bluetooth lightbar update flag before sending a new color.
- Added generated short melodies for the DualSense speaker and haptic feedback channel over USB.
- Added an explicit Bluetooth limitation notice for speaker audio.

## 0.2.0

- Replaced WMI-only detection with HID discovery for the standard DualSense over USB and Bluetooth.
- Added real controller output commands for standard rumble, adaptive trigger test effects, lightbar color and microphone LED.
- Added a custom application icon and redesigned the Russian control dashboard.
- Added automatic controller scanning and reconnect attempts.


## 0.6.2
- Added the missing controller input-reading thread.
- Reworked the app shell and navigation to a PlayStation-inspired dark interface.
- Added configurable adaptive-trigger profiles and separate L2/R2 targeting.
- Corrected the 3D model axis mapping.


## 0.6.3
- Added interactive stick, adaptive-trigger and haptic demonstration panels.
- Added L3/R3 haptic confirmation in diagnostics.
- Improved dropdown readability and reduced bright hover/selection effects across the interface.
- Updated mini-game labels and instructions to focus on timing and controller precision.
