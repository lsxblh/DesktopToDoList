using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Core.Services;

/// <summary>
/// 应用服务层：承载全部核心领域行为，是唯一的测试接缝（见 PRD）。
/// 平台副作用（存储、自启、桌面贴附）经注入接口隔离。
/// </summary>
public sealed class TodoService
{
    private readonly IStateStore _store;
    private AppState _state;

    public TodoService(IStateStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _state = new AppState();
    }

    /// <summary>未解决条目，按次序值升序（顶部在前）。</summary>
    public IReadOnlyList<Item> OpenItems =>
        _state.Items
            .Where(i => i.Status == ItemStatus.Open)
            .OrderBy(i => i.Order)
            .ToList();

    /// <summary>持久化的挂件位置 X；null = 从未定位过，UI 自行决定初始位置。</summary>
    public double? WindowX => _state.Window.X;

    /// <summary>持久化的挂件位置 Y；null = 从未定位过。</summary>
    public double? WindowY => _state.Window.Y;

    /// <summary>设置尺寸——宽。无设置时回落到出厂默认（见 CONTEXT.md「尺寸」）。</summary>
    public double SettledWidth => _state.Window.Width ?? WidgetDefaults.Width;

    /// <summary>设置尺寸——高。无设置时回落到出厂默认。</summary>
    public double SettledHeight => _state.Window.Height ?? WidgetDefaults.Height;

    /// <summary>
    /// 保存挂件位置（拖动顶栏移动后调用）。位置始终持久（见 CONTEXT.md「位置」）。
    /// 只改位置，不触碰设置尺寸；临时尺寸绝不经此持久化。
    /// </summary>
    public void SavePosition(double x, double y)
    {
        _state.Window.X = x;
        _state.Window.Y = y;
        Save();
    }

    /// <summary>从存储加载全部状态并重建。</summary>
    public void Load()
    {
        _state = _store.Load();
    }

    /// <summary>保存全部状态。</summary>
    public void Save()
    {
        _store.Save(_state);
    }

    /// <summary>
    /// 添加一条未解决条目。空/纯空白文本被拒绝（返回 null，不新增）。
    /// 新条目插入未解决列表顶部（次序值小于当前所有条目）。添加后持久化。
    /// </summary>
    public Item? AddItem(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var minOrder = _state.Items.Count == 0
            ? 0.0
            : _state.Items.Min(i => i.Order);

        var item = new Item
        {
            Id = Guid.NewGuid(),
            Text = text,
            Status = ItemStatus.Open,
            Order = minOrder - 1.0
        };

        _state.Items.Add(item);
        Save();
        return item;
    }
}
