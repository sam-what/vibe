using System.Windows;

namespace ScheduleApp.DesktopApp;

/// <summary>
/// Главное окно. Данные привязаны к MainViewModel; логика перенесена во ViewModel.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
