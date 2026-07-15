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
        RefreshOpenItems();
    }

    /// <summary>绑定到列表的未解决条目（顶部在前）。</summary>
    public ObservableCollection<Item> OpenItems { get; }

    /// <summary>添加一条；空文本被服务层拒绝，返回是否新增成功。</summary>
    public bool AddItem(string text)
    {
        var item = _service.AddItem(text);
        if (item is null)
        {
            return false;
        }

        RefreshOpenItems();
        return true;
    }

    private void RefreshOpenItems()
    {
        OpenItems.Clear();
        foreach (var item in _service.OpenItems)
        {
            OpenItems.Add(item);
        }
    }
}
