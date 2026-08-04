using System.Collections.ObjectModel;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList;

/// <summary>
/// 主挂件 ViewModel：把服务层的未解决条目暴露给 XAML 绑定。
/// T1 仅支持添加与展示；后续工单在此扩展勾选/编辑/排序等。
/// </summary>
public sealed class MainViewModel
{
    private readonly TodoService _service;

    public MainViewModel(TodoService service)
    {
        _service = service;
        OpenItems = new ObservableCollection<Item>();
        ResolvedItems = new ObservableCollection<Item>();
        // App 启动已 Load 一次（记下 mtime）；这里再查一次若磁盘更新则 reload，
        // 确保首帧拿到 CLI 刚写入的最新数据（ADR-0004）。LoadIfStale 后必须显式
        // Refresh() 重建集合，否则 binding 不会自动重查（spec §G「自审补 3」）。
        _service.LoadIfStale();
        Refresh();
    }

    /// <summary>绑定到主列表的未解决条目（顶部在前）。</summary>
    public ObservableCollection<Item> OpenItems { get; }

    /// <summary>绑定到归档窗口的已解决条目（最近解决在最上）。</summary>
    public ObservableCollection<Item> ResolvedItems { get; }

    /// <summary>启动时的挂件位置 X；null = 从未定位过，窗口自行决定初始位置。</summary>
    public double? WindowX => _service.WindowX;

    /// <summary>启动时的挂件位置 Y；null = 从未定位过。</summary>
    public double? WindowY => _service.WindowY;

    /// <summary>设置尺寸——宽（无设置回落出厂默认）。</summary>
    public double SettledWidth => _service.SettledWidth;

    /// <summary>设置尺寸——高（无设置回落出厂默认）。</summary>
    public double SettledHeight => _service.SettledHeight;

    /// <summary>拖动顶栏移动后保存位置。临时尺寸不经此持久化。</summary>
    public void SavePosition(double x, double y) => _service.SavePosition(x, y);

    /// <summary>添加一条；空文本被服务层拒绝，返回是否新增成功。</summary>
    public bool AddItem(string text)
    {
        var item = _service.AddItem(text);
        if (item is null)
        {
            return false;
        }

        Refresh();
        return true;
    }

    /// <summary>勾选一条为已解决，它随即离开主列表进入归档区。</summary>
    public void ResolveItem(Item item)
    {
        _service.ResolveItem(item.Id);
        Refresh();
    }

    /// <summary>从归档区恢复一条为未解决，它重回主列表顶部。</summary>
    public void RestoreItem(Item item)
    {
        _service.RestoreItem(item.Id);
        Refresh();
    }

    /// <summary>
    /// 就地编辑一条的文本。空文本被服务层拒绝，返回是否成功。
    /// 文本就地更新、不改状态与次序，故无需重建列表（沿用同一 Item 引用）。
    /// </summary>
    public bool EditItem(Item item, string text) => _service.EditItem(item.Id, text);

    /// <summary>拖拽重排：把一条移到未解决列表的目标索引。重排后重建列表以反映新次序。</summary>
    public void MoveItem(Item item, int newIndex)
    {
        _service.MoveItem(item.Id, newIndex);
        Refresh();
    }

    /// <summary>
    /// 彻底删除一条（未解决区或归档区皆可）。即删即落盘，返回被删条目供撤销；
    /// 未知 id 返回 null。删完重建列表，下面的条目自动上顶。
    /// </summary>
    public Item? DeleteItem(Item item)
    {
        var deleted = _service.DeleteItem(item.Id);
        if (deleted is not null)
        {
            Refresh();
        }

        return deleted;
    }

    /// <summary>撤销删除：把被删条目原样加回，它落回原区原位。加回后重建列表。</summary>
    public void UndoDelete(Item item)
    {
        _service.UndoDelete(item);
        Refresh();
    }

    /// <summary>开机自启是否开启（供右键菜单同步勾选态）。</summary>
    public bool AutostartEnabled => _service.AutostartEnabled;

    /// <summary>用户从右键菜单切换开机自启：写/删注册表并持久化。</summary>
    public void SetAutostart(bool enabled) => _service.SetAutostart(enabled);

    /// <summary>
    /// 检查磁盘是否比内存新；是则 reload 并重建集合（窗口激活时调用，让「切回 GUI 就能
    /// 看到 CLI 刚加的内容」成立——ADR-0004 触发时机从「仅 mutation 入口」扩展出
    /// 「窗口激活」这一条）。返回是否真的 reload 了。
    /// </summary>
    public bool RefreshIfStale()
    {
        if (!_service.LoadIfStale())
        {
            return false;
        }

        Refresh();
        return true;
    }

    private void Refresh()
    {
        OpenItems.Clear();
        foreach (var item in _service.OpenItems)
        {
            OpenItems.Add(item);
        }

        ResolvedItems.Clear();
        foreach (var item in _service.ResolvedItems)
        {
            ResolvedItems.Add(item);
        }
    }
}
