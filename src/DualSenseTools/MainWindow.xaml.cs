using System.Management;
using System.Windows;
using System.Windows.Threading;

namespace DualSenseTools;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer;

    public MainWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += async (_, _) => await RefreshDevicesAsync();
        Loaded += async (_, _) =>
        {
            await RefreshDevicesAsync();
            _timer.Start();
        };
        Closed += (_, _) => _timer.Stop();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

    private async Task RefreshDevicesAsync()
    {
        StatusText.Text = "Ищем DualSense…";
        DetailText.Text = "Проверка устройств Windows";
        try
        {
            var devices = await Task.Run(FindSonyControllers);
            if (devices.Count > 0)
            {
                StatusText.Text = "Контроллер обнаружен";
                DetailText.Text = $"Найдено устройств Sony: {devices.Count}. Подключение определяется Windows.";
                DeviceList.Text = string.Join(Environment.NewLine + Environment.NewLine, devices);
            }
            else
            {
                StatusText.Text = "Контроллер не найден";
                DetailText.Text = "Подключите DualSense по USB-C или Bluetooth и нажмите «Проверить снова».";
                DeviceList.Text = "Устройства с VID_054C не обнаружены.";
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось проверить устройства";
            DetailText.Text = "Проверьте разрешения Windows и повторите попытку.";
            DeviceList.Text = ex.Message;
        }
    }

    private static List<string> FindSonyControllers()
    {
        var found = new List<string>();
        using var searcher = new ManagementObjectSearcher("SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE DeviceID LIKE '%VID_054C%'");
        using var results = searcher.Get();
        foreach (ManagementObject item in results)
        {
            var name = item["Name"]?.ToString() ?? "Устройство Sony";
            var id = item["DeviceID"]?.ToString() ?? "";
            var status = item["Status"]?.ToString() ?? "Unknown";
            found.Add($"{name}\nСостояние: {status}\nID: {id}");
        }
        return found;
    }
}
