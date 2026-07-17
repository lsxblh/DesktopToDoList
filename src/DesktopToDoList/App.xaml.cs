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

        var service = new TodoService(store, new RegistryAutostartManager());
        service.Load();

        // 启动清理归档区：只保留最近解决的若干条，删更旧的（T9，后台自动、不可撤销）。
        service.PruneArchive();

        // 首启：按默认（开机自启开启）写入注册表自启项，并就此敏感操作告知用户一次（US 27/29）。
        if (service.InitializeAutostart())
        {
            MessageBox.Show(
                "待办便签已设为开机自启，登录 Windows 时自动打开。\n" +
                "如需关闭，右键便签 → 取消勾选「开机自启」。",
                "待办便签",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        var viewModel = new MainViewModel(service);
        var window = new MainWindow(viewModel);
        window.Show();
    }
}
