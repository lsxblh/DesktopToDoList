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
    private readonly IAutostartManager _autostart;
    private readonly string? _dataFilePath; // null → 不做 mtime 检查（测试注入 fake store 时用）
    private DateTime? _lastKnownMtime;      // 最近一次加载时记录的文件修改时间（UTC）
    private AppState _state;

    public TodoService(IStateStore store, IAutostartManager autostart, string? dataFilePath = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _autostart = autostart ?? throw new ArgumentNullException(nameof(autostart));
        _dataFilePath = dataFilePath;
        _state = new AppState();
    }

    /// <summary>未解决条目，按次序值升序（顶部在前）。</summary>
    public IReadOnlyList<Item> OpenItems =>
        _state.Items
            .Where(i => i.Status == ItemStatus.Open)
            .OrderBy(i => i.Order)
            .ToList();

    /// <summary>已解决条目（归档区），按解决时间降序——最近解决的在最上。</summary>
    public IReadOnlyList<Item> ResolvedItems =>
        _state.Items
            .Where(i => i.Status == ItemStatus.Resolved)
            .OrderByDescending(i => i.ResolvedAt)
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
        LoadIfStale(); // 入口：防覆盖外部（CLI）写入（ADR-0004）
        _state.Window.X = x;
        _state.Window.Y = y;
        Save();
    }

    /// <summary>从存储加载全部状态并重建，同时记录当前文件 mtime（供 <see cref="LoadIfStale"/> 判旧）。</summary>
    public void Load()
    {
        _state = _store.Load();
        RefreshMtime();
    }

    /// <summary>
    /// 若磁盘文件比内存新则 reload 并返回 true，否则返回 false（GUI 侧防覆盖 CLI 刚写入的内容，
    /// 见 ADR-0004）。无数据文件路径（测试用 fake store）或文件不存在时不检查、不抛异常。
    /// 首次启动无 mtime 记录时：只要文件存在就 reload 一次，保证首帧拿到磁盘最新数据。
    /// </summary>
    public bool LoadIfStale()
    {
        if (_dataFilePath is null)
        {
            return false;
        }

        if (!File.Exists(_dataFilePath))
        {
            return false;
        }

        var current = File.GetLastWriteTimeUtc(_dataFilePath);
        if (_lastKnownMtime.HasValue && current <= _lastKnownMtime.Value)
        {
            return false;
        }

        _state = _store.Load();
        _lastKnownMtime = current;
        return true;
    }

    /// <summary>记录当前磁盘文件的 mtime。文件不存在时不清除旧记录——文件被删再重建后 mtime 必变，<see cref="LoadIfStale"/> 自会判出。</summary>
    private void RefreshMtime()
    {
        if (_dataFilePath is not null && File.Exists(_dataFilePath))
        {
            _lastKnownMtime = File.GetLastWriteTimeUtc(_dataFilePath);
        }
    }

    /// <summary>保存全部状态。</summary>
    public void Save()
    {
        _store.Save(_state);
    }

    /// <summary>
    /// 添加一条未解决条目。空/纯空白文本被拒绝（返回 null，不新增）。
    /// 新条目插入未解决列表顶部（次序值小于当前所有条目）。添加后持久化。
    /// <paramref name="source"/> 默认 Manual（GUI 路径）；CLI 显式传 Agent 供删除权限判定。
    /// </summary>
    public Item? AddItem(string text, ItemSource source = ItemSource.Manual)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        LoadIfStale(); // 校验后、添加前：次序值基于 reload 后 state 计算，防覆盖外部写入（ADR-0004）

        var minOrder = _state.Items.Count == 0
            ? 0.0
            : _state.Items.Min(i => i.Order);

        var item = new Item
        {
            Id = Guid.NewGuid(),
            Text = text,
            Status = ItemStatus.Open,
            Order = minOrder - 1.0,
            Source = source
        };

        _state.Items.Add(item);
        Save();
        return item;
    }

    /// <summary>
    /// 勾选一个条目为已解决：置 Resolved、记下解决时间，它随即离开未解决列表进入归档区。
    /// 未知 id 或已是已解决则无操作、不持久化。变更后持久化。
    /// </summary>
    public void ResolveItem(Guid id)
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        var item = _state.Items.FirstOrDefault(i => i.Id == id && i.Status == ItemStatus.Open);
        if (item is null)
        {
            return;
        }

        item.Status = ItemStatus.Resolved;
        item.ResolvedAt = DateTime.Now;
        Save();
    }

    /// <summary>
    /// 从归档区恢复一个条目为未解决：清回 Open、清空解决时间，并重排到未解决列表顶部
    /// （与新增行为一致，见工单决策）。未知 id 或本就未解决则无操作、不持久化。变更后持久化。
    /// </summary>
    public void RestoreItem(Guid id)
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        var item = _state.Items.FirstOrDefault(i => i.Id == id && i.Status == ItemStatus.Resolved);
        if (item is null)
        {
            return;
        }

        var minOrder = _state.Items.Min(i => i.Order);
        item.Status = ItemStatus.Open;
        item.ResolvedAt = null;
        item.Order = minOrder - 1.0;
        Save();
    }

    /// <summary>
    /// 就地编辑一个条目的文本（改错字、补细节）。沿用非空约束：空/纯空白文本被拒绝
    /// （返回 false，不改动、不持久化）。编辑只改文本，不触碰状态与次序值。
    /// 未知 id 亦返回 false、不持久化。成功编辑后返回 true 并持久化。
    /// </summary>
    public bool EditItem(Guid id, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        LoadIfStale(); // 校验后、编辑前：基于 reload 后 state 定位条目，防覆盖外部写入（ADR-0004）

        var item = _state.Items.FirstOrDefault(i => i.Id == id);
        if (item is null)
        {
            return false;
        }

        // 文本未变则不落盘（避免误入编辑后失焦触发无谓的原子写）。
        if (item.Text == text)
        {
            return true;
        }

        item.Text = text;
        Save();
        return true;
    }

    /// <summary>
    /// 拖拽重排：把一个未解决条目移到未解决列表的目标索引 <paramref name="newIndex"/> 处
    /// （0 = 顶部），重排后对全部未解决条目按新次序重写连续的显式次序值并持久化。
    /// 目标索引超界会被夹到有效范围 [0, 未解决数-1]。
    /// 次序未变（含夹后回到原位）、未知 id、或条目不在未解决列表（已归档）则无操作、不持久化。
    /// 只重写未解决条目的次序值，不触碰归档条目——新增仍取全局最小次序值减一，故永远落在顶部，
    /// 不受既往重排影响（见 CONTEXT.md「排序」与 tickets T6 决策）。
    /// </summary>
    public void MoveItem(Guid id, int newIndex)
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        var open = _state.Items
            .Where(i => i.Status == ItemStatus.Open)
            .OrderBy(i => i.Order)
            .ToList();

        var oldIndex = open.FindIndex(i => i.Id == id);
        if (oldIndex < 0)
        {
            return; // 未知 id 或条目已归档，不在未解决列表。
        }

        // 目标索引夹到有效范围，防 UI 传入越界值把条目算飞。
        newIndex = Math.Max(0, Math.Min(newIndex, open.Count - 1));
        if (newIndex == oldIndex)
        {
            return; // 次序未变（含拖回原位）：不落盘，避免无谓的原子写。
        }

        var item = open[oldIndex];
        open.RemoveAt(oldIndex);
        open.Insert(newIndex, item);

        // 按新的显示次序重写连续次序值（0,1,2,…）；只动未解决条目。
        for (var i = 0; i < open.Count; i++)
        {
            open[i].Order = i;
        }

        Save();
    }

    /// <summary>
    /// 彻底删除一个条目（区别于「已解决/归档」的状态流转，是从状态里抹掉）。未解决区与
    /// 归档区的条目都可删。即删即落盘（见 tickets T7 落盘决策：整份状态单文件保存，无法
    /// 延迟到撤销超时才落盘），并返回被删条目对象供 UI 在撤销窗口内 <see cref="UndoDelete"/>。
    /// 未知 id 则返回 null、不持久化。删除只移除条目，不触碰其 <see cref="Item.Status"/>/
    /// <see cref="Item.Order"/>/<see cref="Item.ResolvedAt"/>，故撤销时能原样落回原区原位。
    /// </summary>
    public Item? DeleteItem(Guid id)
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        var item = _state.Items.FirstOrDefault(i => i.Id == id);
        if (item is null)
        {
            return null;
        }

        _state.Items.Remove(item);
        Save();
        return item;
    }

    /// <summary>
    /// 撤销一次删除：把 <see cref="DeleteItem"/> 返回的条目原样加回并持久化。条目自身的
    /// 状态与次序值未在删除时改动，故未解决条目落回原来的相对位置、已解决条目回到归档区。
    /// 超时未撤销则由 UI 丢弃该引用、不再调用此方法（超时属 UI 职责，不碰服务层）。
    /// </summary>
    public void UndoDelete(Item item)
    {
        // 入口：防覆盖外部写入。ADR-0004 的方法表未列本方法，但设计原则是「每个 mutation
        // 入口都调 LoadIfStale」——撤销同样 Save 整份 state，若磁盘已被 CLI 更新而这里不 reload，
        // 撤销会把 CLI 刚写的内容覆盖掉。补上以保持一致性（与 DeleteItem 同属即删即落盘类）。
        LoadIfStale();
        _state.Items.Add(item);
        Save();
    }

    /// <summary>
    /// 归档区自动清理（见 tickets T9）：归档条目超过 <see cref="ArchiveDefaults.MaxArchived"/> 条时，
    /// 按 <see cref="Item.ResolvedAt"/> 降序只保留最近的 N 条、永久删除更旧的并持久化。区别于
    /// <see cref="DeleteItem"/> 的手动删除——这是后台自动、不可撤销（用户没在看，弹撤销无意义）。
    /// 未超上限则无操作、不落盘。只移除归档条目，不触碰未解决条目。
    /// 由 UI 在启动加载后显式调用（触发时机属 UI/启动职责，不由 <see cref="Load"/> 隐式触发）。
    /// </summary>
    public void PruneArchive()
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        var archived = _state.Items
            .Where(i => i.Status == ItemStatus.Resolved)
            .OrderByDescending(i => i.ResolvedAt)
            .ToList();

        if (archived.Count <= ArchiveDefaults.MaxArchived)
        {
            return; // 未超上限：不落盘，避免无谓的原子写。
        }

        // 跳过要保留的最近 N 条，其余（更旧的）永久移除。
        foreach (var stale in archived.Skip(ArchiveDefaults.MaxArchived))
        {
            _state.Items.Remove(stale);
        }

        Save();
    }

    /// <summary>开机自启是否开启（读设置模型，非探测注册表）。</summary>
    public bool AutostartEnabled => _state.Settings.Autostart;

    /// <summary>
    /// 用户显式切换开机自启：更新设置、调自启接口写/删注册表项、落盘。
    /// 值未变则短路——不重复调接口、不落盘（沿用项目「未变不落盘」约定）。
    /// </summary>
    public void SetAutostart(bool enabled)
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        if (_state.Settings.Autostart == enabled)
        {
            return;
        }

        _state.Settings.Autostart = enabled;
        if (enabled)
        {
            _autostart.Enable();
        }
        else
        {
            _autostart.Disable();
        }

        Save();
    }

    /// <summary>
    /// 首启初始化开机自启（US 27、29）。仅首次生效：<see cref="Settings.AutostartInformed"/>
    /// 为 false 时——按默认设置（默认开启）写/删注册表项。
    /// 开启且<b>真写入成功</b>时置 informed、落盘并返回 true，供 UI 就「已写入注册表自启项」
    /// 告知用户一次；若写入失败（如拿不到可执行文件路径），不锁 informed、不落盘、返回 false，
    /// 下次启动重试（不谎报已开启）。设置为关闭时移除注册表项、置 informed、落盘，返回 false（不告知）。
    /// 此后启动 informed 已为 true，直接返回 false、不碰注册表也不落盘。用户改主意走 <see cref="SetAutostart"/>。
    /// </summary>
    public bool InitializeAutostart()
    {
        LoadIfStale(); // 入口：防覆盖外部写入（ADR-0004）
        if (_state.Settings.AutostartInformed)
        {
            return false;
        }

        if (_state.Settings.Autostart)
        {
            // 只有真写入注册表才算首启完成：写入失败则保持 informed=false，下次启动重试。
            if (!_autostart.Enable())
            {
                return false;
            }
        }
        else
        {
            _autostart.Disable();
        }

        _state.Settings.AutostartInformed = true;
        Save();
        return _state.Settings.Autostart;
    }
}
