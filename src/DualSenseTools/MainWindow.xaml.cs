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

    public MainWindow()
    {
        InitializeComponent();
        _scanTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _scanTimer.Tick += async (_, _) => await RefreshDevicesAsync();
        _rumbleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _rumbleTimer.Tick += (_, _) => StopRumble();
        Loaded += async (_, _) =>
        {
            await RefreshDevicesAsync();
            _scanTimer.Start();
        };
        Closed += (_, _) =>
        {
            _scanTimer.Stop();
            _rumbleTimer.Stop();
            DisconnectController();
        };
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

    private async Task RefreshDevicesAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            if (_controller?.Working == true)
            {
                StatusText.Text = "Контроллер подключён";
                return;
            }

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
            var transport = device.OutputLength >= 500 ? "Bluetooth" : "USB";
            DeviceName.Text = "Sony DualSense Wireless Controller";
            ConnectionInfo.Text = $"{transport} • VID 054C • PID {device.ProductId:X4} • HID";
            DevicePath.Text = device.Path;

            try
            {
                DisconnectController();
                _controller = new Dualsense(device.Path);
                _controller.Start();
                StatusText.Text = "DualSense подключён";
                DetailText.Text = $"Соединение: {transport}. Приложение готово отправлять команды.";
                FeedbackText.Text = "Подключение установлено. Можно тестировать вибрацию, триггеры и световую панель.";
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
        catch (Exception ex)
        {
            StatusText.Text = "Ошибка поиска устройств";
            DetailText.Text = ex.Message;
            SetControlsEnabled(false);
        }
        finally { _refreshing = false; }
    }

    private static List<ControllerInfo> FindDualSenseDevices()
    {
        return DeviceList.Local.GetHidDevices()
            .Where(d => d.VendorID == SonyVendorId && d.ProductID == DualSenseProductId)
            .Select(d => new ControllerInfo(d.DevicePath, d.ProductID, d.GetMaxOutputReportLength()))
            .GroupBy(d => d.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private void SetControlsEnabled(bool enabled)
    {
        RumbleButton.IsEnabled = enabled;
        StopRumbleButton.IsEnabled = enabled;
        foreach (var button in FindVisualButtons(this))
        {
            if (button.Name != "RumbleButton" && button.Name != "StopRumbleButton" && button.Name != "RefreshButton")
            {
                if (button.Content?.ToString() is "Сопротивление" or "Импульс" or "Сбросить" or "Синий" or "Фиолетовый" or "Красный" or "Белый" or "Включить LED микрофона" or "Выключить LED")
                    button.IsEnabled = enabled;
            }
        }
    }

    private static IEnumerable<System.Windows.Controls.Button> FindVisualButtons(DependencyObject parent)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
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
            _rumbleTimer.Stop();
            _rumbleTimer.Start();
            FeedbackText.Text = "Команда вибрации отправлена. Тест завершится автоматически.";
        }
        catch (Exception ex) { FeedbackText.Text = "Не удалось запустить вибрацию: " + ex.Message; }
    }

    private void StopRumble_Click(object sender, RoutedEventArgs e) => StopRumble();

    private void StopRumble()
    {
        _rumbleTimer.Stop();
        if (_controller?.Working == true)
        {
            try { _controller.SetStandardRumble(0, 0); FeedbackText.Text = "Вибрация остановлена."; }
            catch (Exception ex) { FeedbackText.Text = ex.Message; }
        }
    }

    private void TriggerResistance_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetLeftTrigger(TriggerType.TriggerModes.Rigid, 0, 180, 0, 0, 0, 0, 0);
            _controller.SetRightTrigger(TriggerType.TriggerModes.Rigid, 0, 180, 0, 0, 0, 0, 0);
            FeedbackText.Text = "Профиль сопротивления отправлен на L2 и R2.";
        }
        catch (Exception ex) { FeedbackText.Text = "Ошибка триггеров: " + ex.Message; }
    }

    private void TriggerPulse_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetLeftTrigger(TriggerType.TriggerModes.Pulse_AB, 93, 84, 0, 255, 255, 0, 0);
            _controller.SetRightTrigger(TriggerType.TriggerModes.Pulse_AB, 93, 84, 0, 255, 255, 0, 0);
            FeedbackText.Text = "Импульсный эффект отправлен на оба адаптивных триггера.";
        }
        catch (Exception ex) { FeedbackText.Text = "Ошибка триггеров: " + ex.Message; }
    }

    private void TriggerOff_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureConnected()) return;
        try
        {
            _controller!.SetLeftTrigger(TriggerType.TriggerModes.Off, 0, 0, 0, 0, 0, 0, 0);
            _controller.SetRightTrigger(TriggerType.TriggerModes.Off, 0, 0, 0, 0, 0, 0, 0);
            FeedbackText.Text = "Адаптивные триггеры сброшены.";
        }
        catch (Exception ex) { FeedbackText.Text = ex.Message; }
    }

    private void SetLight(byte r, byte g, byte b, string name)
    {
        if (!EnsureConnected()) return;
        try { _controller!.SetLightbar(r, g, b); FeedbackText.Text = $"Цвет световой панели изменён: {name}."; }
        catch (Exception ex) { FeedbackText.Text = "Не удалось изменить подсветку: " + ex.Message; }
    }

    private void Blue_Click(object sender, RoutedEventArgs e) => SetLight(35, 100, 255, "синий");
    private void Purple_Click(object sender, RoutedEventArgs e) => SetLight(150, 55, 255, "фиолетовый");
    private void Red_Click(object sender, RoutedEventArgs e) => SetLight(255, 45, 55, "красный");
    private void White_Click(object sender, RoutedEventArgs e) => SetLight(235, 240, 255, "белый");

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

    private void DisconnectController()
    {
        try { _controller?.Dispose(); } catch { }
        _controller = null;
    }

    private sealed record ControllerInfo(string Path, int ProductId, int OutputLength);
}
