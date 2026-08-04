# 跨进程数据一致性：mtime 跟踪 + 写前 reload

**背景**：DesktopToDoList GUI（WPF 进程）和 CLI（`todo.exe` 控制台进程）共用同一份
JSON 数据文件。GUI 进程持有 in-memory `_state`，CLI 写盘后 GUI 浑然不知；更严重的是，
GUI 任何 Save 会用 in-memory 旧 `_state` 覆盖 CLI 刚写的新内容，造成数据永久丢失
（见 `gui-cli-shared-state-data-loss.md` memory 记录）。

**决定**：在 `TodoService` 层加入**mtime 跟踪 + LoadIfStale 机制**，不做 IPC、不用
FileSystemWatcher、不引入新抽象接口。

---

## 详细方案

### 1. mtime 跟踪位置

`TodoService` 内部新增两个字段 + 一个方法：

```csharp
private readonly string? _dataFilePath;  // null → 不做 mtime 检查（测试传 null）
private DateTime? _lastKnownMtime;      // 最近一次加载时记录的文件修改时间（UTC）
```

`_dataFilePath` 是可选构造参数 —— 测试用 `FakeStateStore` 时不传 path（null），
mtime 检查自动跳过，不影响现有测试。

### 2. `Load()` 改记录 mtime

```csharp
public void Load()
{
    _state = _store.Load();
    RefreshMtime();
}

private void RefreshMtime()
{
    if (_dataFilePath is not null && File.Exists(_dataFilePath))
        _lastKnownMtime = File.GetLastWriteTimeUtc(_dataFilePath);
}
```

### 3. `LoadIfStale()` 方法

```csharp
/// <summary>若磁盘文件比内存新则 reload 并返回 true；否则返回 false。</summary>
public bool LoadIfStale()
{
    if (_dataFilePath is null) return false;
    if (!File.Exists(_dataFilePath)) return false;
    
    var current = File.GetLastWriteTimeUtc(_dataFilePath);
    if (_lastKnownMtime.HasValue && current <= _lastKnownMtime.Value)
        return false;
    
    _state = _store.Load();
    _lastKnownMtime = current;
    return true;
}
```

**注意**：`File.GetLastWriteTimeUtc` 读的是 NTFS 文件系统元数据，不做重试。
单次检查足够 —— 理由见下节。

### 4. Reload 触发时机

每个 **mutation 方法入口**调 `LoadIfStale()`（不是在 `Save()` 内部 —— 否则已做的
in-memory 修改会在 Save 时 reload 丢失）。

**T3 手测后扩展**：GUI 侧额外在**窗口激活**（用户切回挂件，`MainWindow.Activated`）时
调一次 `LoadIfStale()`，命中则 `MainViewModel.RefreshIfStale()` 重建集合。动机：仅
mutation 入口触发时，用户「切回 GUI 看 agent 刚加的内容」而不做任何操作，列表不刷新，
须重启或操作一次才看到——与 user story 7（不重启显示 agent 内容）不符。

**再扩展（手测点破）**：挂件沉底（HWND_BOTTOM，ADR-0001）后**只有点击它才激活**，
`Activated` 兜不住「回到桌面看不点击」的场景，用户仍须点一下窗口才看到。故再加
**2s 定时轮询兜底**（`DispatcherTimer` 每 2s 调 `LoadIfStale()`，mtime 未变零开销短路，
变了才 reload+刷新），让 CLI 新内容即使不点击也最多延迟一个周期出现。轮询用
`DispatcherPriority.Background`——只在 UI 空闲时跑，拖拽/就地编辑/渲染时不与交互争抢
线程（handler 本身 <0.1ms，Normal 也不实质抢占，Background 是语义明确的惯例）。

两者都仍是**纯 mtime 检查**（一次 `File.GetLastWriteTimeUtc`，轻量、低频），**不引入
FileSystemWatcher**（atomic-rename 事件不稳，见「不做的方案」表）。定时轮询与
FileSystemWatcher 的区别：轮询是自己定时读 mtime，可靠且可控；Watcher 依赖内核文件
系统事件，在 temp+rename 原子写下触发不稳。

影响方法列表：

| 方法 | 入口调 LoadIfStale |
|---|---|
| `AddItem(string text)` | 参数校验后，实际添加前 |
| `ResolveItem(Guid id)` | 方法入口 |
| `RestoreItem(Guid id)` | 方法入口 |
| `EditItem(Guid id, string text)` | 参数校验后，实际编辑前 |
| `DeleteItem(Guid id)` | 方法入口 |
| `MoveItem(Guid id, int newIndex)` | 方法入口 |
| `SavePosition(double x, double y)` | 方法入口 |
| `SetAutostart(bool enabled)` | 方法入口 |
| `InitializeAutostart()` | 方法入口 |
| `PruneArchive()` | 方法入口 |
| `UndoDelete(Item item)` | 方法入口（**T3 实现时补**：原表遗漏。撤销同样 Save 整份 state，若磁盘已被 CLI 更新而这里不 reload，撤销会把 CLI 内容覆盖；与 `DeleteItem` 同属即删即落盘类，按「每个 mutation 入口」原则应纳入） |

**Read-only 属性不调**（`OpenItems`、`ResolvedItems`、`WindowX` 等 —— 它们只是
查询，不会触发 Save，不存在覆盖风险）。

CLI 的 `AddCommand.Handle()` / `ListCommand.Handle()` 仍调 `_service.Load()`（不是
`LoadIfStale()`）—— CLI 的 TodoService 每次启动时 `_state` 为空，需要无条件加载。
`LoadIfStale()` 是 GUI 侧的增量检查，不替代 CLI 的 `Load()`。

### 5. NTFS 100ms mtime 粒度应对

**方案**：单次 `File.GetLastWriteTimeUtc` 检查，不做重试。

**理由**：
- 原子写（temp + rename）的 rename 是接近瞬间的，mtime 能可靠反映最后一次写入
- GUI 和 CLI 是**不同进程**，操作间隔远超 100ms
- 即使极端情况（< 100ms 内两次 CLI 写入 → 第二次 mtime 可能不变），下一次 GUI
  mutation 时 mtime 又会更新，最多延迟一次 reload

**已知局限**：

有两个理论竞争窗口，MVP 记录但不处理：

1. **连续快速写入同文件**：NTFS FAT 时间戳精度 100ms，若两个独立 `todo.exe`
   进程在 < 100ms 内写入，第二次写入的 mtime 可能与第一次相同。这可能导致 GUI
   第二次 LoadIfStale 漏检。实况概率极低（CLI 进程启动 + JSON 序列化 + 原子写
   > 100ms），MVP 接受。

2. **GUI mutation 与 CLI 写入同时**：`LoadIfStale()` 检查通过后、`Save()` 完成前，
   CLI 写入的窗口未被覆盖。该窗口长度 = 纯内存操作时间（毫秒级），用户同步触发
   GUI 操作与 CLI 命令的概率极低。未来可加写后二次 mtime 校验（本轮不做）。

### 6. JSON 损坏信号

沿用 `JsonStateStore.Load()` 的静默降级 —— JSON 损坏时返回空 state，不做数据
完整性恢复。**不在 MVP 加 `warnings` 字段**（简化协议，降低测试负担）。

损坏场景下 GUI reload 后列表为空，CLI list 也为空 —— 数据已丢失。这与 ADR-0002
的损坏风险一致，属已知可接受风险。

### 7. ID 前缀歧义

推迟到 v0.1（`resolve` / `delete` / `edit` 命令）时做决策。error code `E_ID_NOT_FOUND`
和 `E_ID_AMBIGUOUS` 已在 spec error code 表预留。

---

## 测试策略

mtime 依赖文件系统，因此测试需要使用**真实临时文件**（不能只用 `FakeStateStore`）：

1. 用 `Path.GetTempFileName()` 或 `Path.Combine(Path.GetTempPath(), ...)` 创建临时目录
2. 写入初始有效 JSON
3. 构造 `JsonStateStore(path) + TodoService(store, autostart, path)`
4. 调用 `service.Load()` → mtime 被记录
5. 修改文件（重新写 JSON + `File.SetLastWriteTimeUtc` 改时间戳，或等自然 mtime 更新）
6. 调 `LoadIfStale()` → 应检测到变化

测试列表：

| 测试 | 验证点 |
|---|---|
| `LoadIfStale_NoDataPath_ReturnsFalse` | dataFilePath = null 时永不 reload |
| `Load_SetsMtime` | Load 后 mtime 被记录 |
| `LoadIfStale_NoFileChange_ReturnsFalse` | mtime 未变时不 reload |
| `LoadIfStale_FileChanged_ReloadsState` | 文件变化后 reload 且返回 true |
| `LoadIfStale_FileDoesNotExist_ReturnsFalse` | 文件被删时不抛异常、返回 false |
| `MutationMethod_DetectsExternalChange` | AddItem 入口检测外部改动 |

---

## 分支：CLI 命令 `Handle` 仍调 `Load()` 而非 `LoadIfStale()`

CLI 命令的 `Handle` 方法（如 `AddCommand.Handle`）目前调 `_service.Load()` 从磁盘
无条件加载。这是**正确的**——CLI 每次启动 TodoService 时 `_state` 为
`new AppState()`（空），必须无条件加载才有之前的数据。`LoadIfStale()` 的语义是
"内存已有数据，仅当磁盘更新时才 reload"，不适合 CLI 的空初始状态。

保持不变，不做修改。

---

## T1 终版装配链

`TodoService` 构造签名变化后，`Program.cs` 的装配链同步更新：

```csharp
var store = new JsonStateStore(AppDataPaths.TodoListJsonPath);
var autostart = new NullAutostartManager();
var service = new TodoService(store, autostart, AppDataPaths.TodoListJsonPath);
```

`App.xaml.cs` 装配链同步更新：

```csharp
var store = new JsonStateStore(AppDataPaths.TodoListJsonPath);
var service = new TodoService(store, new RegistryAutostartManager(), AppDataPaths.TodoListJsonPath);
```

`MainViewModel` 构造后调一次 `_service.LoadIfStale()`（冗余但确保首帧最新）：

```csharp
public MainViewModel(TodoService service)
{
    _service = service;
    OpenItems = new ObservableCollection<Item>();
    ResolvedItems = new ObservableCollection<Item>();
    _service.LoadIfStale();
    Refresh();
}
```

---

## 不做的方案（经 ADR 轮否决）

| 方案 | 否决理由 |
|---|---|
| **FileSystemWatcher** | atomic rename 下事件触发不稳，v0 不做 |
| **IPC（Named Pipe / Mutex）** | 工程量过大，对 MVP 性价比低 |
| **IFileMetadataProvider 接口** | 额外抽象层，对 mtime 检查场景过度设计 |
| **Save() 内调 LoadIfStale** | 会导致已做的 in-memory 修改在 Save 时 reload 丢失 |
| **每次属性读调 LoadIfStale** | 不触发 Save 的操作没有覆盖风险，浪费性能 |

---

## 决策记录

| 决策 | 选项 | 结论 |
|---|---|---|
| mtime 跟踪层 | TodoService 内部 / 独立 wrapper / 注入接口 | **TodoService 内部** |
| Reload 触发时机 | 启动 + Save 前 / 更细粒度 | **每个 mutation 入口** |
| NTFS 100ms 应对 | 单次 / 多次重试 / 文件锁 | **单次检查** |
| JSON 损坏信号 | warnings 字段 / error code / 静默 | **静默降级** |
| ID 前缀歧义 | 本期处理 / 推迟 | **推迟到 v0.1** |

---

## 参考

- `gui-cli-shared-state-data-loss.md`（memory：跨进程数据丢失风险分析）
- `decisions.md` 决策 3（GUI 一致性策略）
- `spec-cli-mvp.md` §G（GUI 一致性 C 设计留 ADR）
- `0002-single-json-atomic-write.md`（原子写保证，mtime 可靠性基础）