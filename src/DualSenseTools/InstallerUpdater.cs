using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DualSenseTools;

internal static class InstallerUpdater
{
    public static void Start(string installerPath, int currentProcessId)
    {
        if (!File.Exists(installerPath)) throw new FileNotFoundException("Установщик не найден.", installerPath);
        var scriptPath = Path.Combine(Path.GetTempPath(), "DualSenseTools-Update-" + Guid.NewGuid().ToString("N") + ".ps1");
        var appPath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DualSenseTools.exe");
        var script = """
param([int]$OldPid,[string]$Setup,[string]$App)
try {
  Wait-Process -Id $OldPid -ErrorAction SilentlyContinue
  Start-Process -FilePath $Setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/CLOSEAPPLICATIONS','/RESTARTAPPLICATIONS' -Wait
  if (Test-Path $App) { Start-Process -FilePath $App }
} finally {
  Remove-Item -LiteralPath $Setup -Force -ErrorAction SilentlyContinue
  Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
}
""";
        File.WriteAllText(scriptPath, script);
        var start = new ProcessStartInfo("powershell.exe")
        {
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\" -OldPid {currentProcessId} -Setup \"{installerPath}\" -App \"{appPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        Process.Start(start) ?? throw new InvalidOperationException("Не удалось запустить помощник обновления.");
    }
}
