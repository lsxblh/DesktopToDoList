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

        // 删除后弹出的撤销条：点「撤销」把被删的归档条目原样加回归档区。
        UndoBarControl.UndoRequested += item => _viewModel.UndoDelete(item);
    }

    private void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Item item })
        {
            _viewModel.RestoreItem(item);
        }
    }

    private void ItemDeleteButton_Click(object sender, RoutedEventArgs e)
    {
        // 点垃圾桶彻底删除归档条目（US 16）：即删即落盘，弹撤销条数秒内可恢复。
        if (sender is FrameworkElement { DataContext: Item item } &&
            _viewModel.DeleteItem(item) is Item deleted)
        {
            UndoBarControl.Show(deleted);
        }
    }
}
