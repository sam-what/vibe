using System.Windows;

namespace ScheduleApp.DesktopApp;

/// <summary>
/// Точка входа приложения. Создаёт сервисы и открывает главное окно.
/// </summary>
public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var mainWindow = new MainWindow();
        mainWindow.Show();
        base.OnStartup(e);
    }
}
