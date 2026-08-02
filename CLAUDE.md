# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目状态

**MVP 已收尾**:v1.0.0,2026-07-17 发布,9 个工单全绿。复盘见 `docs/项目经历回顾.md`,历史进度见 `.scratch/desktop-todo-mvp/tickets.md`(dependency graph / 验收 / 手测记录)。

**新 scope(进行中)**:CLI 子项目(`todo.exe`),让各类 agent 帮用户管理 todo;规划档见 `.scratch/desktop-todo-cli/`(decisions / spec / handoff / tickets),开 T1 前先过 spec 的 review gate。

逐单 commit 见 `git log`。

不随进度变化的经验则各有归处,动手前照此、不要再重新征询这些已定项:通用坑与交互约定见下方「关键实现约定」段;三项核心决策见 `docs/adr/`;领域术语见 `CONTEXT.md`。**每单前 `/clear` 独占上下文。**

## 项目结构

```
DesktopToDoList.sln               # 解决方案(3 个项目)
src/DesktopToDoList.Core/         # 平台无关核心库 (net8.0, 无 WPF 依赖)
  Model/                          # 领域模型 Item/ItemStatus/AppState/WindowState/Settings/WidgetDefaults(出厂默认尺寸)
  Storage/                        # IStateStore 接口 + JsonStateStore(单文件原子写)
  Services/                       # TodoService 应用服务层(唯一测试接缝) + IAutostartManager(自启注入接口)
src/DesktopToDoList/              # WPF 主项目 (net8.0-windows), 引用 Core
  App.xaml(.cs)                   # 启动装配:建 store→service→viewModel→window;首启 InitializeAutostart 写注册表+弹告知;合并 Brand.xaml
  MainWindow.xaml(.cs)            # 主挂件 UI(输入框 + 未解决列表 + 勾选归档 + 双击就地编辑 + 拖拽排序 + 垃圾桶删除);无边框、右键退出/查看归档/开机自启开关、拖动存位置、底部撤销条
  ArchiveWindow.xaml(.cs)         # 归档窗口(已解决条目 + 恢复按钮 + 垃圾桶删除);普通可关窗、以主窗为 Owner、复用品牌样式、底部撤销条
  UndoBar.xaml(.cs)               # 「已删除 [撤销]」提示条(可复用 UserControl);5 秒计时器自动隐藏,主挂件与归档窗各持独立实例、共享同一 ViewModel
  DesktopSinker.cs                # 桌面沉底钩子(拦 WM_WINDOWPOSCHANGING 强制 HWND_BOTTOM,尊重 SWP_NOZORDER);具体类,不注入
  RegistryAutostartManager.cs     # 开机自启实现(IAutostartManager);写 HKCU\...\Run 用户级注册表,Enable 返回是否真写入
  MainViewModel.cs                # 绑定层,包 TodoService;暴露 OpenItems/ResolvedItems,主窗与归档窗共享同一实例
  Resources/Brand.xaml            # Anthropic 品牌样式字典(色板/字体/列表项 + 就地编辑 TextBox + 垃圾桶/撤销按钮自绘样式);UI 一律引用它
tests/DesktopToDoList.Core.Tests/ # xUnit 测试项目(引用 Core)
  Fakes/FakeStateStore.cs         # 内存 fake 存储
  Fakes/FakeAutostartManager.cs   # 内存 fake 自启(记 Enable/Disable 次数,可模拟写入失败)
  TodoServiceTests.cs             # 服务层行为测试
  JsonStateStoreTests.cs          # 存储往返 + 降级测试
CONTEXT.md                        # 领域术语单一事实源(实现命名一律遵此)
docs/adr/                         # 架构决策记录
  0001-desktop-widget-not-topmost.md   # 桌面小组件(沉底普通窗口)而非置顶
  0002-single-json-atomic-write.md     # 单 JSON 文件 + 原子写
  0003-anthropic-brand-styling.md      # Anthropic 品牌视觉
.scratch/desktop-todo-mvp/       # 本地 issue tracker
  PRD.md                          # 首版规格(34 条 user story)
  tickets.md                      # 9 个垂直切片工单(进度见文件内,勿在此复述)
docs/agents/                     # skill 配置(issue-tracker / triage / domain)
```

**架构分层**:平台无关的领域模型/服务层/存储在 `DesktopToDoList.Core`(可被测试直接引用、不依赖 WPF);平台副作用(注册表自启、桌面沉底)实现在 WPF 项目里。桌面沉底是窗口消息钩子(`DesktopSinker`),依赖 HWND、无法进 Core,故落成具体类、不作注入接口(自启副作用则仍经接口注入服务层)。**测试接缝 = 应用服务层 `TodoService`**(见 PRD);UI 与桌面副作用不写自动化测试。

## 项目目标

Windows 桌面便签式待办应用。核心场景:随手记"学习中发现的、暂时不懂的东西",之后逐条勾掉解决。定位是**个人单机便签**,不是功能繁复的任务管理器。

## 技术栈(已定,勿改)

- **C# WPF (.NET 8)** —— 原生桌面体验,单文件可执行,依赖本机已装的 WindowsDesktop 运行时
- **本地 JSON 文件存储** —— 简单、离线、易备份,不引数据库、不做云同步
  - 数据文件:`%APPDATA%\DesktopToDoList\todolist.json`(跨平台 fallback `~/.config/DesktopToDoList/todolist.json`)
  - **单文件 + 临时文件 + 原子重命名**(见 ADR-0002);**CLI 必须复用 `JsonStateStore`,不得自造写盘**

## 功能范围(已定)

| 要做 | 不做 |
|---|---|
| 纯待办列表(增/删/勾选) | ❌ 分类 / 标签(用户明确不要) |
| 已完成事项归档区 | ❌ 云同步 / 多设备 |
| 开机自启 | ❌ 数据库 |
| 桌面小组件(沉底窗口,回桌面可见) | ❌ 提醒/截止时间(暂不做) |

超出此范围的功能,动手前先问用户,不要自行扩张。

## 环境与构建

本机 **只有 .NET 运行时,SDK 是后装的**(`Microsoft.DotNet.SDK.8` 8.0.422,已通过 WPF 建工程+编译的实测)。`dotnet` 不在 PATH,用全路径调用:

```bash
DOTNET="C:\Program Files\dotnet\dotnet.exe"

# 构建整个解决方案(Core + WPF + 测试)
"$DOTNET" build -c Release

# 跑测试(测试项目为 net8.0, 不依赖 Windows Desktop 运行时)
"$DOTNET" test

# 跑单个/一组测试(按全名子串过滤)
"$DOTNET" test --filter "FullyQualifiedName~MoveItem"

# 运行
"$DOTNET" run --project src/DesktopToDoList/DesktopToDoList.csproj

# 打包成单文件 exe(便签要能直接双击运行、免装 SDK)。
# 注意:Bash 工具里须用 -p: 而非 /p:(后者被当成路径,报 MSB1008)。
"$DOTNET" publish src/DesktopToDoList/DesktopToDoList.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

**构建后务必收尾**:`dotnet build` 会留下常驻的 MSBuild/VBCSCompiler 进程锁住 `bin`/`obj` 目录,导致后续删除/清理报"文件被占用"。清理前先 `"$DOTNET" build-server shutdown`。

**手测入口**:已把单文件 exe 发布到仓库内 `publish/`(已 gitignore,不进版本控制),并在用户桌面建了「待办便签」快捷方式指向它。要手测最新代码时,重新 `publish` 覆盖该目录即可(快捷方式路径不变),用户双击快捷方式启动。

## 关键实现约定

- **开机自启**(T8):写注册表 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`(用户级,免管理员权限),不要用启动文件夹或计划任务。修改注册表启动项属敏感操作,实现时向用户说明。落地方式:自启是平台副作用但走**注入接口** `IAutostartManager`(区别于 `DesktopSinker` 具体类——CONTEXT/PRD 明确要 fake 可测),生产实现 `RegistryAutostartManager` 在 WPF 项目。`Settings.Autostart`(默认 true)+ `Settings.AutostartInformed`(**首启闸门**,用设置字段判「是否首次」而非探测注册表,故用户手删注册表项不会误重复弹告知)。`InitializeAutostart()` 仅首启生效——**只在真写入成功后**才锁 informed+落盘+返回 true(供 UI 弹一次 MessageBox 告知),故 `Enable()` 返回 bool、`ProcessPath` 为空时不写也不谎报、下次启动重试。**已知取舍**:informed 锁定后不再对账注册表(用户在应用外删 Run 键会静默不一致,恢复=右键取消勾选再勾上)。右键可勾选 `MenuItem` 走 `SetAutostart`(用户显式交互,值未变短路不落盘)。
- **桌面小组件形态**(ADR-0001,已推翻早期的"窗口置顶"设想,又于 T3 实测推翻 WorkerW 手法):窗口为普通顶层窗口,拦截 `WM_WINDOWPOSCHANGING` 强制沉到 `HWND_BOTTOM`(实现 `DesktopSinker`),工作时被其他窗口自然盖住、回桌面即可见可交互,**不用 `Topmost`**;无边框自绘,顶栏仅一条极窄拖动条,退出/自启开关走右键菜单。早期设想的 WorkerW `SetParent` 贴附经实测会让窗口不可交互(点不动、打不了字),已弃用,详见 ADR-0001。**沉底钩子关键坑**:`WM_WINDOWPOSCHANGING` 须**尊重 `SWP_NOZORDER`**(纯移动消息带此标志、保持不动),只在系统真要改 Z 序时才压回 `HWND_BOTTOM`——早期每条消息都强制重排会导致拖动闪烁(T4 修复,commit `d3142c6`)。
- **数据文件**:JSON 存到 `%APPDATA%` 下的应用专属目录,不要存在 exe 同级(单文件发布时可能是临时解压目录)。写入用临时文件 + flush + 原子重命名替换(ADR-0002),防写入中断损坏。
- **WPF 品牌配色须自绘 `ControlTemplate`**:WPF 控件默认模板把状态色(ListBox 选中/悬停、TextBox hover/focus 边框)硬绑系统色,外部属性/触发器在部分主题下会被盖掉、"在别人机器上又变蓝"。凡需品牌配色的控件一律自绘极简模板放进 `Brand.xaml`(已有 `BrandListBoxItemStyle`、`ItemTextBoxStyle`),后续新控件默认按此假设,别指望属性覆盖。
- **WPF 就地编辑交互约定**(T5):绑定用 `OneWay`,还原文本走 `SetCurrentValue` 不用 `box.Text=`(后者清除绑定);提交后主动移焦(否则光标仍闪);点不可获焦处不触发 `LostFocus`,须窗口级 `PreviewMouseDown` 兜底提交。此类 UI 交互单测覆盖不到(PRD 定 UI 不写自动化测试),**改完必手测**。
- **WPF 拖放排序交互约定**(T6):ListBox 无内建重排,手动实现(按下记候选 → 超 `SystemParameters.MinimumVertical/HorizontalDragDistance` 阈值才启 `DoDragDrop`,以区分拖动与点击/双击;`Drop` 里算目标索引调服务层 `MoveItem`)。两坑手测才暴露:①`DoDragDrop` 独占鼠标致滚轮失效、长列表够不到底部,须在 `DragOver` 指针近上/下边缘时 `ScrollToVerticalOffset` 自动滚动;②落点→服务层最终索引的映射**与拖动方向无关,直接用命中目标的视觉行索引 `to`**——`ItemFromEventSource` 取的是指针正下方那行、`to` 无偏移;`MoveItem` 契约是"移除源后按最终索引插入",向下拖时移除源不影响目标索引、向上拖亦然,故都用 `to`、不减一。**⚠️ 曾误写成"向下拖 `to-1`",是 off-by-one bug(相邻一格向下拖会触发 `newIndex==oldIndex` 短路而原地不动),已由 `/diagnosing-bugs` 坐实修复(commit `b72886b`);早期"手测方向对称需 -1"的说法是错觉,勿回退。**服务层 `MoveItem` 契约是"移到最终索引",UI 落点映射是它的调用方职责。此类 UI 交互单测覆盖不到,**改完必手测**。
- **删除+撤销落盘决策**(T7):整份状态单文件保存,**无法「延迟到撤销超时才落盘」**(撤销窗口内任何其他操作都会 `Save()` 整份 state,顺手把待删条目写回或抹掉)。故 `DeleteItem(id)` **即删即落盘**、返回被删条目对象(内存留引用供撤销);`UndoDelete(item)` 把该对象原样加回并落盘(删除不改 `Status`/`Order`/`ResolvedAt`,自然落回原区原位);**超时是纯 UI 职责**——计时器到点仅丢弃内存引用、隐藏提示条,不碰服务层。代价:删后立刻断电则条目真没了(撤销是即时误点补救,非跨崩溃保险)。撤销提示条抽成可复用 `UndoBar` UserControl,主挂件与归档窗各持独立实例、共享同一 ViewModel(跨窗互不串扰),控件 `Unloaded` 时停表。垃圾桶/撤销按钮同样走 `Brand.xaml` 自绘模板(防默认 Button 露系统蓝灰),拖放起手避让垃圾桶。

## 本仓库红线(继承自工作区约定)

- 中文回复,代码/路径/命令保持英文
- 不自动 commit/push,除非用户明确要求
- 红线操作(删文件、改注册表启动项、公开发布)即使在 auto-accept 下也需确认
- 装/改本机工具属需确认操作(本项目的 .NET SDK 已装好,勿重复安装)

## Agent skills

### Issue tracker

issue/工单以本地 markdown 文件存于仓库内 `.scratch/<feature>/`(无远程,单人项目)。See `docs/agents/issue-tracker.md`.

### Triage labels

5 个中文标签:待评估 / 待补充信息 / 可自动处理 / 待人工处理 / 不予处理。See `docs/agents/triage-labels.md`.

### Domain docs

单一上下文(根目录 `CONTEXT.md` + `docs/adr/`)。See `docs/agents/domain.md`.

### 设计文档索引(动手前先读)

- `CONTEXT.md` —— 领域术语,实现/工单命名一律遵此,勿漂移到被规避的同义词
- `docs/adr/0001~0003` —— 桌面小组件 / 单文件原子写 / Anthropic 视觉,三项核心决策
- `docs/项目经历回顾.md` —— v1.0.0 复盘(做对的事 + 踩过的坎);**新 scope 立项前读一下**,免重蹈覆辙
- `.scratch/desktop-todo-mvp/PRD.md` —— 首版规格与测试决策
- `.scratch/desktop-todo-mvp/tickets.md` —— 9 个工单历史记录(dependency graph / 验收 / 手测记录以文件内为准),每单前 `/clear` 独占上下文
