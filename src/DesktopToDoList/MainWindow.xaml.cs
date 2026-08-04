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
    private readonly System.Windows.Threading.DispatcherTimer _reloadTimer;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        // 删除后弹出的撤销条：点「撤销」把被删条目原样加回原区原位。
        UndoBarControl.UndoRequested += item => _viewModel.UndoDelete(item);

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

        // 用户切回挂件（窗口激活）时检查外部改动：磁盘已被 CLI 更新则 reload+刷新，
        // 让「切回 GUI 就能看到 agent 刚加的内容」成立（ADR-0004 触发时机扩展，
        // 不实时监听、仍是纯 mtime 检查）。
        Activated += MainWindow_Activated;

        // 挂件沉底（HWND_BOTTOM，ADR-0001）后只有点击它才激活，Activated 兜不住
        // 「回到桌面看不点击」的场景。加轻量定时轮询兜底：每 2s 一次 mtime 检查，
        // 变了才 reload+刷新（mtime 未变时零开销短路），让 CLI 新内容即使不点击
        // 也最多延迟一个周期出现。仍是纯 mtime 检查，非 FileSystemWatcher。
        // 用 Background 优先级：轮询只在 UI 空闲时跑，拖拽/就地编辑/渲染时
        // 不与交互争抢线程。
        _reloadTimer = new System.Windows.Threading.DispatcherTimer(
            System.Windows.Threading.DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _reloadTimer.Tick += (_, _) => _viewModel.RefreshIfStale();
        _reloadTimer.Start();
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

    /// <summary>窗口重新激活（用户从别处切回挂件）：若磁盘比内存新则 reload 刷新，让 CLI 刚加的内容立即可见。</summary>
    private void MainWindow_Activated(object? sender, EventArgs e)
    {
        _viewModel.RefreshIfStale();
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

    private void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        // 每次打开右键菜单时把勾选态同步到当前设置，防止显示与实际不符。
        AutostartMenuItem.IsChecked = _viewModel.AutostartEnabled;
    }

    private void AutostartMenuItem_Click(object sender, RoutedEventArgs e)
    {
        // 点击后 IsChecked 已翻转，按新值写/删注册表并持久化（US 28）。
        _viewModel.SetAutostart(AutostartMenuItem.IsChecked);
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

    private void ItemDeleteButton_Click(object sender, RoutedEventArgs e)
    {
        // 点垃圾桶彻底删除（US 15）：即删即落盘，下面条目自动上顶，弹撤销条数秒内可恢复。
        if (sender is FrameworkElement { DataContext: Core.Model.Item item } &&
            _viewModel.DeleteItem(item) is Core.Model.Item deleted)
        {
            UndoBarControl.Show(deleted);
        }
    }

    // ---- T6 拖拽排序：按住条目拖动调整未解决列表次序（US 12–14） ----

    /// <summary>鼠标按下的起点；用于判断移动是否超过拖动阈值再启动拖放。</summary>
    private Point _dragStart;

    /// <summary>按下时命中的待拖条目；null = 本次按下不构成拖动起手（如点在勾选框/编辑框上）。</summary>
    private Core.Model.Item? _dragCandidate;

    private void OpenList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = null;

        // 编辑中不拖：避免与就地编辑的选词、拖选冲突（T5）。
        if (_editingBox is not null)
        {
            return;
        }

        // 点在勾选框上不拖：让勾选照常触发归档（US 7/8），不被拖放拦截。
        if (e.OriginalSource is DependencyObject src && FindAncestor<System.Windows.Controls.CheckBox>(src) is not null)
        {
            return;
        }

        // 点在垃圾桶按钮上不拖：让删除照常触发（US 15），轻微移动不误启拖放。
        if (e.OriginalSource is DependencyObject btnSrc && FindAncestor<System.Windows.Controls.Button>(btnSrc) is not null)
        {
            return;
        }

        // 命中某个条目容器才算候选（点在空白处不拖）。
        if (ItemFromEventSource(e.OriginalSource) is Core.Model.Item item)
        {
            _dragStart = e.GetPosition(null);
            _dragCandidate = item;
        }
    }

    private void OpenList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragCandidate is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        // 超过系统拖动阈值才真正启动拖放：区分「拖动」与「点击/双击」，
        // 双击进编辑（T5）不会误触发拖放。
        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var dragged = _dragCandidate;
        _dragCandidate = null;
        DragDrop.DoDragDrop(OpenList, dragged, DragDropEffects.Move);
    }

    private void OpenList_DragOver(object sender, DragEventArgs e)
    {
        // 只接受本列表内条目的重排拖动；其余（如外部文件）不给放置反馈。
        e.Effects = e.Data.GetDataPresent(typeof(Core.Model.Item))
            ? DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;

        // 拖动时 DoDragDrop 独占鼠标、滚轮失效，长列表够不到底部；
        // 故指针靠近上/下边缘时自动滚动，把看不见的条目带进视野再放下。
        var sv = OpenListScrollViewer();
        if (sv is null)
        {
            return;
        }

        var y = e.GetPosition(OpenList).Y;
        const double edge = 24;   // 触发自动滚动的边缘热区高度
        const double step = 30;   // 每次 DragOver 滚动的量（约一条）
        if (y < edge)
        {
            sv.ScrollToVerticalOffset(sv.VerticalOffset - step);
        }
        else if (y > OpenList.ActualHeight - edge)
        {
            sv.ScrollToVerticalOffset(sv.VerticalOffset + step);
        }
    }

    private void OpenList_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(Core.Model.Item)) is not Core.Model.Item dragged)
        {
            return;
        }

        var fromIndex = _viewModel.OpenItems.IndexOf(dragged);
        if (fromIndex < 0)
        {
            return;
        }

        // 落点命中某条目则让 dragged 占据该条目的视觉行；落在末尾空白处则移到最底。
        int targetIndex;
        if (ItemFromEventSource(e.OriginalSource) is Core.Model.Item target)
        {
            var to = _viewModel.OpenItems.IndexOf(target);
            // MoveItem 的 newIndex 是「移除 dragged 后」列表里的插入位。无论拖动方向，直接用
            // 目标的视觉索引 to 即可让 dragged 落到目标原来的视觉行、目标顺势让位：
            // 向下拖（源在目标之上）时，移除源使目标上移到 to-1，把 dragged 插在 to 恰好落其后=原视觉行；
            // 向上拖（源在目标之下）时，移除源不影响目标，插在 to 即目标原位。故不分方向、不减一。
            // （早期 `to > fromIndex ? to-1 : to` 把方向修正写反，向下拖相邻一格会触发 MoveItem
            //  的 newIndex==oldIndex 短路而原地不动，见 /diagnosing-bugs 结论。）
            targetIndex = to;
        }
        else
        {
            targetIndex = _viewModel.OpenItems.Count - 1;
        }

        _viewModel.MoveItem(dragged, targetIndex);
    }

    /// <summary>从事件源向上找承载条目的 ListBoxItem，取其数据 Item；找不到返回 null。</summary>
    private Core.Model.Item? ItemFromEventSource(object source)
    {
        if (source is DependencyObject node &&
            FindAncestor<System.Windows.Controls.ListBoxItem>(node) is { DataContext: Core.Model.Item item })
        {
            return item;
        }
        return null;
    }

    /// <summary>从 node 起向上遍历可视树，找到首个 T 类型的祖先（含自身）。</summary>
    private static T? FindAncestor<T>(DependencyObject node) where T : DependencyObject
    {
        for (DependencyObject? cur = node; cur is not null; cur = System.Windows.Media.VisualTreeHelper.GetParent(cur))
        {
            if (cur is T match)
            {
                return match;
            }
        }
        return null;
    }

    /// <summary>取未解决列表内部的 ScrollViewer（用于拖动时自动滚动）；模板未生成时返回 null。</summary>
    private System.Windows.Controls.ScrollViewer? OpenListScrollViewer()
    {
        // 广度优先遍历可视树找内部 ScrollViewer；只此一处用，不作泛型一般化。
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(OpenList);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(node, i);
                if (child is System.Windows.Controls.ScrollViewer sv)
                {
                    return sv;
                }
                queue.Enqueue(child);
            }
        }
        return null;
    }

    // ---- T5 就地编辑：双击进入，回车/失焦提交，Esc 取消（US 11） ----

    /// <summary>当前正在编辑的条目文本框；null = 无。用于窗口级点击外部时提交。</summary>
    private System.Windows.Controls.TextBox? _editingBox;

    private void ItemText_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // 双击正文进入编辑：去只读、显橙色边框、聚焦并全选，方便直接改。
        if (sender is System.Windows.Controls.TextBox box)
        {
            box.IsReadOnly = false;
            box.BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush");
            box.Focus();
            box.SelectAll();
            _editingBox = box;
        }
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // 点击落在编辑框之外时提交（点应用内空白、顶栏、勾选框等不可获焦处，
        // LostFocus 不会触发，故在此兜底）。点在编辑框内则不管，交给正常编辑。
        if (_editingBox is null)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject src && IsDescendantOf(src, _editingBox))
        {
            return;
        }

        CommitEdit(_editingBox);
    }

    /// <summary>判断 node 是否为 ancestor 自身或其可视/逻辑子孙。</summary>
    private static bool IsDescendantOf(DependencyObject node, DependencyObject ancestor)
    {
        for (DependencyObject? cur = node; cur is not null; cur = System.Windows.Media.VisualTreeHelper.GetParent(cur))
        {
            if (ReferenceEquals(cur, ancestor))
            {
                return true;
            }
        }
        return false;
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
            // 提交后主动移走键盘焦点：让光标消失、编辑态视觉上结束（否则回车后
            // 光标仍在闪，看着像没生效）。移焦触发的 LostFocus 会被只读守卫短路，不二次保存。
            MoveFocusOff(box);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelEdit(box);
            MoveFocusOff(box);
        }
    }

    /// <summary>把键盘焦点从条目文本框移到 ListBox 容器上，结束编辑的视觉态。</summary>
    private void MoveFocusOff(System.Windows.Controls.TextBox box)
    {
        var scope = FocusManager.GetFocusScope(box);
        FocusManager.SetFocusedElement(scope, this);
        Keyboard.ClearFocus();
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
        _editingBox = null;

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
        _editingBox = null;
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
