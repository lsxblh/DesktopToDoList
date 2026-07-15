using System.IO;
using System.Windows;
using DesktopToDoList.Core.Services;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DesktopToDoList");
        var store = new JsonStateStore(Path.Combine(dataDir, "todolist.json"));

        var service = new TodoService(store);
        service.Load();

        var viewModel = new MainViewModel(service);
        var window = new MainWindow(viewModel);
        window.Show();
    }
}
