using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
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
    private readonly DispatcherTimer _buttonRumbleTimer;
    private readonly DispatcherTimer _calibrationTimer;
    private readonly HashSet<string> _pressedButtons = new(StringComparer.Ordinal);
    private readonly List<(double LX, double LY, double RX, double RY)> _calibrationSamples = new();
    private HwndSource? _windowSource;
    private Dualsense? _controller;
    private bool _calibrating;
    private double _leftCenterX = 128, _leftCenterY = 128, _rightCenterX = 128, _rightCenterY = 128;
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
        _buttonRumbleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
        _buttonRumbleTimer.Tick += (_, _) => StopButtonRumble();
        _calibrationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
        _calibrationTimer.Tick += (_, _) => FinishStickCalibration();
        Loaded += async (_, _) => { InitializeRawInput(); await RefreshDevicesAsync(); _scanTimer.Start(); };
        Closed += (_, _) => { _scanTimer.Stop(); _rumbleTimer.Stop(); _buttonRumbleTimer.Stop(); _calibrationTimer.Stop(); if (_windowSource != null) _windowSource.RemoveHook(RawInputWindowProc); DisconnectController(); };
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
                InputSupportText.Text = "Подключи DualSense по USB для проверки кнопок и стиков.";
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
                InputSupportText.Text = _activeTransport == "USB"
                    ? "Считывание физических кнопок и стиков включено через Windows Raw Input."
                    : "Контроллер подключён по Bluetooth. Формат входного отчёта пока не поддерживается диагностикой.";
                ResetInputIndicators();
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


    private const int WmInput = 0x00FF;
    private const uint RidInput = 0x10000003;
    private const uint RidDeviceName = 0x20000007;
    private const uint RimTypeHid = 2;
    private const uint RidevInputSink = 0x00000100;
    private const uint RidevDevNotify = 0x00002000;

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice { public ushort UsagePage; public ushort Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader { public uint Type; public uint Size; public IntPtr Device; public IntPtr WParam; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint numDevices, uint size);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder? data, ref uint size);

    private void InitializeRawInput()
    {
        var handle = new WindowInteropHelper(this).Handle;
        _windowSource = HwndSource.FromHwnd(handle);
        _windowSource?.AddHook(RawInputWindowProc);
        var registrations = new[]
        {
            new RawInputDevice { UsagePage = 1, Usage = 4, Flags = RidevInputSink | RidevDevNotify, Target = handle },
            new RawInputDevice { UsagePage = 1, Usage = 5, Flags = RidevInputSink | RidevDevNotify, Target = handle }
        };
        if (!RegisterRawInputDevices(registrations, (uint)registrations.Length, (uint)Marshal.SizeOf<RawInputDevice>()))
            InputSupportText.Text = "Windows не разрешил регистрацию Raw Input: " + Marshal.GetLastWin32Error();
    }

    private IntPtr RawInputWindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmInput)
            try { ReadRawInput(lParam); } catch (Exception ex) { InputSupportText.Text = "Ошибка чтения ввода: " + ex.Message; }
        return IntPtr.Zero;
    }

    private void ReadRawInput(IntPtr rawInput)
    {
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        if (GetRawInputData(rawInput, RidInput, IntPtr.Zero, ref size, headerSize) == uint.MaxValue || size == 0) return;
        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(rawInput, RidInput, buffer, ref size, headerSize) == uint.MaxValue) return;
            var header = Marshal.PtrToStructure<RawInputHeader>(buffer);
            if (header.Type != RimTypeHid || !IsDualSenseRawDevice(header.Device)) return;
            int reportSize = Marshal.ReadInt32(buffer, (int)headerSize);
            int reportCount = Marshal.ReadInt32(buffer, (int)headerSize + 4);
            int dataOffset = (int)headerSize + 8;
            if (reportSize < 11 || reportCount < 1 || (long)reportSize * reportCount > size - dataOffset) return;
            var report = new byte[reportSize];
            for (int i = 0; i < reportCount; i++)
            {
                Marshal.Copy(IntPtr.Add(buffer, dataOffset + i * reportSize), report, 0, reportSize);
                if (report[0] == 0x01 && report.Length >= 11) ProcessUsbInputReport(report);
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static bool IsDualSenseRawDevice(IntPtr device)
    {
        uint chars = 0;
        GetRawInputDeviceInfo(device, RidDeviceName, null, ref chars);
        if (chars == 0 || chars > 4096) return false;
        var name = new StringBuilder((int)chars + 1);
        if (GetRawInputDeviceInfo(device, RidDeviceName, name, ref chars) == uint.MaxValue) return false;
        string path = name.ToString();
        return path.Contains("VID_054C", StringComparison.OrdinalIgnoreCase) && path.Contains("PID_0CE6", StringComparison.OrdinalIgnoreCase);
    }

    private void ProcessUsbInputReport(byte[] report)
    {
        double lx = report[1], ly = report[2], rx = report[3], ry = report[4];
        if (_calibrating) _calibrationSamples.Add((lx, ly, rx, ry));
        double lnx = Math.Clamp((lx - _leftCenterX) / 127.0, -1, 1);
        double lny = Math.Clamp((_leftCenterY - ly) / 127.0, -1, 1);
        double rnx = Math.Clamp((rx - _rightCenterX) / 127.0, -1, 1);
        double rny = Math.Clamp((_rightCenterY - ry) / 127.0, -1, 1);
        Dispatcher.BeginInvoke(() =>
        {
            UpdateStickVisual(LeftStickDot, 274, 141, lnx, lny);
            UpdateStickVisual(RightStickDot, 403, 141, rnx, rny);
            LeftStickValues.Text = $"X {lnx:+0.00;-0.00;0.00}   Y {lny:+0.00;-0.00;0.00}";
            RightStickValues.Text = $"X {rnx:+0.00;-0.00;0.00}   Y {rny:+0.00;-0.00;0.00}";
            double ld = Math.Sqrt(lnx * lnx + lny * lny), rd = Math.Sqrt(rnx * rnx + rny * rny);
            bool drift = ld > 0.12 || rd > 0.12;
            DriftStatus.Text = drift ? $"Есть отклонение от центра: L {ld:0.00} • R {rd:0.00}. Отпусти стики и проверь повторно." : "Оба стика находятся близко к заданному центру.";
            DriftStatus.Foreground = drift ? new SolidColorBrush(Color.FromRgb(238,174,106)) : new SolidColorBrush(Color.FromRgb(152,165,185));
            L2Progress.Value = report[5]; R2Progress.Value = report[6];
            L2Value.Text = $"{(int)Math.Round(report[5] / 255.0 * 100)}%";
            R2Value.Text = $"{(int)Math.Round(report[6] / 255.0 * 100)}%";
            var current = DecodePressedButtons(report);
            var newPresses = current.Except(_pressedButtons).ToArray();
            foreach (var name in current) SetInputIndicator(name, true);
            foreach (var name in _pressedButtons.Except(current)) SetInputIndicator(name, false);
            if (newPresses.Length > 0) { LastInputText.Text = "Нажато: " + string.Join(", ", newPresses.Select(ReadableButtonName)); TriggerButtonHaptic(); }
            else if (current.Count == 0 && _pressedButtons.Count > 0) LastInputText.Text = "Кнопки отпущены";
            _pressedButtons.Clear(); foreach (var name in current) _pressedButtons.Add(name);
        });
    }

    private static HashSet<string> DecodePressedButtons(byte[] r)
    {
        var p = new HashSet<string>(StringComparer.Ordinal);
        byte face = r[8];
        if ((face & 0x10) != 0) p.Add("Square");
        if ((face & 0x20) != 0) p.Add("Cross");
        if ((face & 0x40) != 0) p.Add("Circle");
        if ((face & 0x80) != 0) p.Add("Triangle");
        int d = face & 0x0F;
        if (d <= 7) {
            if (d is 0 or 1 or 7) p.Add("DpadUp");
            if (d is 3 or 4 or 5) p.Add("DpadDown");
            if (d is 5 or 6 or 7) p.Add("DpadLeft");
            if (d is 1 or 2 or 3) p.Add("DpadRight");
        }
        byte b = r[9];
        if ((b & 0x01) != 0) p.Add("L1");
        if ((b & 0x02) != 0) p.Add("R1");
        if ((b & 0x04) != 0 || r[5] > 8) p.Add("L2");
        if ((b & 0x08) != 0 || r[6] > 8) p.Add("R2");
        if ((b & 0x10) != 0) p.Add("Create");
        if ((b & 0x20) != 0) p.Add("Options");
        if ((b & 0x40) != 0) p.Add("L3");
        if ((b & 0x80) != 0) p.Add("R3");
        byte s = r[10];
        if ((s & 0x01) != 0) p.Add("PS");
        if ((s & 0x02) != 0) p.Add("Touchpad");
        if ((s & 0x04) != 0) p.Add("Mute");
        return p;
    }

    private static string ReadableButtonName(string n) => n switch {
        "Square" => "□", "Cross" => "×", "Circle" => "○", "Triangle" => "△",
        "DpadUp" => "крестовина ↑", "DpadDown" => "крестовина ↓", "DpadLeft" => "крестовина ←", "DpadRight" => "крестовина →",
        "Create" => "Create", "Options" => "Options", "Touchpad" => "сенсорная панель", "Mute" => "Mute", _ => n
    };

    private void SetInputIndicator(string n, bool active)
    {
        var color = active ? Color.FromRgb(65,112,183) : Color.FromRgb(24,35,51);
        string borderName = n switch { "L3" => "TestLStick", "R3" => "TestRStick", _ => "Test" + n };
        if (FindName(borderName) is System.Windows.Controls.Border border) {
            border.Background = new SolidColorBrush(color);
            border.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(133,178,246) : Color.FromRgb(82,99,123));
        }
        if (n.StartsWith("Dpad", StringComparison.Ordinal) && FindName(n) is System.Windows.Controls.TextBlock arrow)
            arrow.Foreground = new SolidColorBrush(active ? Color.FromRgb(137,190,255) : Color.FromRgb(158,173,196));
    }

    private static void UpdateStickVisual(System.Windows.Shapes.Ellipse dot, double cx, double cy, double x, double y)
    {
        System.Windows.Controls.Canvas.SetLeft(dot, cx - 8 + x * 20);
        System.Windows.Controls.Canvas.SetTop(dot, cy - 8 - y * 20);
    }

    private void TriggerButtonHaptic()
    {
        if (_controller?.Working != true || _rumbleTimer.IsEnabled) return;
        try {
            _controller.SetVibrationType(Vibrations.VibrationType.Standard_Rumble);
            _controller.SetStandardRumble(20, 24);
            _buttonRumbleTimer.Stop(); _buttonRumbleTimer.Start();
        } catch { }
    }

    private void StopButtonRumble()
    {
        _buttonRumbleTimer.Stop();
        if (_controller?.Working == true) try { _controller.SetStandardRumble(0,0); } catch { }
    }

    private void ResetInputIndicators()
    {
        foreach (var n in new[] { "Square","Cross","Circle","Triangle","L1","R1","L2","R2","Create","Options","L3","R3","PS","Touchpad","Mute","DpadUp","DpadDown","DpadLeft","DpadRight" })
            SetInputIndicator(n, false);
        _pressedButtons.Clear(); LastInputText.Text = "Ожидаю нажатий…";
    }

    private void CalibrateSticks_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        _calibrationSamples.Clear(); _calibrating = true;
        CalibrationStatus.Text = "Измеряем нейтральное положение… Не трогай стики.";
        CalibrateButton.IsEnabled = false;
        _calibrationTimer.Stop(); _calibrationTimer.Start();
    }

    private void FinishStickCalibration()
    {
        _calibrationTimer.Stop(); _calibrating = false;
        CalibrateButton.IsEnabled = _controller?.Working == true;
        if (_calibrationSamples.Count < 20) { CalibrationStatus.Text = "Не удалось собрать достаточно данных. Проверь подключение и повтори."; return; }
        _leftCenterX = _calibrationSamples.Average(v => v.LX); _leftCenterY = _calibrationSamples.Average(v => v.LY);
        _rightCenterX = _calibrationSamples.Average(v => v.RX); _rightCenterY = _calibrationSamples.Average(v => v.RY);
        CalibrationStatus.Text = $"Центр обновлён. Получено отчётов: {_calibrationSamples.Count}.";
        _calibrationSamples.Clear();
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
            < 60 => (chroma, x, 0d),
            < 120 => (x, chroma, 0d),
            < 180 => (0d, chroma, x),
            < 240 => (0d, x, chroma),
            < 300 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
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
