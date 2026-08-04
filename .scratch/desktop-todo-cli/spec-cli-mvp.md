# Spec: CLI 子项目 MVP(`DesktopToDoList.Cli`)

> 完整决策依据见 `decisions.md`(14 条决策 + 未来展望 + haiku 审查遗留)。本 spec 是"具体长啥样",`decisions.md` 是"为什么这样定"。

---

## Problem Statement

桌面便签用户已经用 DesktopToDoList(Windows 桌面小组件)管理日常"学习中遇到的、暂时不懂的事"。目前,只有用户本人在 GUI 里能增删改查勾。

用户的实际工作流:在跟各类 AI agent 对话时,常会冒出"这个待会要去查"的想法,希望 agent 帮他直接加进 todo 里。现在 agent 没有任何通道能做到 —— 只能告诉用户"你切到桌面 app 加上",摩擦大、容易忘。

更糟的是:就算加上了 CLI,**GUI 进程和 CLI 进程是独立程序,各自内存里有自己的状态**。Claude 跑 `todo add X` 写完盘,你切到 GUI 看不到 X 是一回事(重启能看到),**更严重的是:你在 GUI 里随便点一下触发保存,GUI 会用自己进程内的旧 state 覆盖 CLI 刚写的新内容,X 永久消失**。数据丢失是 deal-breaker。

---

## Solution

新增一个 `todo.exe` 命令行小工具,与现有桌面小组件**共用同一份 JSON 数据文件**(`%APPDATA%\DesktopToDoList\todolist.json`,见 ADR-0002 原子写):

- **两条命令**:`add` 加一条未解决条目;`list` 看全部未解决条目
- **唯一输出格式 = 缩进 JSON**(agent 解析 + 人眼都能读,见决策 4)
- **统一错误协议**:所有错误(空文本 / 读写出错)走同一 JSON schema 到 stderr + 退出码 0/1/2
- **GUI 侧加防数据丢失保护**(决策 3):启动 reload + Save 前 mtime 检查,详细设计留单独 ADR 一轮

数据真相源 = 磁盘 JSON 文件;GUI 与 CLI 都从 `TodoService`(已有)走,业务规则零分叉。

---

## User Stories

### 主流程(MVP 必做)

1. 作为 agent,我希望通过命令行添加一条未解决条目,这样用户不必切到桌面 app
2. 作为 agent,我希望列出当前所有未解决条目,这样我能确认刚加的内容并核对当前状态
3. 作为 agent,我希望输出是结构化 JSON,这样我能用程序化方式解析结果
4. 作为 agent,我希望退出码语义清晰(0 成功 / 1 参数错 / 2 基础设施错),这样不必解析就能粗筛
5. 作为 agent,我希望 error code 稳定可枚举(`E_ARG_EMPTY` / `E_IO_READ` / `E_IO_WRITE` / `E_UNEXPECTED`),这样我能精确分支
6. 作为 agent,我希望 CLI 是 agent-agnostic 的,不绑死任何特定 agent,这样不同工具/脚本都能用

### GUI 一致性(本期必做,跟 CLI 同步)

7. 作为用户,我希望桌面小组件能显示 agent 刚加的内容,**不必重启 app**
8. 作为用户,我希望桌面小组件**永不**覆盖 agent 刚写的 todo
9. 作为用户,我希望桌面小组件能检测到外部对数据文件的修改
10. 作为用户,我希望我自己在 GUI 里改 + agent 在 CLI 里加可以安全并发,不会丢数据

### 数据安全(本 MVP 范围,多数沿用现有 ADR-0002)

11. 作为用户,我希望我的 todos 在 GUI 和 CLI 同时运行时也安全(原子写 + 冲突检测)
12. 作为用户,我希望中途崩溃也不会损坏数据(已由 ADR-0002 的临时文件 + rename 原子写保障,CLI 必须复用,不能自己造)
13. 作为用户,我希望第一次运行 CLI(数据文件尚未存在)也能正常跑,不报错

### 可运维

14. 作为开发者,我希望 CLI 可以在不 spawn 实际进程的情况下单元测试
15. 作为开发者,我希望 CLI 层只测到 application service 这一层,业务规则不重复测
16. 作为开发者,我希望 CLI 遇到损坏数据时优雅降级(沿用 `JsonStateStore.Load` 的降级承诺,见 ADR-0002)
17. 作为用户,我希望 CLI 的错误消息人能直接读懂,方便我手测时排错

### 留待未来(本期不做,但 MVP 设计要为这些场景预留)

- ~~作为 agent,我希望能把条目标记为已解决~~ —— **永不支持**(决策 16:勾掉是用户本人权利,CLI 不做 resolve)
- ~~作为 agent,我希望删除一条条目~~ —— **已实现**(v0.1 `delete`,仅限 agent 来源 + 未解决,见决策 16/18)
- 作为 agent,我希望编辑一条条目的文本
- 作为 agent,我希望看到归档区(已解决条目)
- 作为 agent,我希望重排条目

---

## Implementation Decisions

### A. 项目形态

- **新项目**:`src/DesktopToDoList.Cli/DesktopToDoList.Cli.csproj`
  - TargetFramework = `net8.0`(同 `Core.Tests`,无 WPF 依赖)
  - `OutputType = Exe`(控制台;不是 `WinExe`,否则启动会闪一下无 console)
  - `Nullable = enable` / `ImplicitUsings = enable` / `LangVersion = latest`(与现有项目一致)
  - ProjectReference → `DesktopToDoList.Core`
  - 解析器 = `System.CommandLine`(微软官方,零非测试依赖);装最新版 stable(目前 2.0.0-beta 系,带 beta 标签是已知;实施时用 `dotnet add package System.CommandLine` 拉,review 时确认版本)
  - 加入 `DesktopToDoList.sln`
- **新测试项目**:`tests/DesktopToDoList.Cli.Tests/DesktopToDoList.Cli.Tests.csproj`(审查补 2c,**定新建**)
  - 跟 `Core.Tests` 同形:`net8.0` / `xunit` / `ProjectReference` 到 Cli + Core
  - 不塞进 `Core.Tests`(避免把 `System.CommandLine` 依赖拖进 Core 测试项目)
  - 跟 `Core.Tests` 一样,无 WPF 依赖,跑测试不依赖 Windows Desktop 运行时
  - **工单 1 一并建好**(含 placeholder test),不留给工单 2 临时补
- **部署**:`publish/todo.exe`(单文件,与 `DesktopToDoList.exe` 并排)
  ```bash
  dotnet publish src/DesktopToDoList.Cli/DesktopToDoList.Cli.csproj \
    -c Release -r win-x64 --self-contained false \
    -p:PublishSingleFile=true -o publish
  ```
  (注:CLI 默认 self-contained false 沿用 GUI 的部署策略,共享 Windows Desktop 运行时)
- **数据文件路径**:同 GUI(由 CLI 入口根据 `%APPDATA%\DesktopToDoList\todolist.json` 解析,不写死 exe 路径)

### B. 复用 Core(决策 4/5/9)

- **CLI 直接 new `JsonStateStore` + `TodoService`**,不复造
  - GUI 一致性 C 要求的所有 mtime / reload 钩子(决策 3)是 `TodoService` 层的扩展,**API 具体形态留单独 ADR 一轮**
- **CLI 层 0 业务逻辑**:仅做参数解析 + 调用 `TodoService` + JSON 序列化 + 退出码映射
- **GUI 一致性 C 的实装位置**:`TodoService`(新增 mtime 跟踪 + reload-if-stale 方法);GUI 启动路径接 `LoadIfStale`、Save 路径接 reload 钩子
- **数据文件路径解析 = Core 共享**(自审补 2):CLI 和 GUI **不能**各拼 `%APPDATA%\DesktopToDoList\todolist.json` 路径;`Core` 暴露 `AppDataPaths.TodoListJsonPath`(或类似 static helper),CLI/GUI 都调它;若当前 GUI 的路径解析不在 Core,工单 1 顺手移到 Core
  - **API 形状建议**(审查补 2a):`namespace DesktopToDoList.Core.Storage; public static class AppDataPaths { public static string TodoListJsonPath { get; } }`;`Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopToDoList", "todolist.json")`(注意 Core 是 `net8.0` 跨平台,`ApplicationData` 在非 Windows 上 fallback 到 `~/.config`,符合预期)

### C. 命令清单(决策 1)

| 命令 | 语法 | 行为 |
|---|---|---|
| `add` | `todo add "<text>"` | 调 `TodoService.AddItem(text)`;成功返 `{"ok":true,"data":<Item>}` + exit 0;空文本返 error + exit 1 |
| `list` | `todo list` | 调 `TodoService.OpenItems`;成功返 `{"ok":true,"data":[<Item>...]}` + exit 0;**通常不失败**(JSON 损坏走 `JsonStateStore` 降级返空数组);IO 读失败(权限/磁盘满/文件锁)触发 `E_IO_READ` + exit 2 |
| `delete` | `todo delete "<id>"` | 兜底删除(决策 16):仅删 **agent 来源 + 未解决** 条目,即发即删不可逆;id 支持唯一前缀匹配(决策 18);成功返被删 `Item` + exit 0;无命中/歧义/非 agent/已解决返 error + exit 1 |

**全局 flag**(自审补 4+5):

| flag | 行为 |
|---|---|
| `--help` / `-h` | 输出**自定义** help 文本(自审补 4):四段——这是给 agent 用的 CLI / 数据文件在哪 / 退出码含义 / 完整命令清单。不用 `System.CommandLine` 默认技术输出 |
| `--version` | 输出 `1.0.0` 格式版本号(用 `System.CommandLine` 的 `VersionOption`,自审补 5) |

**MVP 不做**:`edit` / `reorder` / `list --all` / `list --resolved`;**`resolve` 永不入 CLI**(决策 16,勾掉归用户本人)

### D. JSON 协议(决策 4/5/6/12)

#### 成功 schema

`add`:
```json
{
  "ok": true,
  "data": {
    "id": "12345678-1234-1234-1234-123456789012",
    "text": "查 Rust 生命周期",
    "status": "open",
    "order": -7,
    "resolvedAt": null,
    "source": "agent"
  }
}
```

`list`:
```json
{
  "ok": true,
  "data": [
    {"id": "...", "text": "...", "status": "open", "order": -7, "resolvedAt": null, "source": "manual"},
    {"id": "...", "text": "...", "status": "open", "order": -7, "resolvedAt": null, "source": "agent"},
    ...
  ]
}
```

#### 错误 schema(到 stderr)

```json
{"ok": false, "error": {"code": "E_X", "message": "人类可读说明"}}
```

#### 字段说明

| 字段 | 类型 | 说明 |
|---|---|---|
| `ok` | bool | 顶层唯一必看字段;true → data 有值 / false → error 有值 |
| `data` | Item \| Item[] | 命令的有效 payload;`add` 是单 Item,`list` 是裸数组 |
| `error.code` | string | 稳定枚举,给 agent 程序化分支 |
| `error.message` | string | 人读;可微调措辞,不保证稳定 |
| `id` | string | 完整 GUID 短横线格式;将来 resolve/edit/delete 复用同字符串 |
| `text` | string | 原样透传;`System.Text.Json` 自动处理转义 |
| `status` | enum | `"open"` / `"resolved"`;**MVP 恒 `"open"`**,字段仍返(下轮 resolve 后会变,不返即 schema 漂移) |
| `order` | number | double,`OpenItems` 排序用 |
| `resolvedAt` | string \| null | ISO 8601;**MVP 恒 `null`** |
| `source` | enum | `"manual"` / `"agent"`(决策 17)。来源按入口:CLI 加 = `agent`、GUI 加 = `manual`。agent 凭它判断哪些条目可删;GUI 不显示此字段 |

**不发明**:`--json` / `--format` / `--quiet`(JSON 是唯一输出);不返 `createdAt`(领域模型没这字段)。

### E. 退出码(决策 6)

| 退出码 | 含义 | 本期 error code |
|---|---|---|
| 0 | 成功 | (无 error) |
| 1 | 业务参数错 | `E_ARG_EMPTY`(空/纯空白文本);`E_ID_NOT_FOUND`(delete 无匹配 id);`E_ID_AMBIGUOUS`(delete 前缀命中多条);`E_NOT_OPEN`(delete 目标已解决);`E_SOURCE_MISMATCH`(delete 目标非 agent 来源) |
| 2 | 基础设施错 | `E_IO_READ` / `E_IO_WRITE`(读/写 JSON 失败);`E_UNEXPECTED`(未预期异常) |

**未来 error code 预留位**(尚未实现,届时加,避免破坏 schema):
- `E_NOT_RESOLVED` —— 操作要求的已解决状态不匹配(若下轮加相关命令)
- `E_TEXT_TOO_LONG` —— 长度超限(若下轮加)

### F. CLI 内部架构(决策 13/14)

- **命令类构造函数收 `TodoService`**(DI 形态);不在内部 `new TodoService` / `new JsonStateStore`
- **`Program.cs` 装配顺序**:`JsonStateStore(path) → TodoService(store, autostart) → AddCommand(service) / ListCommand(service) → rootCommand.AddCommand(...)`
  - **实施顺序注意**:`TodoService` 构造签名在 C ADR 落定前**不稳定**(可能新增文件路径 / `IFileSystem` 抽象依赖);`Program.cs` 装配代码最后定,**先 C ADR 再最终定 Program.cs**
- **`System.CommandLine` 默认异常处理必须接管**:命令处理函数不抛异常(预期错误走返回值);不可预期异常由 `UseExceptionHandler(Action<Exception, InvocationContext>)` 拦截(实际 API 名,**不是 `IExceptionHandler` 接口**),转写为统一 JSON 错误格式 + exit 2
- **JSON 序列化复用 Core**(审查补 2b,**定方案**):CLI 不得自己 `new JsonSerializerOptions`;在 `Core` 新建 `public static class CoreJson { public static readonly JsonSerializerOptions Options = ... }`(把 `JsonStateStore` 的 `private static readonly Options` 移过去,`JsonStateStore` 改用 `CoreJson.Options`);CLI 直接 `JsonSerializer.Serialize(obj, CoreJson.Options)`。理由:不破坏 `JsonStateStore` 现有封装,新增的 `CoreJson` 公共类只为 CLI 暴露,**改动最小且对称**
- **`--help` 自定义方案**(审查补 2d):用 `System.CommandLine` 的 `HelpBuilder` 子类化定制(4 段文本:这是什么 / 谁该用 / 数据文件路径 / 退出码表);不要关掉默认 help 再手动 handler,前者兼容性更好
- **Console 编码 = UTF-8**(自审补 1,关键):CLI 启动时 `Console.OutputEncoding = Encoding.UTF8`,否则中文 todo 文本(`text` 字段)输出到 Windows GBK/codepage 终端会乱码;agent 解析不受影响(stdout 是 UTF-8 bytes),但**用户"随时可见"需求挂了**;这条是 user 看到第一行 JSON 时的体验底线

### G. GUI 一致性 C(决策 3,**设计留单独 ADR**)

- **集成点**:
  - `TodoService` 需要 mtime 跟踪能力(留接口或字段,具体 API 留 ADR)
  - GUI 启动路径需要 reload 一次
  - GUI 每次 Save 前需要"磁盘比内存新?先 reload 再 Save"检查
- **GUI 端 ViewModel 必须显式 refresh**(自审补 3):TodoService reload 后,`_state` 是新数据,但 WPF binding 不会自动重查;`MainViewModel` 在 reload 完成后需主动 `RaisePropertyChanged(nameof(OpenItems))` / 重新给 `ItemsControl.ItemsSource` 赋值 / 或调一个 `Refresh()` 方法;不接这条,数据对了用户还是看不到新 todo
- **不采用**:FileSystemWatcher 实时刷新(atomic-rename 下事件触发不稳);IPC(Named Pipe / Mutex,工程量过大)
- **haiku 审查遗留**(在 ADR 那一轮必须拍):
  - mtime 100ms 粒度 + 跨进程 race(NTFS)
  - JSON 损坏时是否给 agent 警告(`warnings` 字段 or 非致命 error code)
  - ID 前缀歧义(**已在 v0.1 delete 拍**,决策 18)

### H. 边界行为(决策 8)

| 场景 | 行为 |
|---|---|
| 数据文件不存在 | `list` 返空数组;`add` 走 `JsonStateStore.Save` 自动建 |
| JSON 损坏 | `JsonStateStore.Load` 降级为空 state → `list` 返空数组(数据完整性警告留 ADR) |
| 空/纯空白 `add` 文本 | Core `AddItem` 返 `null` → CLI 转 error `E_ARG_EMPTY` + exit 1 |
| 多行 / 引号 / 控制字符 / 长文本 | 原样透传,**Core 模型无长度上限**;**但 Windows 命令行总长 ~32K 字符**,超长文本需 agent 走 stdin / 文件,不在 CLI 范围(留作未来) |
| `list` 排序 | `Order` 升序(沿用 `OpenItems` 内部规则) |

---

## Testing Decisions

### 测试接缝(单一最高接缝)

- **唯一接缝 = `TodoService`**(application service 层,已存在;CLI 是它的薄客户端)
- **CLI 命令类构造函数收 `TodoService`**:测试直接注入 `FakeStateStore` 构造的 `TodoService`
- **不引入新接缝**(`ICommandHandler` 之类抽象):增加间接层而无业务价值

### Console 输出捕获策略(审查补 3a,**定方案**)

- **不用** `System.Console.SetOut(...)` 重定向 —— `System.CommandLine` 的 handler 收的是 `InvocationContext`,其 `Console` 属性是 `IConsole` 接口,跟 `System.Console` 不通
- **采用**:**命令类构造函数收 `TextWriter` 参数**(生产环境传 `ctx.Console.Out`,测试传 `StringWriter`);同理 `TextWriter` for stderr
- 签名样例:`AddCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)`,内部 null-coalescing 到 `Console.Out` / `Console.Error`
- 测试:`var sw = new StringWriter(); new AddCommand(service, sw, swErr).Handle(); Assert.Contains("...", sw.ToString())`

### `FakeStateStore` 失败注入语义(审查补 6b,**定方案**)

- **采用"持续失败"模式**:失败 func 注入后**每次**对应调用都抛(直到测试显式重置为 null)
- 跟现有 `FakeAutostartManager.enableSucceeds = false` 模式一致(都是"持续状态")
- 不采用 one-shot("下次调用时抛"这种模糊语义,易出错)
- 重置方式:`store.WriteFailure = null` 显式置回

### 测什么(只测外部行为)

| 层 | 测什么 | 怎么测 |
|---|---|---|
| Core(`TodoService`) | 业务规则(已有 16 个测试,见 `TodoServiceTests.cs`)**本期 CLI 测试不增删 Core 测试**;C 改造在工单 2 单独处理(届时加新测试) | `FakeStateStore` + `FakeAutostartManager` |
| CLI 命令 | 序列化正确 / 退出码映射 / error code 映射 / 边界行为 | 直接调命令类,注入 FakeStateStore-backed service;捕获 `Console.Out` / `Console.Error`;断言 |
| 进程层 e2e | (不做) | spawn `todo.exe` 的 e2e 测试 v0 不上;投入产出比低 |

### `FakeStateStore` 必须支持模拟失败

CLI 测 `E_IO_READ` / `E_IO_WRITE` 需要 store 抛异常。`FakeStateStore` 必须支持**配置式失败**模式:
- 默认 = 正常
- 构造时可选 `Func<Exception>? readFailure` / `Func<Exception>? writeFailure` —— 注入则下次对应调用时抛
- 不引入新接缝(不发明 `IStateStore` 之外的抽象),`FakeStateStore` 内部就够

### 什么是好测试(本项目的标准)

- **只测外部可观察**:stdout 内容、stderr 内容、退出码、`FakeStateStore` 收到的写盘数据
- **不测内部实现**:不验证 `System.CommandLine` 内部状态、不验证调用顺序(只要最终结果对)
- **每个测试一个断言点**:边界行为各开一个测试(空文本 / 损坏数据 / 多行文本 / 失败注入 / IO 失败 / 超长文本 / 异常接管等)
- **不重测 Core 已覆盖的**:CLI 层只测"接到 TodoService 结果后怎么序列化 / 怎么映射退出码 / 怎么走异常接管"

### 已有同类测试(可参考风格)

- `tests/DesktopToDoList.Core.Tests/TodoServiceTests.cs`(业务规则)
- `tests/DesktopToDoList.Core.Tests/JsonStateStoreTests.cs`(存储往返 + 降级)

### GUI C 的测试

- **设计留 ADR 拍板**;测试策略同步:大概率复用 `FakeStateStore`,但 mtime 的 mock 方式(直接用 `FileSystem` 抽象 / 用可控时钟 / 用真文件)需要 ADR 拍

---

## Out of Scope

**明确不做**:

- ❌ `resolve`(**永不入 CLI**,决策 16)/ `edit` / `reorder` 命令(决策 1)
- ❌ `list --open` / `--all` / `--resolved`(MVP 不上)
- ❌ `--json` / `--format` / `--quiet` / `--verbose` flag(JSON 是唯一输出)
- ❌ `todo watch` / 流式更新
- ❌ CLI 进程层 e2e 测试
- ❌ 给 `Item` 加 `CreatedAt` 字段(领域模型改动,不当场拍)
- ❌ FileSystemWatcher 实时刷新(风险大,先走 C 的 mtime 方案)
- ❌ IPC(Named Pipe / Mutex / 共享内存)
- ❌ GUI 业务功能改动(本期只动数据一致性 C)
- ❌ 任何让 CLI 绑死特定 agent(Claude-specific 等)的设计

**留给 C 那一轮 ADR 拍**(不是本期 spec 范围):

- mtime 跟踪在哪一层(TodoService 内部 / 独立 wrapper / 注入接口)
- reload 触发时机(启动 + Save 前 / 还是更细粒度)
- NTFS 100ms mtime 粒度的应对(单次检查 / 多次重试 / 退到文件锁)
- JSON 损坏时给 agent 的信号方式(`warnings` 字段 / 非致命 error code / 静默)
- ID 前缀歧义处理(**已在 v0.1 delete 拍**:决策 18,`E_ID_AMBIGUOUS` 转正)

**留给未来 CLI 轮次**:

- 远期命令的完整 spec(届时单独起 spec)

---

## Further Notes

### spec 状态

- **当前标签**:`待评估`(spec 草案,需用户 review gate 通过)
- **review gate 通过后**:在 `.scratch/desktop-todo-cli/` 下用 `/to-tickets` 拆 2 张工单,每张贴 `可自动处理` 标签
- 详细决策依据(为什么这样定):见 `decisions.md`
- haiku 审查 8 条问题中 4 条已在决策 12/13/14 补;3 条留 C ADR;1 条重复

### 与项目既有约定的一致性

- 沿用 `DesktopToDoList.Core`(`TodoService` + `JsonStateStore`)的"测试接缝"约定
- 沿用 ADR-0002 的"单文件 + 原子写"约束(CLI 不得自己造写盘逻辑)
- 沿用 `TodoService.AddItem` 的"空/纯空白拒绝"约束(CLI 不绕过)
- 沿用 `Item` 字段模型(id GUID / text / status / order / resolvedAt;v0.1 加 `Source` 来源字段,见决策 17),**不发明其他新字段**
- 沿用项目"中文回复,代码/路径/命令保持英文"
- 沿用 `CONTEXT.md` 术语:条目 / 未解决 / 已解决 / 归档区 / 排序 / 设置 / 桌面小组件 / 开机自启 等

### 工作区约束(构建时必知)

- `dotnet` 不在 PATH,走全路径 `C:\Program Files\dotnet\dotnet.exe`
- Bash 里 `publish` 须用 `-p:` 而非 `/p:`
- `dotnet build` 后跑 `dotnet build-server shutdown` 释放 bin/obj 锁
- 含中文的 `.ps1` 脚本必须 UTF-8 BOM
- 测试项目为 `net8.0`,跑测试不依赖 Windows Desktop 运行时

### 实施工单拆分(由 `/to-tickets` 拍板)

按 decisions.md 决策 10 的 3 单拆(本 spec 之前版本写 2 单,粒度过大已纠正;每单独立 `/clear` 上下文 + `/implement` + `/code-review`):

| # | 标题 | 大致边界 | 依赖 |
|---|---|---|---|
| 1 | **CLI infra + commands 解析** | 建 `src/DesktopToDoList.Cli/` csproj(加入 sln);建 `tests/DesktopToDoList.Cli.Tests/`;装 `System.CommandLine`;root command 骨架;**最小 `Program.cs` 装配链**(可工作即可,**故意写得简单**,因为工单 3 还会改 TodoService 构造签名 → `Program.cs` 也要改);统一 stdout/stderr/exit code 处理(决策 4/6);FakeStateStore 加失败注入钩子(haiku 审查 #7,持续失败模式见审查补 6b);Core 加 `AppDataPaths`(审查补 2a) + `CoreJson`(审查补 2b) | 无 |
| 2 | **`add` + `list` 实现** | 走 `TodoService`;JSON 序列化(决策 4/5/12,复用 Core 的 `JsonSerializerOptions`,haiku 审查 #8);CLI 层单元测试(决策 9 + 失败注入 / 异常接管 / 边界行为);异常处理 `UseExceptionHandler(...)` 接管(决策 14,haiku 审查 #6) | 依赖工单 1 |
| 3 | **GUI 一致性 C(实现)** | **前置**:开单独一轮 grilling 拍 mtime/reload 设计 → 落 ADR-0004;**实现**:按 ADR 在 `TodoService` 加 mtime 跟踪 + reload-if-stale;GUI 启动路径接;GUI Save 路径接(决策 3);TodoService 新签名稳定后,**回头**最终定工单 1 的 `Program.cs`(haiku 审查 #9) | 依赖 ADR-0004 + 工单 1/2 |

**不在工单**:C 设计的 ADR 那一轮是 spec 通过后的独立活动,不算工单;落 ADR 后才开工单 3。

每张工单 `/clear` 独占上下文(项目 CLAUDE.md 硬规定),`/implement`(内部走 `/tdd`)完成,`/code-review` 两轴 review。
