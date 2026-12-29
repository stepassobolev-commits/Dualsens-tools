using System.Reflection;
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

    public MainWindow()
    {
        InitializeComponent();
        UpdateColorPickerVisuals();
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

    private void Rumble_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(190, 255);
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

    private void ApplyTrigger(TriggerType.TriggerModes mode, int[] values, string description)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetLeftTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
            _controller.SetRightTrigger(mode, values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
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

    private void TriggerOff_Click(object sender, RoutedEventArgs e) =>
        ApplyTrigger(TriggerType.TriggerModes.Off, new int[7], "Адаптивные триггеры сброшены.");

    private void SetLight(byte r, byte g, byte b, string name)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetLightbar(r, g, b);
            // The library drops the Bluetooth lightbar-valid flag after its first report.
            // Re-arm it so the next HID output report includes the lightbar update bit.
            if (_controller.ConnectionType == ConnectionType.BT)
                typeof(Dualsense).GetField("bt_initialized", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(_controller, false);
            FeedbackText.Text = $"Команда цвета «{name}» отправлена. Если цвет не изменился, сообщи об этом вместе с типом подключения.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось изменить подсветку: " + ex.Message; }
    }


    private void ColorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ColorPreview is null) return;
        UpdateColorPickerVisuals();
    }

    private void UpdateColorPickerVisuals()
    {
        if (ColorPreview is null || HueSlider is null || SaturationSlider is null || BrightnessSlider is null) return;
        var hue = Math.Clamp(HueSlider.Value, 0, 360);
        var saturation = Math.Clamp(SaturationSlider.Value / 100.0, 0, 1);
        var brightness = Math.Clamp(BrightnessSlider.Value / 100.0, 0, 1);
        var color = ColorFromHsv(hue, saturation, brightness);
        ColorPreview.Background = new SolidColorBrush(color);
        ColorHexText.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        var pureHue = ColorFromHsv(hue, 1, 1);
        SaturationSlider.Background = new LinearGradientBrush(Colors.White, pureHue, 0);
        BrightnessSlider.Background = new LinearGradientBrush(Colors.Black, ColorFromHsv(hue, saturation, 1), 0);
    }

    private static Color ColorFromHsv(double hue, double saturation, double value)
    {
        hue = ((hue % 360) + 360) % 360;
        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs((hue / 60.0 % 2) - 1));
        var m = value - chroma;
        (double r, double g, double b) = hue switch
        {
            < 60 => (chroma, x, 0),
            < 120 => (x, chroma, 0),
            < 180 => (0, chroma, x),
            < 240 => (0, x, chroma),
            < 300 => (x, 0, chroma),
            _ => (chroma, 0, x)
        };
        return Color.FromRgb(
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }

    private void ApplyColor_Click(object sender, RoutedEventArgs e)
    {
        var color = ColorFromHsv(HueSlider.Value,
            SaturationSlider.Value / 100.0,
            BrightnessSlider.Value / 100.0);
        SetLight(color.R, color.G, color.B, $"#{color.R:X2}{color.G:X2}{color.B:X2}");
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

    private void PlayMelody_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        if (_controller!.ConnectionType != ConnectionType.USB)
        {
            FeedbackText.Text = "Музыка через динамик и HD-вибрация этой библиотекой поддерживаются только по USB. Подключи DualSense кабелем.";
            return;
        }
        try
        {
            var button = (System.Windows.Controls.Button)sender;
            var melody = button.Content?.ToString() switch { "Аркада" => "arcade", "Сигнал" => "alarm", _ => "chime" };
            var path = HapticToneGenerator.Create(melody);
            _controller.SetVibrationType(Vibrations.VibrationType.Haptic_Feedback);
            _controller.SetSpeakerVolume(100);
            // Invoke by reflection because published package versions expose different PlayHaptics signatures.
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
            FeedbackText.Text = "Мелодия отправлена в аудиоканал DualSense. Для звука Windows должен видеть устройство Wireless Controller.";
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
