using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace DesktopToDoList;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        // 尺寸：启动恢复到设置尺寸（无设置则出厂默认）。临时尺寸（拖右下角 grip）
        // 不持久化，故重启自然回落到这里。
        Width = _viewModel.SettledWidth;
        Height = _viewModel.SettledHeight;

        // 位置：持久记住则恢复，否则交给系统居中。
        if (_viewModel.WindowX is double x && _viewModel.WindowY is double y)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            // 夹到虚拟屏幕内，防换显示器/改分辨率后挂件落到屏外拖不回来。
            var (clampedX, clampedY) = ClampToVirtualScreen(x, y);
            Left = clampedX;
            Top = clampedY;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        SourceInitialized += MainWindow_SourceInitialized;
    }

    /// <summary>
    /// 把恢复的位置夹进虚拟屏幕边界内，保证挂件至少大部分可见、可拖回。
    /// 多显示器时虚拟屏可含负坐标，故用 VirtualScreen 的四至而非主屏。
    /// </summary>
    private (double X, double Y) ClampToVirtualScreen(double x, double y)
    {
        var minX = SystemParameters.VirtualScreenLeft;
        var minY = SystemParameters.VirtualScreenTop;
        // 减去整窗宽高，保证整个挂件都落在虚拟屏内、不越出任何一边。
        var maxX = minX + SystemParameters.VirtualScreenWidth - Width;
        var maxY = minY + SystemParameters.VirtualScreenHeight - Height;

        var clampedX = Math.Max(minX, Math.Min(x, maxX));
        var clampedY = Math.Max(minY, Math.Min(y, maxY));
        return (clampedX, clampedY);
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        // 让挂件沉到最底层，工作时被其他窗口盖住、回到桌面即可见（ADR-0001）。
        var handle = new WindowInteropHelper(this).Handle;
        DesktopSinker.Sink(handle);
    }

    private void DragBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // 拖动顶栏移动挂件，松手后持久化位置。
        DragMove();
        _viewModel.SavePosition(Left, Top);
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }

    private ArchiveWindow? _archiveWindow;

    private void ArchiveMenuItem_Click(object sender, RoutedEventArgs e)
    {
        // 复用同一 ViewModel，保证主/归档两窗状态同步；已开则激活，不重复开。
        if (_archiveWindow is null)
        {
            _archiveWindow = new ArchiveWindow(_viewModel) { Owner = this };
            _archiveWindow.Closed += (_, _) => _archiveWindow = null;
            _archiveWindow.Show();
        }
        else
        {
            _archiveWindow.Activate();
        }
    }

    private void ItemCheckBox_Checked(object sender, RoutedEventArgs e)
    {
        // 勾选即视为已解决、自动进归档区（US 7/8）。
        if (sender is FrameworkElement { DataContext: Core.Model.Item item })
        {
            _viewModel.ResolveItem(item);
        }
    }

    // ---- T5 就地编辑：双击进入，回车/失焦提交，Esc 取消（US 11） ----

    private void ItemText_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // 双击正文进入编辑：去只读、显橙色边框、聚焦并全选，方便直接改。
        if (sender is System.Windows.Controls.TextBox box)
        {
            box.IsReadOnly = false;
            box.BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush");
            box.Focus();
            box.SelectAll();
        }
    }

    private void ItemText_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not System.Windows.Controls.TextBox box || box.IsReadOnly)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CommitEdit(box);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelEdit(box);
        }
    }

    private void ItemText_LostFocus(object sender, RoutedEventArgs e)
    {
        // 失焦即提交（点到别处也算改完）。
        if (sender is System.Windows.Controls.TextBox box)
        {
            CommitEdit(box);
        }
    }

    /// <summary>提交编辑：空文本被服务层拒绝时还原原文。回只读态。</summary>
    private void CommitEdit(System.Windows.Controls.TextBox box)
    {
        // 已是只读说明本次编辑已结束（如回车提交后又触发 LostFocus），避免重复保存。
        if (box.IsReadOnly)
        {
            return;
        }

        box.IsReadOnly = true;
        box.BorderBrush = System.Windows.Media.Brushes.Transparent;

        if (box.DataContext is not Core.Model.Item item)
        {
            return;
        }

        if (!_viewModel.EditItem(item, box.Text))
        {
            // 拒绝（空/纯空白）：还原为原文，不留下空框。
            // 用 SetCurrentValue 而非 box.Text=（SetValue 会移除 OneWay 绑定，
            // 令回收后的容器显示错条目残留文本）。
            box.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, item.Text);
        }
    }

    /// <summary>取消编辑：还原原文、回只读态，不持久化。</summary>
    private void CancelEdit(System.Windows.Controls.TextBox box)
    {
        box.IsReadOnly = true;
        box.BorderBrush = System.Windows.Media.Brushes.Transparent;
        if (box.DataContext is Core.Model.Item item)
        {
            // 同上：SetCurrentValue 保住 OneWay 绑定，防容器回收后串文本。
            box.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, item.Text);
        }
    }

    private void InputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if (_viewModel.AddItem(InputBox.Text))
        {
            InputBox.Clear();
        }
    }
}
