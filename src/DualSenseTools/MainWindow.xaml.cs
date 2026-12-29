using System.Reflection;
using System.Diagnostics;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using HidSharp;
using Wujek_Dualsense_API;

namespace DualSenseTools;

public partial class MainWindow : Window
{
    private const int SonyVendorId = 0x054C;
    private const int DualSenseProductId = 0x0CE6;
    private readonly DispatcherTimer _scanTimer;
    private readonly DispatcherTimer _rumbleTimer;
    private Dualsense? _controller;
    private bool _refreshing;
    private string? _activeTransport;
    private TriggerType.TriggerModes _activeTriggerMode = TriggerType.TriggerModes.Off;
    private int[] _activeTriggerValues = new int[7];
    private byte _lightbarR;
    private byte _lightbarG;
    private byte _lightbarB;
    private readonly DispatcherTimer _inputTimer;
    private readonly DispatcherTimer _gamePulseTimer;
    private bool _gameRunning, _triggerRhythm, _previousR2, _gameTriggerProfileCaptured, _previousL3, _previousR3;
    private TriggerType.TriggerModes _gamePreviousTriggerMode;
    private int[] _gamePreviousTriggerValues = new int[7];
    private double _targetX = 330, _targetY = 190, _targetVx = 2.8, _targetVy = 1.9;
    private double _aimX = 320, _aimY = 210, _pulseProgress;
    private int _gameScore, _gameMisses;
    private bool _micLedEnabled;

    public MainWindow()
    {
        InitializeComponent();
        var savedPalette = ControllerPalettes.LoadSelected();
        ControllerColorSelector.SelectedItem = ControllerColorSelector.Items
            .OfType<ComboBoxItem>().FirstOrDefault(i => string.Equals(i.Tag?.ToString(), savedPalette, StringComparison.OrdinalIgnoreCase))
            ?? ControllerColorSelector.Items[0] as ComboBoxItem;
        ApplyControllerPalette(ControllerPalettes.Get(savedPalette));
        ApplyPriorityMode(true);
        _scanTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _scanTimer.Tick += async (_, _) => await RefreshDevicesAsync();
        _rumbleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _rumbleTimer.Tick += (_, _) => StopRumble();
        _inputTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _inputTimer.Tick += (_, _) => UpdateControllerLab();
        _gamePulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
        _gamePulseTimer.Tick += (_, _) => { _gamePulseTimer.Stop(); if (_controller?.Working == true) _controller.SetStandardRumble(0, 0); };
        Loaded += async (_, _) => { await RefreshDevicesAsync(); _scanTimer.Start(); _inputTimer.Start(); };
        Closed += (_, _) => { _scanTimer.Stop(); _rumbleTimer.Stop(); _inputTimer.Stop(); _gamePulseTimer.Stop(); StopGameEffects(false); DisconnectController(); };
    }

    private void UpdateControllerLab()
    {
        if (_controller?.Working != true)
        {
            InputTestStatus.Text = "Контроллер не подключён.";
            DemoConnectionStatus.Text = "Ожидание DualSense";
            return;
        }

        var s = _controller.ButtonState;
        SetInput(InputL1, s.L1); SetInput(InputL2, s.L2Btn || s.L2 > 20); SetInput(InputL3, s.L3);
        SetInput(InputUp, s.DpadUp); SetInput(InputDown, s.DpadDown);
        SetInput(InputLeft, s.DpadLeft); SetInput(InputRight, s.DpadRight);
        SetInput(InputShare, s.share); SetInput(InputOptions, s.options);
        SetInput(InputPS, s.ps); SetInput(InputTouch, s.touchBtn || s.trackPadTouch0.IsActive || s.trackPadTouch1.IsActive);
        SetInput(InputMic, s.micBtn);
        if ((s.L3 && !_previousL3) || (s.R3 && !_previousR3))
        {
            _controller.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(95, 95);
            _rumbleTimer.Stop();
            _rumbleTimer.Start();
        }
        _previousL3 = s.L3;
        _previousR3 = s.R3;
        SetInput(InputR1, s.R1); SetInput(InputR2, s.R2Btn || s.R2 > 20); SetInput(InputR3, s.R3);
        SetInput(InputTriangle, s.triangle); SetInput(InputCircle, s.circle);
        SetInput(InputCross, s.cross); SetInput(InputSquare, s.square);
        LeftStickValue.Text = $"Левый стик: X {s.LX} • Y {s.LY} • L2 {s.L2}";
        RightStickValue.Text = $"Правый стик: X {s.RX} • Y {s.RY} • R2 {s.R2}";
        SensorValue.Text = $"Гироскоп: X {ReadAxis(s.gyro, "X", "Pitch")} • Y {ReadAxis(s.gyro, "Y", "Yaw")} • Z {ReadAxis(s.gyro, "Z", "Roll")}\nАкселерометр: X {s.accelerometer.X} • Y {s.accelerometer.Y} • Z {s.accelerometer.Z}";
        InputTestStatus.Text = "Получение данных от DualSense активно.";
        MainControllerModel.SetControllerState(s);
        MiniGameControllerModel.SetControllerState(s);
        TestControllerModel.SetControllerState(s);

        Canvas.SetLeft(DemoLeftStickDot, 47 + (s.LX - 128) / 127.0 * 34);
        Canvas.SetTop(DemoLeftStickDot, 47 + (s.LY - 128) / 127.0 * 34);
        Canvas.SetLeft(DemoRightStickDot, 47 + (s.RX - 128) / 127.0 * 34);
        Canvas.SetTop(DemoRightStickDot, 47 + (s.RY - 128) / 127.0 * 34);
        DemoLeftStickPressScale.ScaleX = s.L3 ? 1.22 : 1.0;
        DemoLeftStickPressScale.ScaleY = s.L3 ? 1.22 : 1.0;
        DemoRightStickPressScale.ScaleX = s.R3 ? 1.22 : 1.0;
        DemoRightStickPressScale.ScaleY = s.R3 ? 1.22 : 1.0;
        DemoLeftStickValue.Text = $"X {s.LX} • Y {s.LY}";
        DemoRightStickValue.Text = $"X {s.RX} • Y {s.RY}";
        DemoL2Value.Text = $"{s.L2} / 255";
        DemoR2Value.Text = $"{s.R2} / 255";
        DemoL2Rotate.Angle = -15 + (s.L2 / 255.0) * 20;
        DemoR2Rotate.Angle = -15 + (s.R2 / 255.0) * 20;
        DemoL2Translate.Y = -(s.L2 / 255.0) * 6;
        DemoR2Translate.Y = -(s.R2 / 255.0) * 6;
        DemoConnectionStatus.Text = "DualSense подключён • входные данные поступают";

        if (_gameRunning)
        {
            var width = Math.Max(200, AimArena.ActualWidth);
            var height = Math.Max(200, AimArena.ActualHeight);
            _aimX = Math.Clamp((s.RX / 255.0) * width, 18, width - 18);
            _aimY = Math.Clamp((s.RY / 255.0) * height, 18, height - 18);
            UpdateAimGame(width, height);
            bool pressed = s.R2 > 40 || s.R2Btn;
            if (pressed && !_previousR2) RegisterTimingPress();
            _previousR2 = pressed;
        }

    }

    private static string ReadAxis(object sensor, params string[] names)
    {
        foreach (var name in names)
        {
            var property = sensor.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (property is not null) return Convert.ToString(property.GetValue(sensor), System.Globalization.CultureInfo.InvariantCulture) ?? "—";
            var field = sensor.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (field is not null) return Convert.ToString(field.GetValue(sensor), System.Globalization.CultureInfo.InvariantCulture) ?? "—";
        }
        return "н/д";
    }

    private static void SetInput(Border indicator, bool active)
    {
        indicator.Background = active
            ? new SolidColorBrush(Color.FromRgb(37, 115, 91))
            : new SolidColorBrush(Color.FromRgb(18, 26, 42));
        indicator.BorderBrush = active
            ? new SolidColorBrush(Color.FromRgb(88, 232, 174))
            : new SolidColorBrush(Color.FromRgb(31, 45, 69));
    }

    private void StartAim_Click(object sender, RoutedEventArgs e) => StartGame(false);
    private void StartTriggerRhythm_Click(object sender, RoutedEventArgs e) => StartGame(true);

    private void StartGame(bool triggerRhythm)
    {
        if (!EnsureConnected()) return;
        if (!_gameTriggerProfileCaptured)
        {
            _gamePreviousTriggerMode = _activeTriggerMode;
            _gamePreviousTriggerValues = _activeTriggerValues.ToArray();
            _gameTriggerProfileCaptured = true;
        }

        _gameRunning = true;
        _triggerRhythm = triggerRhythm;
        _previousR2 = false;
        _gameScore = 0;
        _gameMisses = 0;
        _targetX = Math.Max(80, AimArena.ActualWidth * 0.55);
        _targetY = Math.Max(80, AimArena.ActualHeight * 0.45);
        _targetVx = triggerRhythm ? 3.6 : 2.8;
        _targetVy = triggerRhythm ? 2.7 : 1.9;
        GameScoreText.Text = "0";
        GameMissText.Text = "Неточные нажатия: 0";
        GameStatusText.Text = triggerRhythm
            ? "Ритм-тест активен. Нажимай R2 в такт движущемуся маркеру."
            : "Тест точности активен. Удерживай маркер внутри движущегося кольца и нажимай R2.";
        GameHintText.Text = "Правый стик — маркер • R2 — зафиксировать момент";
        var mode = triggerRhythm ? TriggerType.TriggerModes.Pulse_A : TriggerType.TriggerModes.Rigid;
        var values = triggerRhythm ? new[] { 30, 190, 0, 0, 225, 0, 0 } : new[] { 0, 145, 0, 0, 0, 0, 0 };
        _controller!.SetRightTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
        FeedbackText.Text = "Тактильный профиль применён к R2. После завершения прежние настройки восстановятся.";
    }

    private void UpdateAimGame(double width, double height)
    {
        _targetX += _targetVx;
        _targetY += _targetVy;
        if (_targetX < 36 || _targetX > width - 36) _targetVx *= -1;
        if (_targetY < 36 || _targetY > height - 36) _targetVy *= -1;
        Canvas.SetLeft(TargetOuter, _targetX - 31);
        Canvas.SetTop(TargetOuter, _targetY - 31);
        Canvas.SetLeft(TargetInner, _targetX - 12);
        Canvas.SetTop(TargetInner, _targetY - 12);
        Canvas.SetLeft(AimHorizontal, _aimX - 14);
        Canvas.SetTop(AimHorizontal, _aimY);
        Canvas.SetLeft(AimVertical, _aimX);
        Canvas.SetTop(AimVertical, _aimY - 14);
        if (_pulseProgress > 0)
        {
            _pulseProgress = Math.Min(1, _pulseProgress + 0.12);
            var size = 28 + _pulseProgress * 150;
            PulseWave.Width = size;
            PulseWave.Height = size;
            PulseWave.Opacity = Math.Max(0, 1 - _pulseProgress);
            Canvas.SetLeft(PulseWave, _aimX - size / 2);
            Canvas.SetTop(PulseWave, _aimY - size / 2);
            if (_pulseProgress >= 1) _pulseProgress = 0;
        }
    }

    private void RegisterTimingPress()
    {
        if (_controller?.Working != true) return;
        _pulseProgress = 0.01;
        double distance = Math.Sqrt(Math.Pow(_aimX - _targetX, 2) + Math.Pow(_aimY - _targetY, 2));
        bool hit = distance <= 43;
        if (hit)
        {
            _gameScore++;
            GameStatusText.Text = "Отлично! Ты поймал ритм маркера.";
            _targetX = Math.Clamp(_targetX + (_targetX < AimArena.ActualWidth / 2 ? 110 : -110), 40, Math.Max(40, AimArena.ActualWidth - 40));
            _targetY = Math.Clamp(_targetY + (_targetY < AimArena.ActualHeight / 2 ? 85 : -85), 40, Math.Max(40, AimArena.ActualHeight - 40));
            _controller.SetRightTrigger(TriggerType.TriggerModes.Pulse_A, 30, 220, 0, 0, 245, 0, 0);
            _controller.SetStandardRumble(160, 160);
        }
        else
        {
            _gameMisses++;
            GameStatusText.Text = "Мимо маркера. Попробуй ещё раз.";
            _controller.SetStandardRumble(90, 130);
        }
        GameScoreText.Text = _gameScore.ToString();
        GameMissText.Text = $"Неточные нажатия: {_gameMisses}";
        _gamePulseTimer.Stop();
        _gamePulseTimer.Start();
    }

    private void StopGame_Click(object sender, RoutedEventArgs e) => StopGameEffects(true);

    private void StopGameEffects(bool restoreTrigger)
    {
        _gameRunning = false;
        _triggerRhythm = false;
        _previousR2 = false;
        _pulseProgress = 0;
        if (PulseWave is not null) PulseWave.Opacity = 0;
        _gamePulseTimer?.Stop();
        if (_controller?.Working == true)
        {
            _controller.SetStandardRumble(0, 0);
            if (restoreTrigger && _gameTriggerProfileCaptured)
            {
                var v = _gamePreviousTriggerValues;
                _controller.SetLeftTrigger(_gamePreviousTriggerMode, v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
                _controller.SetRightTrigger(_gamePreviousTriggerMode, v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
                _activeTriggerMode = _gamePreviousTriggerMode;
                _activeTriggerValues = v.ToArray();
            }
        }
        _gameTriggerProfileCaptured = false;
        if (GameStatusText is not null) GameStatusText.Text = "Тренировка завершена. Настройки триггеров восстановлены.";
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        var installer = files.FirstOrDefault(p => System.IO.Path.GetFileName(p).StartsWith("DualSense-tools-Setup-", StringComparison.OrdinalIgnoreCase)
            && System.IO.Path.GetExtension(p).Equals(".exe", StringComparison.OrdinalIgnoreCase));
        if (installer is null)
        {
            MessageBox.Show(this, "Перетащи сюда установщик DualSense-tools-Setup-*.exe.", "Обновление", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var answer = MessageBox.Show(this,
            "Установщик будет запущен от имени администратора, программа закроется и обновится поверх текущей версии. Продолжить?",
            "Обновление DualSense tools", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            InstallerUpdater.Start(installer, Environment.ProcessId);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось запустить обновление: " + ex.Message, "Ошибка обновления", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ApplyPriorityMode(bool enabled)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            process.PriorityClass = enabled ? ProcessPriorityClass.AboveNormal : ProcessPriorityClass.Normal;
            Thread.CurrentThread.Priority = enabled ? ThreadPriority.AboveNormal : ThreadPriority.Normal;
            if (IsLoaded)
                FeedbackText.Text = enabled
                    ? "Режим приоритета включён: приложению выделяется больше процессорного времени. Это не блокирует другие программы от доступа к HID."
                    : "Обычный приоритет процесса восстановлен.";
        }
        catch (Exception ex)
        {
            if (IsLoaded) FeedbackText.Text = "Не удалось изменить приоритет процесса: " + ex.Message;
        }
    }

    private void Priority_Click(object sender, RoutedEventArgs e) => ApplyPriorityMode(true);

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

    private async Task RefreshDevicesAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            if (_controller?.Working == true) { StatusText.Text = "Контроллер подключён"; return; }
            StatusText.Text = "Поиск DualSense…";
            DetailText.Text = "Проверяем HID-устройства Sony, включая Bluetooth.";
            var devices = await Task.Run(FindDualSenseDevices);
            if (devices.Count == 0)
            {
                StatusText.Text = "Ожидаем контроллер";
                DetailText.Text = "HID-устройство DualSense пока не найдено. Убедись, что геймпад сопряжён в Windows и включён.";
                DeviceName.Text = "DualSense не подключён";
                ConnectionInfo.Text = "Проверяются USB и Bluetooth HID-интерфейсы";
                DevicePath.Text = "Устройство не найдено";
                SetControlsEnabled(false);
                return;
            }

            var device = devices[0];
            _activeTransport = device.OutputLength >= 500 ? "Bluetooth" : "USB";
            DeviceName.Text = "Sony DualSense Wireless Controller";
            ConnectionInfo.Text = $"{_activeTransport} • VID 054C • PID {device.ProductId:X4} • HID";
            DevicePath.Text = device.Path;
            try
            {
                DisconnectController();
                _controller = new Dualsense(device.Path);
                _controller.Start();
                StatusText.Text = "DualSense подключён";
                DetailText.Text = $"Соединение: {_activeTransport}. Приложение готово отправлять команды.";
                FeedbackText.Text = "Подключение установлено. Доступны вибрация, профили триггеров и подсветка.";
                SetControlsEnabled(true);
            }
            catch (Exception ex)
            {
                StatusText.Text = "Устройство найдено, но открыть его не удалось";
                DetailText.Text = "Закрой Steam Input или другую программу, которая могла захватить HID-интерфейс, затем обнови подключение.";
                FeedbackText.Text = ex.Message;
                SetControlsEnabled(false);
            }
        }
        catch (Exception ex) { StatusText.Text = "Ошибка поиска устройств"; DetailText.Text = ex.Message; SetControlsEnabled(false); }
        finally { _refreshing = false; }
    }

    private static List<ControllerInfo> FindDualSenseDevices() =>
        DeviceList.Local.GetHidDevices()
            .Where(d => d.VendorID == SonyVendorId && d.ProductID == DualSenseProductId)
            .Select(d => new ControllerInfo(d.DevicePath, d.ProductID, d.GetMaxOutputReportLength()))
            .GroupBy(d => d.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();

    private void SetControlsEnabled(bool enabled)
    {
        foreach (var button in FindVisualButtons(this))
            if (button.Tag?.ToString() == "NeedsController") button.IsEnabled = enabled;
    }

    private static IEnumerable<System.Windows.Controls.Button> FindVisualButtons(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is System.Windows.Controls.Button button) yield return button;
            foreach (var nested in FindVisualButtons(child)) yield return nested;
        }
    }

    private bool EnsureConnected()
    {
        if (_controller?.Working == true) return true;
        FeedbackText.Text = "Контроллер отключён. Нажми «Обновить подключение».";
        return false;
    }

    private void MotorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (sender is not Slider slider) return;
        var value = $"{(int)slider.Value} / 255";
        if (slider.Name == "LeftMotorSlider" && LeftMotorValue is not null)
            LeftMotorValue.Text = value;
        else if (slider.Name == "RightMotorSlider" && RightMotorValue is not null)
            RightMotorValue.Text = value;
    }

    private void StartLeftMotor_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble((byte)LeftMotorSlider.Value, 0);
            FeedbackText.Text = $"Левый мотор запущен. Сила: {(int)LeftMotorSlider.Value}/255. Нажми «Остановить левый», чтобы выключить его.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось запустить левый мотор: " + ex.Message; }
    }

    private void StartRightMotor_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(0, (byte)RightMotorSlider.Value);
            FeedbackText.Text = $"Правый мотор запущен. Сила: {(int)RightMotorSlider.Value}/255. Нажми «Остановить правый», чтобы выключить его.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось запустить правый мотор: " + ex.Message; }
    }

    private void StopLeftMotor_Click(object sender, RoutedEventArgs e)
    {
        if (_controller?.Working != true) return;
        try { _controller.SetStandardRumble(0, _controller.RightRotor); FeedbackText.Text = "Левый мотор остановлен."; }
        catch (Exception ex) { FeedbackText.Text = ex.Message; }
    }

    private void StopRightMotor_Click(object sender, RoutedEventArgs e)
    {
        if (_controller?.Working != true) return;
        try { _controller.SetStandardRumble(_controller.LeftRotor, 0); FeedbackText.Text = "Правый мотор остановлен."; }
        catch (Exception ex) { FeedbackText.Text = ex.Message; }
    }

    private void StopRumble_Click(object sender, RoutedEventArgs e) => StopRumble();
    private void StopRumble()
    {
        _rumbleTimer.Stop();
        if (_controller?.Working == true)
            try { _controller.SetStandardRumble(0, 0); FeedbackText.Text = "Оба мотора остановлены."; }
            catch (Exception ex) { FeedbackText.Text = ex.Message; }
    }


    private void DemoHaptics_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(145, 190);
            _rumbleTimer.Stop();
            _rumbleTimer.Start();
            AnimateHapticWave(DemoWave1, DemoWave1Scale, 0);
            AnimateHapticWave(DemoWave2, DemoWave2Scale, 140);
            AnimateHapticWave(DemoWave3, DemoWave3Scale, 280);
            DemoHapticsStatus.Text = "Импульс отправлен • 650 мс";
            FeedbackText.Text = "Тест тактильной отдачи запущен.";
        }
        catch (Exception ex) { DemoHapticsStatus.Text = "Ошибка: " + ex.Message; }
    }

    private static void AnimateHapticWave(Ellipse wave, ScaleTransform scale, int delayMs)
    {
        var duration = new Duration(TimeSpan.FromMilliseconds(780));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.3, 1.75, duration) { BeginTime = TimeSpan.FromMilliseconds(delayMs) });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.3, 1.75, duration) { BeginTime = TimeSpan.FromMilliseconds(delayMs) });
        wave.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.78, 0, duration) { BeginTime = TimeSpan.FromMilliseconds(delayMs) });
    }

    private void DemoStickHaptics_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(105, 105);
            _rumbleTimer.Stop();
            _rumbleTimer.Start();
            DemoHapticsStatus.Text = "Подтверждение нажатия стика";
            AnimateHapticWave(DemoWave1, DemoWave1Scale, 0);
            AnimateHapticWave(DemoWave2, DemoWave2Scale, 100);
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось выполнить тест стиков: " + ex.Message; }
    }

    private void DemoTrigger_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            var values = new[] { 0, 65, 95, 125, 155, 185, 210 };
            _controller!.SetLeftTrigger(TriggerType.TriggerModes.Rigid, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _controller.SetRightTrigger(TriggerType.TriggerModes.Rigid, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _activeTriggerMode = TriggerType.TriggerModes.Rigid;
            _activeTriggerValues = values.ToArray();
            var duration = new Duration(TimeSpan.FromMilliseconds(420));
            DemoL2Rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-15, 7, duration) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
            DemoR2Rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-15, 7, duration) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
            DemoL2Translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -7, duration) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
            DemoR2Translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -7, duration) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
            FeedbackText.Text = "Тест сопротивления применён к L2 и R2. Нажми курки, чтобы почувствовать изменение усилия.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось запустить тест триггеров: " + ex.Message; }
    }

    private void DemoReset_Click(object sender, RoutedEventArgs e)
    {
        if (_controller?.Working != true) return;
        StopRumble();
        ApplyTrigger(TriggerType.TriggerModes.Off, new int[7], "Тестовые эффекты отключены.");
        DemoL2Rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        DemoR2Rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        DemoL2Translate.BeginAnimation(TranslateTransform.YProperty, null);
        DemoR2Translate.BeginAnimation(TranslateTransform.YProperty, null);
        DemoL2Rotate.Angle = -15; DemoR2Rotate.Angle = -15;
        DemoL2Translate.Y = 0; DemoR2Translate.Y = 0;
    }

    private void TriggerStrengthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TriggerStrengthText is not null)
            TriggerStrengthText.Text = $"{(int)TriggerStrengthSlider.Value} / 255";
    }

    private void TriggerProfileApply_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        if (ApplyLeftTriggerCheck.IsChecked != true && ApplyRightTriggerCheck.IsChecked != true)
        {
            FeedbackText.Text = "Выбери L2, R2 или оба курка.";
            return;
        }

        int force = Math.Clamp((int)TriggerStrengthSlider.Value, 0, 255);
        var selected = (TriggerProfileSelector.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "rigid";
        TriggerType.TriggerModes mode;
        int[] values;
        switch (selected)
        {
            case "progressive":
                mode = TriggerType.TriggerModes.Rigid;
                values = new[] { 0, force / 6, force / 3, force / 2, force * 2 / 3, force * 5 / 6, force };
                break;
            case "spring":
                mode = TriggerType.TriggerModes.Rigid;
                values = new[] { 0, force / 4, force / 2, force * 3 / 4, force, force * 3 / 4, force / 2 };
                break;
            case "pulse":
                mode = TriggerType.TriggerModes.Pulse_AB;
                values = new[] { 35, force, 0, 255, 255, 0, 0 };
                break;
            case "pulse-a":
                mode = TriggerType.TriggerModes.Pulse_A;
                values = new[] { 35, force, 0, 0, 0, 0, 0 };
                break;
            default:
                mode = TriggerType.TriggerModes.Rigid;
                values = new[] { 0, force, 0, 0, 0, 0, 0 };
                break;
        }

        try
        {
            if (ApplyLeftTriggerCheck.IsChecked == true)
                _controller!.SetLeftTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            if (ApplyRightTriggerCheck.IsChecked == true)
                _controller!.SetRightTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _activeTriggerMode = mode;
            _activeTriggerValues = values.ToArray();
            FeedbackText.Text = $"Профиль применён: {TriggerProfileSelector.Text}, сила {force}/255.";
        }
        catch (Exception ex) { FeedbackText.Text = "Ошибка применения профиля: " + ex.Message; }
    }

    private void ApplyTrigger(TriggerType.TriggerModes mode, int[] values, string description)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetLeftTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _controller.SetRightTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _activeTriggerMode = mode;
            _activeTriggerValues = values.ToArray();
            FeedbackText.Text = description + " Отправлено на L2 и R2.";
        }
        catch (Exception ex) { FeedbackText.Text = "Ошибка триггеров: " + ex.Message; }
    }

    private void TriggerResistance_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 180, 0, 0, 0, 0, 0 }, "Равномерное сопротивление.");

    private void TriggerPulse_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_AB, new[] { 93, 84, 0, 255, 255, 0, 0 }, "Импульсный эффект.");

    private void TriggerSoft_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 85, 0, 0, 0, 0, 0 }, "Мягкое сопротивление.");

    private void TriggerStrong_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 245, 0, 0, 0, 0, 0 }, "Максимальное сопротивление.");

    private void TriggerSpring_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 45, 80, 115, 150, 185, 220 }, "Пружина: плавное нарастание сопротивления.");

    private void TriggerDoublePulse_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_AB, new[] { 35, 205, 0, 255, 255, 0, 0 }, "Двойной сильный импульс.");

    private void TriggerOff_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Off, new int[7], "Адаптивные триггеры сброшены.");

    private void SetLight(byte r, byte g, byte b, string name)
    {
        if (!EnsureConnected()) return;
        try
        {
            _lightbarR = r;
            _lightbarG = g;
            _lightbarB = b;
            _controller!.SetLightbar(r, g, b);
            // The library drops the Bluetooth lightbar-valid flag after its first report.
            // Re-arm it so the next HID output report includes the lightbar update bit.
            if (_controller.ConnectionType == ConnectionType.BT)
                typeof(Dualsense).GetField("bt_initialized", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(_controller, false);
            FeedbackText.Text = $"Команда цвета «{name}» отправлена. Если цвет не изменился, сообщи об этом вместе с типом подключения.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось изменить подсветку: " + ex.Message; }
    }

    private void ApplyCustomColor_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        var value = CustomColorHex.Text.Trim().TrimStart('#');
        if (value.Length != 6 || !byte.TryParse(value[..2], System.Globalization.NumberStyles.HexNumber, null, out var r)
            || !byte.TryParse(value.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out var g)
            || !byte.TryParse(value.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            FeedbackText.Text = "Введи цвет в формате RRGGBB, например 36A2FF.";
            return;
        }
        SetLight(r, g, b, "#" + value.ToUpperInvariant());
    }

    private void Blue_Click(object sender, RoutedEventArgs e) => SetLight(35, 100, 255, "синий");
    private void Purple_Click(object sender, RoutedEventArgs e) => SetLight(150, 55, 255, "фиолетовый");
    private void Red_Click(object sender, RoutedEventArgs e) => SetLight(255, 45, 55, "красный");
    private void White_Click(object sender, RoutedEventArgs e) => SetLight(235, 240, 255, "белый");
    private void Green_Click(object sender, RoutedEventArgs e) => SetLight(35, 220, 110, "зелёный");
    private void Cyan_Click(object sender, RoutedEventArgs e) => SetLight(0, 210, 230, "бирюзовый");
    private void Orange_Click(object sender, RoutedEventArgs e) => SetLight(255, 125, 20, "оранжевый");

    private void Pink_Click(object sender, RoutedEventArgs e) => SetLight(255, 65, 170, "розовый");
    private void Yellow_Click(object sender, RoutedEventArgs e) => SetLight(255, 210, 35, "жёлтый");
    private void Lime_Click(object sender, RoutedEventArgs e) => SetLight(145, 255, 35, "лаймовый");
    private void WarmWhite_Click(object sender, RoutedEventArgs e) => SetLight(255, 185, 125, "тёплый белый");

    private void MicLedToggle_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _micLedEnabled = !_micLedEnabled;
            _controller!.SetMicrophoneLED(_micLedEnabled ? LED.MicrophoneLED.ON : LED.MicrophoneLED.OFF);
            MicLedToggleButton.Content = _micLedEnabled ? "Выключить индикатор микрофона" : "Включить индикатор микрофона";
            FeedbackText.Text = _micLedEnabled ? "Подсветка кнопки микрофона включена." : "Подсветка кнопки микрофона выключена.";
        }
        catch (Exception ex)
        {
            _micLedEnabled = !_micLedEnabled;
            FeedbackText.Text = "Не удалось изменить индикатор микрофона: " + ex.Message;
        }
    }

    private async void PlayMelody_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        var button = (System.Windows.Controls.Button)sender;
        var melody = button.Content?.ToString() switch
        {
            "Аркада" => "arcade",
            "Сигнал" => "alarm",
            _ => "chime"
        };

        StopRumble();
        if (_controller!.ConnectionType == ConnectionType.BT)
        {
            _scanTimer.Stop();
            FeedbackText.Text = "Подготавливаем экспериментальную Bluetooth-мелодию. Текущий профиль триггеров будет сохранён на время воспроизведения.";
            var triggerMode = _activeTriggerMode;
            var triggerValues = _activeTriggerValues.ToArray();
            DisconnectController();
            try
            {
                await Task.Run(() => BluetoothAudioPlayer.PlayMelody(melody, triggerMode, triggerValues, _lightbarR, _lightbarG, _lightbarB));
                FeedbackText.Text = "Bluetooth-мелодия отправлена. Если звук не появился, сообщи об этом.";
            }
            catch (Exception ex)
            {
                FeedbackText.Text = "Не удалось воспроизвести Bluetooth-мелодию: " + ex.GetBaseException().Message;
            }
            finally
            {
                await RefreshDevicesAsync();
                RestoreControllerOutputState();
                _scanTimer.Start();
            }
            return;
        }

        try
        {
            PlayHapticFile(HapticToneGenerator.Create(melody));
            FeedbackText.Text = "Мелодия отправлена в динамик и HD-аудиотактильный канал DualSense по USB.";
        }
        catch (Exception ex)
        {
            FeedbackText.Text = "Не удалось воспроизвести мелодию: " + ex.GetBaseException().Message;
        }
    }

    private async void SelectMp3_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбери MP3-файл",
            Filter = "Аудиофайлы MP3 (*.mp3)|*.mp3|Все файлы (*.*)|*.*",
            FilterIndex = 1,
            DefaultExt = ".mp3",
            AddExtension = true,
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        if (!EnsureConnected()) return;

        StopRumble();
        var triggerMode = _activeTriggerMode;
        var triggerValues = _activeTriggerValues.ToArray();
        var lightR = _lightbarR;
        var lightG = _lightbarG;
        var lightB = _lightbarB;

        if (_controller!.ConnectionType == ConnectionType.BT)
        {
            _scanTimer.Stop();
            FeedbackText.Text = "Воспроизводим MP3 по экспериментальному Bluetooth-аудиоканалу. Подключение HID будет временно переключено.";
            DisconnectController();
            try
            {
                await Task.Run(() => BluetoothAudioPlayer.PlayMp3(dialog.FileName, triggerMode, triggerValues, lightR, lightG, lightB));
                FeedbackText.Text = "Передача MP3 завершена. Если звук не появился, сообщи об этом — Bluetooth-аудиоканал пока экспериментальный.";
            }
            catch (Exception ex)
            {
                FeedbackText.Text = "Не удалось воспроизвести MP3 по Bluetooth: " + ex.GetBaseException().Message;
            }
            finally
            {
                await RefreshDevicesAsync();
                RestoreControllerOutputState();
                _scanTimer.Start();
            }
            return;
        }

        try
        {
            _controller.SetVibrationType(Vibrations.VibrationType.Haptic_Feedback);
            await PlayMp3OverUsbAsync(dialog.FileName);
            FeedbackText.Text = "MP3 воспроизведён через USB-аудиоканал DualSense.";
        }
        catch (Exception ex)
        {
            FeedbackText.Text = "Не удалось воспроизвести MP3: " + ex.GetBaseException().Message;
        }
        finally
        {
            if (_controller?.Working == true)
            {
                _controller.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
                _controller.SetStandardRumble(0, 0);
                _controller.SetLightbar(lightR, lightG, lightB);
            }
        }
    }

    private async Task PlayMp3OverUsbAsync(string path)
    {
        var feedbackField = typeof(Dualsense).GetField("hapticFeedback", BindingFlags.Instance | BindingFlags.NonPublic);
        var feedback = feedbackField?.GetValue(_controller);
        if (feedback is null)
            throw new InvalidOperationException("USB HD-аудиоканал не инициализирован. Проверь, что Windows видит устройство Wireless Controller.");

        var setVolume = feedback.GetType().GetMethod("setVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase)
            ?? throw new NotSupportedException("В аудиоканале DualSense не найден регулятор громкости.");
        setVolume.Invoke(feedback, new object[] { 1.0f, 0.8f, 0.8f });

        var provider = feedback.GetType().GetField("bufferedWaveProvider", BindingFlags.Instance | BindingFlags.Public)?.GetValue(feedback)
            ?? throw new InvalidOperationException("Не найден аудиобуфер DualSense.");
        provider.GetType().GetMethod("ClearBuffer")?.Invoke(provider, null);
        var addSamples = provider.GetType().GetMethod("AddSamples", new[] { typeof(byte[]), typeof(int), typeof(int) })
            ?? throw new NotSupportedException("Не найден метод записи в аудиобуфер DualSense.");

        await Task.Run(() =>
        {
            using var reader = new Mp3FileReader(path);
            ISampleProvider samples = reader.ToSampleProvider();
            if (samples.WaveFormat.Channels == 1) samples = new MonoToStereoSampleProvider(samples);
            if (samples.WaveFormat.Channels != 2)
                throw new NotSupportedException("Поддерживаются MP3 с одним или двумя каналами.");
            samples = new WdlResamplingSampleProvider(samples, 48000);

            // The controller endpoint expects raw signed 32-bit PCM, 48 kHz, stereo.
            // Feeding a WAV header or IEEE-float bytes into this PCM buffer produces silence or noise.
            var floatBuffer = new float[48000]; // half a second of stereo audio
            int read;
            while ((read = samples.Read(floatBuffer, 0, floatBuffer.Length)) > 0)
            {
                var pcm = new byte[read * sizeof(int)];
                for (int i = 0; i < read; i++)
                {
                    int value = (int)(Math.Clamp(floatBuffer[i], -1f, 1f) * int.MaxValue * 0.78f);
                    BitConverter.TryWriteBytes(pcm.AsSpan(i * sizeof(int), sizeof(int)), value);
                }
                addSamples.Invoke(provider, new object[] { pcm, 0, pcm.Length });
                if (read == floatBuffer.Length) Thread.Sleep(450);
            }
        });
    }

    private void RestoreControllerOutputState()
    {
        if (_controller?.Working != true) return;
        _controller.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
        _controller.SetStandardRumble(0, 0);
        _controller.SetLightbar(_lightbarR, _lightbarG, _lightbarB);
        var v = _activeTriggerValues;
        _controller.SetLeftTrigger(_activeTriggerMode, v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
        _controller.SetRightTrigger(_activeTriggerMode, v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
    }

    private void PlayHapticFile(string path)
    {
        _controller!.SetVibrationType(Vibrations.VibrationType.Haptic_Feedback);
        _controller.SetSpeakerVolume(100);
        var playMethod = typeof(Dualsense).GetMethods().FirstOrDefault(m => m.Name == "PlayHaptics" && m.GetParameters().Length == 5);
        if (playMethod is null) throw new NotSupportedException("В установленной версии библиотеки не найден метод PlayHaptics.");
        var floatIndex = 0;
        var arguments = playMethod.GetParameters().Select(parameter =>
        {
            var type = parameter.ParameterType;
            if (type == typeof(string)) return (object)path;
            if (type == typeof(float))
            {
                var values = new[] { 1.0f, 0.65f, 0.65f };
                return values[Math.Min(floatIndex++, values.Length - 1)];
            }
            if (type == typeof(bool)) return true;
            if (type == typeof(int)) return 1;
            if (type == typeof(double)) return 1.0;
            throw new NotSupportedException("Неизвестный параметр PlayHaptics: " + parameter.Name);
        }).ToArray();
        playMethod.Invoke(_controller, arguments);
    }

    private void ControllerColorSelector_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ControllerColorSelector.SelectedItem is not ComboBoxItem item) return;
        var id = item.Tag?.ToString() ?? "classic";
        ControllerPalettes.SaveSelected(id);
        ApplyControllerPalette(ControllerPalettes.Get(id));
        if (FeedbackText is not null) FeedbackText.Text = $"Выбрана расцветка DualSense: {item.Content}. Модель и интерфейс обновлены.";
    }

    private void ApplyControllerPalette(ControllerPalette palette)
    {
        var background = Darken(palette.Center, 0.58);
        var card = Darken(palette.Center, 0.34);
        Background = new SolidColorBrush(background);
        foreach (var border in FindVisualBorders(this))
        {
            if (border.Name is "InputL1" or "InputL2" or "InputL3" or "InputUp" or "InputDown" or "InputLeft" or "InputRight"
                or "InputShare" or "InputOptions" or "InputPS" or "InputTouch" or "InputMic" or "InputR1" or "InputR2" or "InputR3"
                or "InputTriangle" or "InputCircle" or "InputCross" or "InputSquare")
                continue;
            if (ReferenceEquals(border.Style, Resources["Card"]))
            {
                border.Background = new SolidColorBrush(card);
                border.BorderBrush = new SolidColorBrush(Darken(palette.Accent, 0.45));
            }
        }
        var accentBrush = new SolidColorBrush(palette.Accent);
        ControllerColorSelector.BorderBrush = accentBrush;
        foreach (var button in FindVisualButtons(this))
            if (button.Tag?.ToString() == "NeedsController")
                button.BorderBrush = new SolidColorBrush(Darken(palette.Accent, 0.25));

        MainControllerModel?.ApplyPalette(palette);
        TestControllerModel?.ApplyPalette(palette);
    }

    private static Color Darken(Color color, double amount) => Color.FromRgb(
        (byte)Math.Clamp(color.R * (1 - amount), 0, 255),
        (byte)Math.Clamp(color.G * (1 - amount), 0, 255),
        (byte)Math.Clamp(color.B * (1 - amount), 0, 255));


    private static IEnumerable<Border> FindVisualBorders(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Border border) yield return border;
            foreach (var nested in FindVisualBorders(child)) yield return nested;
        }
    }

    private void DisconnectController()
    {
        try { _controller?.Dispose(); } catch { }
        _controller = null;
    }

    private sealed record ControllerInfo(string Path, int ProductId, int OutputLength);
}

internal static class HapticToneGenerator
{
    private const int SampleRate = 48000;


    public static string ConvertMp3ToHapticWav(string sourcePath)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("MP3-файл не найден.", sourcePath);
        var outputPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DualSenseTools-MP3-" + Guid.NewGuid().ToString("N") + ".wav");
        using var reader = new Mp3FileReader(sourcePath);
        ISampleProvider samples = reader.ToSampleProvider();
        if (samples.WaveFormat.Channels == 1) samples = new MonoToStereoSampleProvider(samples);
        if (samples.WaveFormat.Channels != 2) throw new NotSupportedException("Поддерживаются MP3 с одним или двумя каналами.");
        samples = new WdlResamplingSampleProvider(samples, SampleRate);
        var format = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 2);
        using var writer = new WaveFileWriter(outputPath, format);
        var buffer = new float[SampleRate * 2];
        int read;
        while ((read = samples.Read(buffer, 0, buffer.Length)) > 0) writer.WriteSamples(buffer, 0, read);
        return outputPath;
    }

    public static string Create(string melody)
    {
        var notes = melody switch
        {
            "arcade" => new[] { (784d, 0.14), (988d, 0.14), (1175d, 0.14), (1568d, 0.28), (1175d, 0.14), (1568d, 0.35) },
            "alarm" => new[] { (880d, 0.18), (660d, 0.18), (880d, 0.18), (660d, 0.18), (1046d, 0.32) },
            _ => new[] { (523.25d, 0.20), (659.25d, 0.20), (783.99d, 0.20), (1046.5d, 0.38), (783.99d, 0.20), (1046.5d, 0.38) }
        };
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DualSenseTools-" + melody + ".wav");
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        int totalSamples = notes.Sum(n => (int)(n.Item2 * SampleRate + 0.08 * SampleRate));
        int dataBytes = totalSamples * 2 * sizeof(float);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataBytes);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16); writer.Write((short)3); writer.Write((short)2);
        writer.Write(SampleRate); writer.Write(SampleRate * 8); writer.Write((short)8); writer.Write((short)32);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(dataBytes);
        foreach (var note in notes)
        {
            int count = (int)(note.Item2 * SampleRate);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;
                float envelope = (float)Math.Min(1, Math.Min(i / 5000.0, (count - i) / 7000.0));
                float sample = (float)(Math.Sin(2 * Math.PI * note.Item1 * t) * 0.28 * envelope);
                writer.Write(sample); writer.Write(sample);
            }
            int silence = (int)(0.08 * SampleRate);
            for (int i = 0; i < silence; i++) { writer.Write(0f); writer.Write(0f); }
        }
        return path;
    }
}
