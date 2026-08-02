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

- [ ] **ADR-0004 落地**:`docs/adr/0004-cli-gui-reload-on-external-change.md`,含:
  - mtime 跟踪在哪一层(TodoService 内部 / 独立 wrapper / 注入接口)
  - reload 触发时机(启动 + Save 前 / 更细粒度)
  - NTFS 100ms mtime 粒度的应对(单次检查 / 多次重试 / 退到文件锁)
  - JSON 损坏时给 agent 的信号方式(`warnings` 字段 / 非致命 error code / 静默)
  - ID 前缀歧义处理(v0.1 resolve 时拍,error code 已在决策 6 预留)
- [ ] `TodoService` 加 mtime 跟踪 + `LoadIfStale()` 方法(API 由 ADR 拍)
- [ ] `TodoService.Save()` 前 mtime 检查:若磁盘比内存新,先 reload 再 save
- [ ] GUI 启动路径(`App.xaml.cs` 或 `MainViewModel` 构造)接 `LoadIfStale`
- [ ] GUI Save 路径接 mtime check(透明,业务代码无感)
- [ ] `MainViewModel` 在 reload 完成后显式 refresh(`RaisePropertyChanged(nameof(OpenItems))` / 重新给 `ItemsControl.ItemsSource` 赋值 / 或 `Refresh()` 方法)
- [ ] **TodoService 构造签名变化后,回头最终定 T1 的 `Program.cs` 装配链**(T1 故意留小,这里收尾)
- [ ] 测试覆盖:
  - TodoService mtime 跟踪 / `LoadIfStale` 触发 / `Save` 前 check
  - MainViewModel refresh 触发 PropertyChanged
  - 边界:首次启动无 mtime / reload 后 mtime 不变 / 并发场景(用可控时钟或真文件 mtime manipulation)
- [ ] **手动验证**(必须手测,不可省):
  - GUI 开 + 终端跑 `todo add "X"` → 切回 GUI,**不重启**就能看到 X
  - GUI 开 + 终端跑 `todo add "Y"` → 在 GUI 里操作(编辑/拖动/勾选)→ Y 不丢
  - GUI 开 + 终端跑多次 `todo add` → GUI 列表正确反映全部
- [ ] `dotnet build` 干净,`dotnet test` 全绿
- [ ] `/code-review` 两轴通过(Standards + Spec)
