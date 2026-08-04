# CLI 工单决策记录(完整版)

> 完整决策集。原始 plan 见 `handoff-2026-08-02.md`,用户背景 = CLI 主用户是 Claude(agent),真人用 GUI 桌面。
> 一切 JSON 协议与 schema 决策都从"CLI 是给 agent 用"这条第一性原理推出。

---

## 决策 1:MVP scope(初版,handoff §3.1)

**拍板**:**只做 `add` + `list`**(原计划 6 命令的子集)

**理由**:
- 小步走、单子小、review 轻
- `add` + `list` 足以让 Claude 在聊天中"加待办 + 查看清单"形成最小闭环
- 先把 CLI 跟 GUI 行为对照表立起来(数据一致性是后续 4 命令的前提)

**不在 MVP 内的命令**(留作下轮):
- `resolve <id前缀>`
- `delete <id前缀>`
- `edit <id前缀>`
- `list --open` / `--all` / `--resolved`(只有裸 `list`)

## 决策 2:delete 命令语义(已在 v0.1 落地,权限细节由决策 16 修订)

**拍板**:**硬删,不可逆**。help 文本明示"不可逆"。

**理由**:
- CLI 没有 GUI 撤销条,软删+内存引用对 CLI 无意义
- 跟日常 unix CLI 习惯一致(`rm` 类)

**v0.1 修订**(用户拍板,见决策 16):**取消 `y/N` 二次确认**,改为「即发即删」——来源校验(只能删 agent 加的未解决条目)是第一道且唯一的防线。

**触发条件**:`delete` 命令被加入时按决策 16 的完整语义执行。

## 决策 3:GUI ↔ CLI 数据一致性策略(本期关键,已升级)

**拍板**:**本期 MVP 必须包含 GUI 一致性改造(C 部分)**,不单独立项延期。

**理由**:
- 不做 C:Claude 加 todo 后,GUI 进程内 in-memory `_state` 仍为旧值
  - 仅 stale(用户重启 GUI 才看到):不致命
  - **数据丢失**(用户在 GUI 内任何触发 Save 的操作都会用 in-memory 旧 state **覆盖** CLI 写盘的新内容):**致命**
- "agent 高频 add" + "真人用 GUI 日常" 的组合下,数据丢失是必然事件
- C 的具体设计(mtime 跟踪、reload 触发、并发 Save race)**单独一轮 grilling 起 ADR**,不在本文件仓促拍

**实施边界**(本期 spec 阶段必须留出接缝,但实现推迟到 ADR 拍板后):
- `TodoService` 加载/保存路径需要 mtime 跟踪能力(留接口或字段,设计待定)
- GUI 启动路径需要 reload 一次(防止 GUI 启动后看不到之前 CLI 写的内容)
- GUI 每次 Save 前需要"磁盘比内存新?先 reload 再 Save"的检查(防覆盖)

**不在本期 MVP 内的 GUI 方案**:
- FileSystemWatcher 实时刷新:atomic-rename 场景有坑(rename 触发多次事件),v0 不做
- IPC(Named Pipe / Mutex / 共享内存):工程量太大,v0 不做

## 决策 4:CLI 输出协议(核心)

**拍板**:
- **唯一输出格式 = 缩进 JSON 到 stdout**(`System.Text.Json` 默认 `WriteIndented = true`)
- **统一 schema**:`{"ok": bool, "data" | "error": ...}`
  - 成功:`{"ok": true, "data": <payload>}`
  - 失败:`{"ok": false, "error": {"code": "E_X", "message": "..."}}` 到 **stderr**
- **不发明 flag**:没有 `--json`、没有 `--format`、没有 `--quiet`(JSON 是唯一输出)
- **人眼可读**:缩进 JSON 排好,真人 `todo list` 直接看也是整齐的树形,不需要 flag 切人类格式

**理由**:
- 第一性原理:CLI 主用户是 agent,JSON 是 agent 通用解析格式
- "随时可见"需求:缩进 JSON 在终端里人眼可直接读,用户无需 flag 切换
- 统一 schema 让 Claude 解析极简:看 `ok` 分支,只看一种结构

## 决策 5:Item 字段呈现

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | string(GUID 短横线格式) | 完整,跟 GUI 一致;将来 `resolve/edit/delete` 复用同字符串 |
| `text` | string | 原样透传,`System.Text.Json` 自动处理转义 |
| `status` | string enum | `"open"` 或 `"resolved"`;**MVP 恒 `"open"`**,字段仍返(下轮 resolve 后会变,不返会导致 schema 漂移) |
| `order` | number | double,`OpenItems` 排序用 |
| `resolvedAt` | string \| null | ISO 8601(`DateTime.ToString("o")`);**MVP 恒 `null`** |

**不返 `createdAt`**:Core `Item` 模型没这个字段,CLI 不发明。加字段要改领域模型,hard-to-reverse,不在 MVP。

## 决策 6:错误协议

| 退出码 | 含义 | 典型 error code |
|---|---|---|
| 0 | 成功 | (无 error) |
| 1 | 业务参数错 | `E_ARG_EMPTY`(空/纯空白文本) |
| 2 | 基础设施错 | `E_IO_READ` / `E_IO_WRITE`(读/写 JSON 失败) |

**error schema**(`stderr`):
```json
{"ok": false, "error": {"code": "E_X", "message": "人类可读说明"}}
```

- `code` 给 Claude 程序化分支(stable,文档化,不随版本漂移)
- `message` 给人看(可微调措辞,不保证稳定)

## 决策 7:`list` 数据顺序

**拍板**:`Order` 升序(沿用 `TodoService.OpenItems` 的内部规则)

**理由**:跟 GUI 主挂件 1:1 对照,符合"CLI = GUI 命令行版的同一数据"心智。

## 决策 8:边界行为

| 场景 | 行为 |
|---|---|
| 第一次跑(`%APPDATA%\...\todolist.json` 不存在) | `list` 返回空数组(无错);`add` 走 `JsonStateStore.Save` 自动建文件(已有逻辑) |
| JSON 损坏 | `JsonStateStore.Load` 降级为空 state(已有逻辑,见 ADR-0002) → `list` 仍返空数组(数据完整性怎么告知 agent,见决策 3 / 未来展望 C 那一轮) |
| 空/纯空白 `add` 文本 | Core `AddItem` 返 `null` → CLI 转 `{"ok": false, "error": {"code": "E_ARG_EMPTY", ...}}` + exit 1 |
| 多行 / 引号 / 控制字符 / 长文本 | 原样透传,`System.Text.Json` 自动转义;无长度上限(与 Core 一致) |

## 决策 12:`add` / `list` 的 data payload 形状(haiku 审查补)

`add` 成功:
```json
{"ok": true, "data": {<完整 Item 对象,字段见决策 5>}}
```

`list` 成功:
```json
{"ok": true, "data": [<Item>, <Item>, ...]}
```

**理由**:
- `add` 返回完整 Item —— agent 一次拿到新 todo 的全部信息(id / text / status / order / resolvedAt),不必再 `list` 一次
- `list` 返回裸数组 —— `data` 就是"这条命令的有意义 payload";`add` 的是"刚加的那一条 item",`list` 的是"items 本身"
- 两者 Item 形状完全一致(决策 5)—— agent 解析 list 数组每项的代码可直接复用去解析 add 的 data
- 不发明 `"items"` 之类的包装层,前向兼容靠**只加不删**(决策 4 forward-only 约束)

## 决策 13:CLI 命令类 DI 形态(haiku 审查补)

**拍板**:
- 命令类**不**在内部 `new TodoService` / `new JsonStateStore`
- 命令类**构造函数**接收 `TodoService`(或一个 `Func<TodoService>` 工厂)
- 入口 `Program.cs` 负责装配:`new JsonStateStore(path) → new TodoService(store, autostart) → new AddCommand(service) / new ListCommand(service) → rootCommand.AddCommand(...)`
- 测试注入 `FakeStateStore` 构造的 `TodoService`,验证序列化/退出码

**理由**:测试接缝(决策 9)的可落地前提。若命令类硬编码构造,测试无法替换 store。

## 决策 14:System.CommandLine 异常处理(haiku 审查补)

**拍板**:
- 命令处理函数**不抛异常**;所有预期错误(空文本等)走返回值映射到错误 JSON + 退出码
- 不可预期的异常(NullRef 等)由 `System.CommandLine` 的 `IExceptionHandler`(或等价中间件)拦截,转写为统一 JSON 错误格式:
  ```json
  {"ok": false, "error": {"code": "E_UNEXPECTED", "message": "<ex.Message>"}}
  ```
  走 stderr + exit 2
- `System.CommandLine` 默认会把未捕获异常写成它自己的格式 → 必须用 `UseExceptionHandler()` 之类的 API 替换,或全局 try/catch 包根入口

**理由**:决策 4 的"统一 JSON 错误 schema"是协议,任何路径破坏它都让 agent 解析崩;框架默认行为是已知风险,必须显式接管。

## 决策 9:测试策略

| 层 | 覆盖 | 接缝 |
|---|---|---|
| Core(`TodoService`) | 业务规则(已有 16 个测试) | `FakeStateStore` + `FakeAutostartManager` |
| CLI 命令 | 序列化/退出码/error code 映射 | 直接调命令类,注入 `FakeStateStore` 的 `TodoService`,捕获 stdout/stderr |
| 进程层 e2e | (不做) | spawn `todo.exe` 的 e2e 测试 v0 不上 |

**理由**:
- Core 测试已覆盖业务规则
- CLI 测试只测"接到 TodoService 结果后怎么序列化、怎么映射退出码"这一层
- 进程层 e2e 容易脆(路径、编码、平台差异),投入产出比低

## 决策 10:本轮 ticket 拆分(3 单)

| # | 标题 | 说明 |
|---|---|---|
| 1 | **CLI infra + commands 解析** | 新建 `src/DesktopToDoList.Cli/`(net8.0 console,引用 `Core`);装 `System.CommandLine`;root command 骨架;统一 stdout/stderr/exit code 处理(决策 4/6) |
| 2 | **`add` + `list` 实现** | 走 `TodoService`;JSON 序列化(决策 4/5);CLI 层单元测试(决策 9) |
| 3 | **GUI 一致性(C)—— 设计先 ADR,实现后置** | 单独一轮 grilling 拍 mtime 跟踪、reload 触发、并发 race 策略 → ADR;按 ADR 实现;spec 阶段在 ticket 1/2 留好接缝(决策 3) |

## 决策 11:不做的清单(明示)

- ❌ `--json` / `--format` / `--quiet` / `--verbose` —— JSON 是唯一输出
- ❌ `list --open` / `--all` / `--resolved` —— MVP 不上
- ❌ `resolve` / `edit` / `delete` —— 决策 1 砍
- ❌ `todo watch` / 流式更新 —— v0 不做
- ❌ CLI 进程层 e2e 测试 —— 测到 `TodoService` 即可(决策 9)
- ❌ 给 `Item` 加 `CreatedAt` 字段 —— 领域模型改动,不当场拍
- ❌ FileSystemWatcher 实时刷新 —— 风险大,先走 C 的 mtime 方案
- ❌ IPC(Named Pipe / Mutex / 共享内存)—— 工程量太大

---

## 未来展望(本期不做,但设计需为这些场景预留)

**用户的终极目标**:让各类 agent 都能通过 CLI 帮你**管理** todo(增删改查勾全包)。GUI 是你日常管理的主战场,CLI 是各类 agent 帮你管理的主战场,两者共享同一份 JSON。

**本期 MVP = `add` + `list`**,后续轮次按需扩展(排期不锁,以下为大致设想):

| 轮次 | 命令 | 走 Core | 备注 |
|---|---|---|---|
| **本期(MVP)** | `add` | `TodoService.AddItem` | 决策 4/5/6 schema 落地 |
| **本期(MVP)** | `list` | `TodoService.OpenItems` | OpenItems Order asc |
| v0.1 | `resolve <id>` | `ResolveItem` | status: open → resolved,resolvedAt 填时间 |
| v0.1 | `delete <id>` | `DeleteItem` | 决策 2 硬删不可逆;返回被删 item 供可能的回显 |
| v0.2 | `edit <id> "<text>"` | `EditItem` | 改文本,保持 status/order |
| v0.2 | `list --all` / `--resolved` | `OpenItems` + `ResolvedItems` | 决策 7 顺序,ResolvedItems 按 ResolvedAt desc |
| 远期 | `reorder <id> <newIndex>` | `MoveItem` | 拖动重排 |

**设计的前向兼容性约束**(本期 spec 阶段必须满足):

1. **JSON schema 共用**:决策 4 的 `{"ok", "data"|"error"}` 是所有命令的形态,resolve/edit/delete 复用同一外壳
2. **error code 预留**:决策 6 的 `E_ARG_X` / `E_IO_X` 体系为新命令留码空间(v0.1 加 `resolve`/`delete` 时定义 `E_ID_NOT_FOUND` / `E_ID_AMBIGUOUS` 等)
3. **Item 字段完整**:决策 5 的 schema 包含 status / resolvedAt —— MVP 虽恒值,但下轮 resolve 后这两个字段会变,schema 不能漂移
4. **GUI 一致性 C 覆盖所有写命令**:决策 3 的 Save 前 mtime 检查对 resolve/edit/delete 都生效,不只是 add
5. **forward-only 设计**:MVP 里的字段一旦定下不能删(只能加),否则破坏 agent 解析代码
6. **不假设单一 agent**:决策 4 协议完全 agent-agnostic,help/spec 文档避免出现"Claude"等单家 agent 名,统一用"agent"或"自动化工具"

**haiku 审查遗留(已记账,留 C / 未来轮次处理)**:
- JSON 损坏时 `list` 静默返空数组,agent 无感知 → 留 C 那一轮 ADR 决定"数据完整性怎么告知 agent"(可能加 `{"ok": true, "data": [], "warnings": ["data file corrupted, treated as empty"]}` 之类)
- mtime 100ms 粒度 + 跨进程原子写 race → 这就是 C 设计要拍的核心,决策 3 留位
- ID 前缀歧义策略(v0.1 加 `resolve <id>` 时拍)→ error code 已在 #2 预留

---

## 决策 15:`CoreJson.Options` 加 `UnsafeRelaxedJsonEscaping` 编码器(T2 落地,T1 走流程的延续)

**拍板**:`CoreJson.Options` 显式设 `Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping`,写出去的中文 / Emoji 等非 ASCII 字符保持字面 UTF-8 字节,不再 escape 成 `\uXXXX`。

**触发**:
- T2 acceptance 要求 "中文 todo 在 UTF-8 终端显示正确"。`Console.OutputEncoding = UTF8` 只保证控制台能解 UTF-8 字节,不能把 `查` 还原成 `查` —— 那个 escape 序列是字面 6 个 ASCII 字符,任何 console encoding 都显示成字面 6 字符。要在终端看到 `查` 就必须让 JSON 输出里直接含 UTF-8 字节,即改 encoder。
- T1 的 `CoreJson.Options` 走 `JavaScriptEncoder.Default`(默认 escape 非 ASCII),CLI 输出会写 `"查"`,终端显示成 `查`,违反 acceptance。

**Schema 影响**(forward-only,不是破坏性变更):
- 旧磁盘文件含 `查` 序列 → 新代码读侧仍可正确反序列化为字符串 `查`(标准 JSON 解析保证)。
- 新磁盘文件含字面 `查` 字符 → 旧代码(GUI v1.0.0)读侧同样可正确反序列化为字符串 `查`。
- 字节层面磁盘文件形态变了;解析语义层面无任何变化。Agent 离线 grep 旧 / 新文件会看到不同形态,但下游解析代码不受影响。

**为什么不另起一个 options**(更"零侵入"):
- spec 决策 F 明确写 "CLI 不得自己 `new JsonSerializerOptions`,直接 `JsonSerializer.Serialize(obj, CoreJson.Options)`" —— 派生一个 CLI-only options 即"自己 new",违反 spec 约束。
- 派生还会造成磁盘文件(\uXXXX)与 CLI 输出(查)两套形态,反而增加 agent 解析侧的认知负担。统一更好。

**走流程记录**(本决策是这条 schema 变更的留痕):
- 改动落在 `src/DesktopToDoList.Core/Storage/CoreJson.cs`,`Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping` 一行 + 注释解释。
- 用户知情:本 decisions.md 即"前向兼容性约束"那一段已隐含"改 CoreJson.Options 须走流程",本决策是该流程的一次应用。
- 改前曾在 T2 端到端手测确认旧 / 新形态在终端 / 解析两端均行为正确(已通过 17 个 CLI 单测 + 手测 `todo add "查 Rust 生命周期"` / `todo list` 在 UTF-8 终端显示中文)。

**未来如要再调**:
- 仍走 decisions.md 加新决策 + 在 `CoreJson.cs` 注释里同步更新。

---

## 决策 16:AI 权限边界 —— resolve 永不入 CLI,delete 仅限 agent+open 兜底(v0.1 落地)

**拍板**:
- **`resolve`(勾掉)永不做进 CLI**。任务完成勾掉是用户本人的仪式/权利,agent 代劳即剥夺。spec 里原本 planned 的 v0.1 `resolve <id>` **正式砍掉**。
- **`delete` 是「写错了要重写」的被迫让步兜底**,仅限 **agent 来源 + 未解决** 条目:
  - 非 agent 来源(用户 GUI 亲手写的)→ 拒绝 `E_SOURCE_MISMATCH`,exit 1
  - 已解决条目(用户完成的东西)→ 拒绝 `E_NOT_OPEN`(spec §E 预留码转正),exit 1
- **即发即删、无交互 y/N 确认**(修订决策 2)。来源校验是第一道且唯一的防线;`--confirm` flag 对脚本化 agent 只是多敲个常量,意义有限。
- 校验顺序:**先 `E_NOT_OPEN` 再 `E_SOURCE_MISMATCH`**(已解决无条件拒绝)。

**理由**:
- 用户产品原则:删除是唯一让步,只有「AI 写错了需要重写」才允许;勾掉永远归用户本人。
- 来源按**入口**分:CLI 加 = agent,GUI 加 = manual。用户偶尔手敲 CLI 也算 agent(已接受)——CLI 通道整体视为 agent 通道。

**实现落点**:权限校验在 CLI 命令层(`DeleteCommand`);Core 的 `DeleteItem` 保持通用——共享、GUI 垃圾桶有权删任意条目(用户是主人)、`UndoDelete` 原样复用 Item 对象。

## 决策 17:ItemSource 来源字段(领域模型 + schema 前向兼容)

**拍板**:`Item` 加 `Source` 属性,枚举 `ItemSource { Manual, Agent }`,默认 `Manual`。JSON 经 CoreJson.Options 的 JsonStringEnumConverter 序列化为 `"Manual"` / `"Agent"`(PascalCase,与 Status 一致)。
- `TodoService.AddItem(text, source = ItemSource.Manual)` 可选参数:GUI 与现有测试零改动、CLI 显式传 `Agent`。
- CLI 输出层 `ItemDto` 加 `"source": "manual" | "agent"`(lowercase,与 status 同法),agent 凭它判断哪些条目可删。
- GUI **不显示** source(字段只给 CLI/JSON 用)。
- 旧数据文件无此字段 → 反序列化回 `Manual`(backward compat,JsonStateStore 缺字段保留默认值)。

**已知取舍**:旧 GUI v1.0.0 进程整份重写会**剥掉全部 source 字段**(deserialize 丢未知属性 → reserialize 不含)→ agent 条目来源丢失、日后不可删。缓解:用户日常用最新 publish 的 GUI;但「旧 GUI 还开着 + 新 CLI」跨版本混用存在此风险,接受。

## 决策 18:delete 的 id 寻址 —— 唯一前缀匹配(spec §E 预留码转正)

**拍板**:`delete <id>` 支持完整 GUID 精确 + **唯一前缀**匹配(agent 复制 list 输出的前几位即可)。
- 匹配范围:**未解决 + 归档全列表**(须查 ResolvedItems,否则已解决条目会误报 NOT_FOUND)。
- 空/空白 id → `E_ARG_EMPTY`;完整 GUID 不存在 → `E_ID_NOT_FOUND`(不落前缀匹配);前缀命中多条 → `E_ID_AMBIGUOUS`;前缀无命中 → `E_ID_NOT_FOUND`。均 exit 1。
- 大小写不敏感(OrdinalIgnoreCase)。
- 实现:`Commands/IdResolver.cs` internal 纯函数,可单测。
- 成功 → 返回被删 ItemDto(含 source)回显,exit 0。
