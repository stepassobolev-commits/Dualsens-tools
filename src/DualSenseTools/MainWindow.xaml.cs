using System.IO;
using System.Windows;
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
    private byte _lightRed, _lightGreen, _lightBlue;
    private bool _hasCustomLight;

    public MainWindow()
    {
        InitializeComponent();
        _scanTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _scanTimer.Tick += async (_, _) => await RefreshDevicesAsync();
        _rumbleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _rumbleTimer.Tick += (_, _) => StopRumble();
        Loaded += async (_, _) => { await RefreshDevicesAsync(); _scanTimer.Start(); };
        Closed += (_, _) => { _scanTimer.Stop(); _rumbleTimer.Stop(); DisconnectController(); };
    }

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
                _controller.SetLeftTrigger(_activeTriggerMode, _activeTriggerValues[0], _activeTriggerValues[1], _activeTriggerValues[2], _activeTriggerValues[3], _activeTriggerValues[4], _activeTriggerValues[5], _activeTriggerValues[6]);
                _controller.SetRightTrigger(_activeTriggerMode, _activeTriggerValues[0], _activeTriggerValues[1], _activeTriggerValues[2], _activeTriggerValues[3], _activeTriggerValues[4], _activeTriggerValues[5], _activeTriggerValues[6]);
                if (_hasCustomLight) _controller.SetLightbar(_lightRed, _lightGreen, _lightBlue);
                StatusText.Text = "DualSense подключён";
                DetailText.Text = $"Соединение: {_activeTransport}. Приложение готово отправлять команды.";
                FeedbackText.Text = "Подключение установлено. Доступны вибрация, профили триггеров и подсветка.";
                SetControlsEnabled(true);
            }
            catch (Exception ex)
            {
                StatusText.Text = "Устройство найдено, но открыть его не удалось";
                DetailText.Text = "Не удалось открыть HID-интерфейс. Подробная ошибка показана ниже; это не обязательно Steam или другая программа.";
                FeedbackText.Text = ex.GetType().Name + ": " + ex.Message;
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
            .Where(d => d.OutputLength == 48 || d.OutputLength == 547)
            .GroupBy(d => d.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(d => d.OutputLength >= 500 ? 1 : 0)
            .ToList();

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

    private void Rumble_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(255, 255);
            _rumbleTimer.Stop(); _rumbleTimer.Start();
            FeedbackText.Text = "Вибрация запущена.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось запустить вибрацию: " + ex.Message; }
    }

    private void StopRumble_Click(object sender, RoutedEventArgs e) => StopRumble();
    private void StopRumble()
    {
        _rumbleTimer.Stop();
        if (_controller?.Working == true)
            try { _controller.SetStandardRumble(0, 0); FeedbackText.Text = "Вибрация остановлена."; }
            catch (Exception ex) { FeedbackText.Text = ex.Message; }
    }

    private void ApplyTrigger(TriggerType.TriggerModes mode, int[] values, string description, object sender)
    {
        if (!EnsureConnected()) return;
        try
        {
            StopRumble();
            _activeTriggerMode = mode;
            _activeTriggerValues = values.ToArray();
            _controller!.SetLeftTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _controller.SetRightTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            SetSelectedTrigger(sender as System.Windows.Controls.Button);
            FeedbackText.Text = description + " Режим применён к L2 и R2. Вибромоторы выключены.";
        }
        catch (Exception ex) { FeedbackText.Text = "Ошибка триггеров: " + ex.Message; }
    }

    private void SetSelectedTrigger(System.Windows.Controls.Button? selected)
    {
        string[] names = { "ResistanceButton", "PulseButton", "BowButton", "MachineGunButton", "PistolButton", "ShotgunButton", "HeavyButton", "TriggerOffButton" };
        foreach (string name in names)
        {
            if (FindName(name) is System.Windows.Controls.Button button)
            {
                bool active = ReferenceEquals(button, selected);
                button.Background = active ? new SolidColorBrush(Color.FromRgb(49, 93, 168)) : new SolidColorBrush(Color.FromRgb(35, 51, 77));
                button.BorderBrush = active ? new SolidColorBrush(Color.FromRgb(120, 170, 255)) : new SolidColorBrush(Color.FromRgb(59, 82, 117));
                button.BorderThickness = active ? new Thickness(2) : new Thickness(1);
            }
        }
    }

    private void TriggerResistance_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 230, 0, 0, 0, 0, 0 }, "Сильное равномерное сопротивление.", sender);

    private void TriggerPulse_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_AB, new[] { 90, 220, 0, 255, 255, 0, 0 }, "Сильный импульсный эффект.", sender);

    private void Bow_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid, new[] { 0, 70, 105, 140, 175, 210, 240 }, "Лук: нарастающее сопротивление при натяжении тетивы.", sender);

    private void MachineGun_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_B, new[] { 12, 235, 0, 12, 235, 0, 0 }, "Пулемёт: быстрые механические импульсы курка без вибрации корпуса.", sender);

    private void Pistol_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid_A, new[] { 0, 205, 0, 0, 0, 0, 0 }, "Пистолет: короткий упругий упор.", sender);

    private void Shotgun_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Pulse_A, new[] { 35, 220, 0, 0, 240, 0, 0 }, "Дробовик: сильный импульс.", sender);

    private void Heavy_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Rigid_AB, new[] { 0, 240, 240, 240, 240, 240, 240 }, "Максимальное равномерное сопротивление.", sender);

    private void TriggerOff_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Off, new int[7], "Адаптивные триггеры сброшены.", sender);

    private void SetLight(byte r, byte g, byte b, string name)
    {
        if (!EnsureConnected()) return;
        try
        {
            _lightRed = r; _lightGreen = g; _lightBlue = b; _hasCustomLight = true;
            _controller!.SetLightbar(r, g, b);
            FeedbackText.Text = $"Команда цвета «{name}» отправлена. Если цвет не изменился, сообщи об этом вместе с типом подключения.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось изменить подсветку: " + ex.Message; }
    }

    private void Blue_Click(object sender, RoutedEventArgs e) => SetLight(35, 100, 255, "синий");
    private void Purple_Click(object sender, RoutedEventArgs e) => SetLight(150, 55, 255, "фиолетовый");
    private void Red_Click(object sender, RoutedEventArgs e) => SetLight(255, 45, 55, "красный");
    private void White_Click(object sender, RoutedEventArgs e) => SetLight(235, 240, 255, "белый");
    private void Green_Click(object sender, RoutedEventArgs e) => SetLight(35, 220, 110, "зелёный");
    private void Cyan_Click(object sender, RoutedEventArgs e) => SetLight(0, 210, 230, "бирюзовый");
    private void Orange_Click(object sender, RoutedEventArgs e) => SetLight(255, 125, 20, "оранжевый");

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
            FeedbackText.Text = "Подготавливаем Bluetooth-мелодию со звуком и вибрацией. Текущий профиль триггеров будет восстановлен после воспроизведения.";
            DisconnectController();
            try
            {
                var triggerMode = _activeTriggerMode;
                var triggerValues = _activeTriggerValues.ToArray();
                await Task.Run(() => BluetoothAudioPlayer.PlayMelody(melody, triggerMode, triggerValues));
                FeedbackText.Text = "Мелодия завершена: звук через динамик и вибрационные акценты через моторы.";
            }
            catch (Exception ex)
            {
                FeedbackText.Text = "Не удалось воспроизвести Bluetooth-мелодию: " + ex.Message;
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
            if (!_controller.HapticsAvailable)
                throw new InvalidOperationException("Windows не обнаружил аудиоустройство Wireless Controller. Проверь, что DualSense подключён по USB и его аудиоустройство доступно в Windows.");
            var path = HapticToneGenerator.Create(melody);
            _controller.SetVibrationType(Vibrations.VibrationType.Haptic_Feedback);
            _controller.SetSpeakerVolume(100);
            var playMethod = typeof(Dualsense).GetMethods()
                .FirstOrDefault(m => m.Name == "PlayHaptics" && m.GetParameters().Length == 5);
            if (playMethod is null)
                throw new NotSupportedException("В установленной версии библиотеки не найден метод PlayHaptics с пятью параметрами.");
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
            FeedbackText.Text = "Мелодия отправлена в аудиоканал DualSense по USB.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось воспроизвести звук: " + ex.Message; }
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
