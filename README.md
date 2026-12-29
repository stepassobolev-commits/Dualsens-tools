# DualSense tools

Windows 10/11 x64 application for controlling and testing a Sony DualSense controller.

## Version 0.6.3

- Added a dedicated DualSense demonstration center for live stick visualization, adaptive-trigger resistance and haptic feedback.
- Added short haptic confirmation when L3/R3 are pressed in the diagnostics view.
- Reworked ComboBox dropdowns, item highlighting, buttons and navigation colors for clearer contrast and less glare.
- Reframed the reaction mini-game as a neutral timing and stick-precision test.

## Version 0.6.2

- Added a dedicated HID input worker so controller buttons, sticks and motion telemetry are actually read while output effects run.
- Reworked the navigation into a PlayStation-inspired left rail and refreshed the dark blue visual system.
- Added adjustable adaptive-trigger profiles with strength control and independent L2/R2 selection.
- Corrected the GLB coordinate mapping to preserve the model's native up/front axes.

## Version 0.6.1

- Replaced the simplified controller illustration with a bundled high-detail GLB DualSense model.
- Added gyro-driven controller rotation without mouse interaction.
- Restored the AIM reaction-training mini-game from the 0.5.x line.
- Added a one-button microphone LED toggle instead of separate on/off commands.
- Added live visual indicators for face buttons, D-pad, sticks, shoulder buttons and triggers.
- Preserved controller color editions, HID connection, vibration controls, general adaptive-trigger tests, MP3/audio experiments and diagnostics from 0.5.x.
- Added the GLB model to the application publish output and installer, so it works without downloading model files at runtime.

The 3D model is provided as geometry with the app's selected color palette and specular highlights. Physical controller testing and further refinement of the 3D interaction remain part of the 0.6.x development cycle.

## 3D model attribution

"Playstation 5 Dualsense" by AHarmlessPotato on Sketchfab:
https://sketchfab.com/3d-models/playstation-5-dualsense-878c1f882808477ab81c2fe86d5a3936

The model is redistributed under the Creative Commons Attribution 4.0 International license (CC BY 4.0). The application code remains separate from the model's license.

## Retained capabilities and limitations

The repository retains the earlier Bluetooth HID/Opus transport and local DualSense API source project, including its license. Bluetooth speaker output is experimental and must be validated on physical hardware. USB HD-audio/haptics and MP3 conversion require the Windows Wireless Controller audio endpoint.

## Build

GitHub Actions restores the NuGet dependencies, publishes a self-contained WPF application and creates an Inno Setup installer. The bundled GLB model is copied into the published application and installer.

## Historical versions

The complete source history for versions 0.2.0, 0.3.0, 0.4.x, 0.5.0, 0.5.1, 0.5.2 and 0.5.3 is retained in Git history and version tags.
