using System.Reflection;
using System.Diagnostics;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
    private bool _gameRunning, _fireTraining, _previousR2, _gameTriggerProfileCaptured;
    private TriggerType.TriggerModes _gamePreviousTriggerMode;
    private int[] _gamePreviousTriggerValues = new int[7];
    private double _targetX = 330, _targetY = 190, _targetVx = 2.8, _targetVy = 1.9;
    private double _aimX = 320, _aimY = 210, _fireProgress;
    private int _gameScore, _gameMisses;

    public MainWindow()
    {
        InitializeComponent();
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

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        var installer = files.FirstOrDefault(p => Path.GetFileName(p).StartsWith("DualSense-tools-Setup-", StringComparison.OrdinalIgnoreCase)
            && Path.GetExtension(p).Equals(".exe", StringComparison.OrdinalIgnoreCase));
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

    private void Bow_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 55, 85, 120, 155, 190, 225 }, "Лук: нарастающее сопротивление при натяжении тетивы.");

    private void MachineGun_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_B, new[] { 14, 255, 0, 14, 255, 0, 0 }, "Пулемёт: частые импульсы при нажатии.");

    private void Pistol_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid_A, new[] { 0, 145, 0, 0, 0, 0, 0 }, "Пистолет: короткий упругий упор.");

    private void Shotgun_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_A, new[] { 45, 170, 0, 0, 230, 0, 0 }, "Дробовик: сильный импульс.");

    private void Heavy_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid_AB, new[] { 0, 210, 210, 210, 210, 210, 210 }, "Тяжёлый спуск: сильное сопротивление.");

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

    private void MicOn_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try { _controller!.SetMicrophoneLED(LED.MicrophoneLED.ON); FeedbackText.Text = "Индикатор микрофона включён."; }
        catch (Exception ex) { FeedbackText.Text = ex.Message; }
    }
    private void MicOff_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try { _controller!.SetMicrophoneLED(LED.MicrophoneLED.OFF); FeedbackText.Text = "Индикатор микрофона выключен."; }
        catch (Exception ex) { FeedbackText.Text = ex.Message; }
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

    private void SelectMp3_Click(object sender, RoutedEventArgs e)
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
        if (_controller!.ConnectionType != ConnectionType.USB)
        {
            FeedbackText.Text = "Файл выбран, но воспроизведение MP3 с HD-вибрацией доступно только при подключении DualSense по USB.";
            return;
        }

        try
        {
            var wavPath = HapticToneGenerator.ConvertMp3ToHapticWav(dialog.FileName);
            PlayHapticFile(wavPath);
            FeedbackText.Text = "MP3 преобразован и отправлен в аудиоканал DualSense. Длительность зависит от файла.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось обработать MP3: " + ex.GetBaseException().Message; }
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

    private void ThemeSelector_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ThemeSelector.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        var theme = item.Tag?.ToString() ?? "blue";
        var palette = theme switch
        {
            "purple" => ("#FF171020", "#FF24182F", "#FFB58BFF"),
            "green" => ("#FF0B1512", "#FF14251E", "#FF78D6A4"),
            "red" => ("#FF180E12", "#FF29161D", "#FFFF8C9C"),
            _ => ("#FF090D16", "#FF121A2A", "#FF6D9BFF")
        };
        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Item1));
        var cardStyle = Resources["Card"] as Style;
        foreach (var border in FindVisualBorders(this))
        {
            if (cardStyle is not null && ReferenceEquals(border.Style, cardStyle))
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Item2));
        }
        ThemeSelector.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Item3));
        FeedbackText.Text = "Цветовая тема интерфейса изменена.";
    }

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
        var outputPath = Path.Combine(Path.GetTempPath(), "DualSenseTools-MP3-" + Guid.NewGuid().ToString("N") + ".wav");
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
        var path = Path.Combine(Path.GetTempPath(), "DualSenseTools-" + melody + ".wav");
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
