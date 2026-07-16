using System.Windows;
using DesktopToDoList.Core.Model;

namespace DesktopToDoList;

/// <summary>
/// 归档窗口：单独查看已解决条目（归档区），可把条目恢复为未解决。
/// 复用主挂件的 MainViewModel 实例，保证两窗状态同步。普通可关闭窗口，
/// 不沉底、不置顶——它是用户主动打开的视图，非常驻挂件。
/// </summary>
public partial class ArchiveWindow : Window
{
    private readonly MainViewModel _viewModel;

    public ArchiveWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
    }

    private void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Item item })
        {
            _viewModel.RestoreItem(item);
        }
    }
}
