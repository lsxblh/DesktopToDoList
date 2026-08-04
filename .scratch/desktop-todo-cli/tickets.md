# Tickets: CLI 子项目 MVP

CLI 让各类 agent 帮用户管理 todo(增删改查勾);MVP 仅 `add` + `list`,GUI 侧加防数据丢失保护。完整 spec 见 `spec-cli-mvp.md`,决策依据见 `decisions.md`。

**Work the frontier**: any ticket whose blockers are done. 本次是线性链,top to bottom。

**前置活动(不是 ticket,是设计轮)**:**ADR-0004** —— mtime + reload-if-stale 的具体设计;在 T3 开始前必须先做(单独一轮 grilling,产出 `docs/adr/0004-cli-gui-mtime-reload.md`)。T3 阻塞条件里明示。

---

## T1 — CLI infra + commands 解析

**What to build**:CLI 项目脚手架 + 解析骨架 + `--help` / `--version` + Core 共享资源(路径解析 + JSON 选项) + 测试项目。`add` / `list` 命令类建好但抛 not-implemented(T2 才接业务)。T1 的 `Program.cs` 故意写得最小,因为 T3 会改 `TodoService` 构造签名。

**Blocked by**:None — can start immediately.

### Acceptance criteria

- [ ] `src/DesktopToDoList.Cli/DesktopToDoList.Cli.csproj` 创建,`net8.0` / `OutputType=Exe` / `Nullable=enable` / `ImplicitUsings=enable` / `LangVersion=latest` / 引用 Core / 加进 sln
- [ ] `tests/DesktopToDoList.Cli.Tests/DesktopToDoList.Cli.Tests.csproj` 创建,`net8.0` / `xunit` / 引用 Cli + Core / 加进 sln
- [ ] `Core.Storage.AppDataPaths.TodoListJsonPath` 暴露 `public static string`,Windows 走 `%APPDATA%\DesktopToDoList\todolist.json`,非 Windows 走 `~/.config/DesktopToDoList/todolist.json`(或类似)
- [ ] `Core.CoreJson.Options` 暴露 `public static readonly JsonSerializerOptions`,从 `JsonStateStore` 的 `private static` 迁过去,`JsonStateStore` 改用 `CoreJson.Options`
- [ ] `FakeStateStore.ReadFailure` / `FakeStateStore.WriteFailure` 注入式持续失败属性(类型 `Func<Exception>?`);`null` = 正常;非 null = 每次对应调用都抛;显式置回 `null` 恢复
- [ ] `Program.cs` 装配链:`new JsonStateStore(AppDataPaths.TodoListJsonPath) → new TodoService(store, autostart) → AddCommand / ListCommand → RootCommand`(故意最小,接受 T3 改 TodoService 签名时回头改)
- [ ] RootCommand 接 `add` / `list` / `--help` / `--version`
- [ ] `todo --help` 输出 4 段自定义 help(用 `HelpBuilder` 子类化):这工具是什么 / 谁该用 / 数据文件路径 / 退出码表
- [ ] `todo --version` 输出版本号(用 `System.CommandLine` 的 `VersionOption`)
- [ ] `todo add` / `todo list` 抛 not-implemented,exit 非零(命令类骨架在,业务在 T2)
- [ ] `Program.cs` 启动时 `Console.OutputEncoding = Encoding.UTF8`(中文 todo 终端不乱码)
- [ ] 占位测试 1-2 个通过,`dotnet build` 干净,`dotnet test` 全绿(Core 已有的 16 个 + 本期新加的)
- [ ] `/code-review` 两轴通过(Standards + Spec)

---

## T2 — `add` + `list` 实现

**What to build**:两个命令的真业务实现 + 异常处理接管(`UseExceptionHandler`)+ 失败注入测试覆盖。CLI 第一次达到"agent 能用"的端到端状态。

**Blocked by**:T1

### Acceptance criteria

- [ ] `AddCommand.Handle(string text)`:
  - 调 `TodoService.AddItem(text)`
  - 成功 → stdout 缩进 JSON `{"ok":true,"data":<完整 Item>}`,exit 0
  - Core 返 `null`(空/纯空白文本)→ stderr `{"ok":false,"error":{"code":"E_ARG_EMPTY","message":"..."}}`,exit 1
- [ ] `ListCommand.Handle()`:
  - 调 `TodoService.OpenItems`
  - 成功 → stdout 缩进 JSON `{"ok":true,"data":[<Item>...]}`,exit 0
  - **不抛业务错**(JSON 损坏走 `JsonStateStore` 降级返空数组;IO 失败才报错)
- [ ] `RootCommand` 接 `UseExceptionHandler(Action<Exception, InvocationContext>)`:不可预期异常 → stderr `{"ok":false,"error":{"code":"E_UNEXPECTED","message":"..."}}`,exit 2
- [ ] IO 失败映射:`FakeStateStore.WriteFailure` 触发 → stderr `{"code":"E_IO_WRITE",...}`,exit 2;`ReadFailure` 触发 → stderr `{"code":"E_IO_READ",...}`,exit 2
- [ ] JSON 序列化**复用** `Core.CoreJson.Options`(不自己 `new JsonSerializerOptions`)
- [ ] 命令类构造函数:`AddCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)`,内部 null-coalescing 到 `Console.Out` / `Console.Error`;ListCommand 同形
- [ ] 边界行为测试覆盖(每个一个测试):
  - `add` 成功 / `add` 空 / `add` 纯空白 / `add` 多行文本 / `add` 引号 / `add` 控制字符 / `add` 长文本(到 32K) / `add` write 失败
  - `list` 成功(多 item) / `list` 空(无数据文件) / `list` 损坏 JSON / `list` read 失败
  - 异常接管:故意 throw → 期望 E_UNEXPECTED exit 2
- [ ] 验证 UI 在终端跑不乱码(中文 todo 在 UTF-8 终端显示正确)
- [ ] 验证 `publish/todo.exe` 单文件可生成(可手测,可 CI 跑)
- [ ] `dotnet build` 干净,`dotnet test` 全绿(原有 16 + 本期新增 ≥15 = ≥31 个)
- [ ] `/code-review` 两轴通过(Standards + Spec)

---

## T3 — GUI 一致性 C(实现)

**What to build**:GUI 自动检测外部对数据文件的改动并 reload,避免覆盖 CLI 刚写的内容;不引入新接缝,沿用 mtime 方案。具体设计由 ADR-0004 拍,本 ticket 按 ADR 实现。

**Blocked by**:T1 + T2 + **ADR-0004**(独立的设计轮,产出 `docs/adr/0004-cli-gui-mtime-reload.md`;在 T3 开工前必须先完成)

### Acceptance criteria

- [x] **ADR-0004 落地**:`docs/adr/0004-cli-gui-mtime-reload.md`,含:
  - mtime 跟踪在哪一层(TodoService 内部 / 独立 wrapper / 注入接口)
  - reload 触发时机(启动 + Save 前 / 更细粒度)
  - NTFS 100ms mtime 粒度的应对(单次检查 / 多次重试 / 退到文件锁)
  - JSON 损坏时给 agent 的信号方式(`warnings` 字段 / 非致命 error code / 静默)
  - ID 前缀歧义处理(v0.1 resolve 时拍,error code 已在决策 6 预留)
- [x] `TodoService` 加 mtime 跟踪 + `LoadIfStale()` 方法(API 由 ADR 拍)
- [x] `TodoService.Save()` 前 mtime 检查:若磁盘比内存新,先 reload 再 save —— 实现按 ADR §4 落地为「每个 mutation 入口调 LoadIfStale」(ADR 明确否决 Save() 内部 reload,否则已做的 in-memory 修改会丢)
- [x] GUI 启动路径(`App.xaml.cs` + `MainViewModel` 构造)接 `LoadIfStale`
- [x] GUI Save 路径接 mtime check(透明,业务代码无感)——mutation 入口检查,Save 本身不改
- [x] `MainViewModel` 在 reload 完成后显式 refresh(`Refresh()` 重建 ObservableCollection;构造时 LoadIfStale 后必调)
- [x] **TodoService 构造签名变化后,回头最终定 T1 的 `Program.cs` 装配链**(传 `AppDataPaths.TodoListJsonPath` 作第三参数)
- [x] 测试覆盖:
  - [x] TodoService mtime 跟踪 / `LoadIfStale` 触发 / mutation 入口 check(`TodoServiceMtimeTests.cs`,9 个)
  - [x] MainViewModel refresh 触发 PropertyChanged —— **取舍**:MainViewModel 是 WPF 绑定层,现有测试项目(net8.0 无 WPF 依赖)引用不到,遵循项目「UI 与桌面副作用不写自动化测试」约定;reload 后数据可见性由 TodoService 层测试断言(OpenItems 反映外部改动),reload→refresh 组合靠手测
  - [x] 边界:首次启动无 mtime / reload 后 mtime 不变 / 并发场景(用真文件 mtime manipulation 模拟外部写入)——完整 race window 属 ADR §5 已知局限,MVP 不处理
- [x] **手动验证**(必须手测,不可省):
  - [x] CLI 端已验证(publish/todo.exe 真跑 add/list,中文 UTF-8 正常,数据文件正确写入,验证后已恢复用户真实数据)
  - [x] GUI 端手测(用户执行,记录见「T3 验收记录」):操作后 Y 出现且原条目不丢;X 曾被**旧版 GUI 覆盖丢失**(正是 T3 要修的问题,旧版无防护)——由此引出「窗口激活 reload」增强(见 ADR-0004 §4 / 验收记录)
- [x] `dotnet build` 干净,`dotnet test` 全绿(Core.Tests 80 + Cli.Tests 18)
- [x] `/code-review` 两轴通过(Standards + Spec;补 ADR 方法表 `UndoDelete`,见下方「T3 验收记录」)

### T3 手测清单(用户执行)

1. 确保 `publish/todo.exe` 与 `publish/DesktopToDoList.exe` 都是最新(T3 后每次改 GUI/CLI 需重新 publish)。桌面「待办便签」快捷方式指向最新 GUI。
2. GUI 开 + 终端跑 `todo add "X"` → **切回 GUI 即看到**(窗口激活时 reload,不重启)
3. GUI 开 + `todo add "Y"` → 在 GUI 里编辑/拖动/勾选任一 → Y 不丢(mutation 入口 reload 防覆盖)
4. GUI 开 + 连续多次 `todo add` → GUI 列表正确反映全部

### T3 验收记录

- code-review 两轴通过,无实现错误。Standards 轴唯一跟进:ADR-0004 方法表原漏 `UndoDelete`,代码已补(撤销同样 Save 整份 state,不 reload 会覆盖 CLI 写入),ADR 文档已回溯补齐。
- 手工核对 `File.GetLastWriteTimeUtc` 对不存在路径不抛异常(返默认值),且 `LoadIfStale` 有 `File.Exists` 守卫,TOCTOU 竞态安全。
- **手测经过**(2026-08-04):GUI 开 + CLI `add "Y"` → 用户在 GUI 操作后 Y 出现、原条目不丢(防覆盖生效)。另确认「切回 GUI 不做操作不刷新」——触发时机原仅 mutation 入口,与 user story 7 不符;已加 **窗口激活 reload 增强**(`MainWindow.Activated` → `MainViewModel.RefreshIfStale()`,纯 mtime 检查、不实时监听),ADR-0004 §4 已记录。
- **手测二轮**(2026-08-04,激活增强后):点挂件窗口才刷,「回到桌面不点击」不刷——沉底窗只有点击才激活,`Activated` 兜不住。遂加 **2s 定时轮询兜底**(`DispatcherTimer` 每 2s 调 `LoadIfStale`,mtime 未变零开销短路,变了才 reload+刷新),ADR-0004 §4 已记录。手测通过:不点击挂件,切到桌面 ≤2s 内 CLI `add "W"` 自动出现。性能:每 2s 一次 <0.1ms 文件元数据查询(非读文件),CPU 占用 <0.005%,无内存增长,拖拽/编辑流畅度不受影响。

---

## T4 — `delete` 兜底删除(agent 来源受限)

**What to build**:新增 `todo delete "<id>"`。产品原则(决策 16):AI 只能加/看,**勾掉是用户本人权利**(CLI 不做 resolve,spec 原 planned 的 resolve 砍掉);删除是「写错了要重写」的被迫让步,仅限 **agent 来源 + 未解决** 条目,即发即删、无 y/N 确认。来源按入口分(CLI=agent / GUI=manual),GUI 不显示来源字段。Item 加 `Source`(决策 17);id 唯一前缀匹配(决策 18)。

**Blocked by**:T1 + T2(协议与命令骨架就位)

### Acceptance criteria

- [ ] `Item` 加 `Source` 属性(`ItemSource { Manual, Agent }`,默认 Manual,旧文件反序列化回 Manual);`AddItem(string text, ItemSource source = Manual)` 可选参——CLI 显式传 Agent,GUI 与现有测试零改动
- [ ] `ItemDto` 输出加 `"source": "manual" | "agent"`(lowercase,与 status 同法)
- [ ] `todo delete "<id>"`:
  - 调 `TodoService.DeleteItem(id)`(Core 已有,硬删即发即删)
  - 成功 → stdout 缩进 JSON `{"ok":true,"data":<被删 Item>}`,exit 0
  - 空/空白 id → `E_ARG_EMPTY`;无命中 → `E_ID_NOT_FOUND`;前缀命中多条 → `E_ID_AMBIGUOUS`;目标已解决 → `E_NOT_OPEN`;目标非 agent 来源 → `E_SOURCE_MISMATCH`;均 exit 1
  - id 唯一前缀匹配(完整 GUID 精确优先,OrdinalIgnoreCase;匹配范围 = OpenItems + ResolvedItems 全列表),`IdResolver` internal 纯函数
  - 校验顺序:**先 `E_NOT_OPEN` 再 `E_SOURCE_MISMATCH`**(已解决无条件拒绝)
- [ ] `Program.cs` 注册 delete;`TodoHelpBuilder` 退出码表补 5 个业务错码 + 权限边界说明(agent 只能 add/list/delete 自己的未解决条目;勾掉归用户)
- [ ] 测试覆盖(Core 4 + Cli 17 = 总 120):
  - Core:`AddItem_DefaultSource_IsManual` / `AddItem_AgentSource_SetsAgent`;`JsonStateStore` source 往返 + 旧 JSON 缺字段回退 Manual
  - Cli:`Add_Success_OutputsSourceAgent`;`IdResolverTests`(精确/唯一前缀/大小写/歧义/无命中/空);`DeleteCommandTests`(成功完整 GUID / 成功唯一前缀 / 空 id / 未知 id / 歧义 / 已解决 / 非 agent / 读失败 / 写失败,拒绝路径断言 SaveCount 不变)
- [ ] `dotnet build` 干净,`dotnet test` 全绿(Core 85 + Cli 35)
- [ ] `/code-review` 两轴通过(Standards + Spec)
- [ ] 手测(GUI 开 + 终端):`todo add "X"` → GUI ≤2s 出现、数据文件该条 `"Source": "Agent"`;`todo delete <前缀>` 删成功、GUI ≤2s 消失;删 manual 条目 → `E_SOURCE_MISMATCH`;勾掉后再删 → `E_NOT_OPEN`;乱 id → `E_ID_NOT_FOUND`;过短前缀 → `E_ID_AMBIGUOUS`;GUI 垃圾桶删 agent 条目不受限、GUI 看不到来源字段
