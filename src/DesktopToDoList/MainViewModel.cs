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
