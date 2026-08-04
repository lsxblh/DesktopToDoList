# 待办便签 · DesktopToDoList

> Windows 桌面便签式待办应用。随手记下「学习中发现的、暂时不懂的东西」,之后逐条勾掉解决。

一个安安静静趴在桌面上的便签:平时被其他窗口自然盖住,回到桌面就能看见、能交互。定位是**个人单机便签**,不是功能繁复的任务管理器。

## 功能

- 📝 **纯待办列表** —— 增 / 删 / 勾选,双击就地编辑,拖拽排序
- 🗂️ **归档区** —— 勾掉的条目进归档,可恢复;启动时自动清理只保留最近 20 条
- ↩️ **删除可撤销** —— 底部撤销条,数秒内可恢复误删
- 🖥️ **桌面小组件形态** —— 无边框沉底窗口,回桌面即见,不抢占前台
- 🚀 **开机自启** —— 默认开启,右键可开关
- ⌨️ **CLI(`todo.exe`)** —— 让各类 AI agent 经命令行帮你加 / 查 / 删待办,与桌面端共享同一份数据,无需切到 app

有意**不做**的:分类 / 标签、云同步 / 多设备、数据库、提醒 / 截止时间。保持简单。

## CLI(`todo.exe`)

给 AI agent 用的命令行入口,与桌面挂件共用同一份数据文件(`%APPDATA%\DesktopToDoList\todolist.json`),新增条目、删除改动都能在桌面端自动出现(不重启)。唯一输出格式 = 缩进 JSON,便于程序化解析。

```bash
todo add "<text>"        # 加一条未解决条目(来源标记 agent)
todo list                # 列出所有未解决条目
todo delete "<id>"       # 删一条 agent 添加的未解决条目(id 支持唯一前缀),不可逆
```

- 退出码:0 成功 / 1 业务参数错 / 2 基础设施错
- 错误统一走 stderr 的 `{"ok":false,"error":{"code","message"}}`,`code` 是稳定枚举
- **勾掉(resolve)是用户本人权利,CLI 不支持**;`delete` 仅限 agent 来源的未解决条目

## 技术栈

- **C# WPF (.NET 8)** —— 原生桌面体验,单文件可执行
- **本地 JSON 文件存储** —— 简单、离线、易备份,不引数据库、不做云同步
- **xUnit** —— 平台无关的核心库(领域模型 / 服务层 / 存储)有单元测试覆盖

## 项目结构

```
src/DesktopToDoList.Core/    # 平台无关核心库(net8.0,无 WPF 依赖):模型 / 服务层 / 存储
src/DesktopToDoList/         # WPF 主项目(net8.0-windows):挂件 UI / 桌面沉底 / 注册表自启
src/DesktopToDoList.Cli/     # CLI 子项目(net8.0 console,输出 todo.exe):命令解析 / JSON 协议
tests/                       # xUnit 测试(测试接缝 = 服务层 TodoService)
docs/adr/                   # 架构决策记录
CONTEXT.md                  # 领域术语单一事实源
```

架构上把平台无关的领域逻辑(`Core`)与平台副作用(WPF、注册表、桌面沉底)分开,核心库可被测试直接引用、不依赖 WPF。

## 构建与运行

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download)。

```bash
# 构建
dotnet build -c Release

# 跑测试
dotnet test

# 运行
dotnet run --project src/DesktopToDoList/DesktopToDoList.csproj

# 打包成单文件 exe(免装 SDK 即可双击运行)
dotnet publish src/DesktopToDoList/DesktopToDoList.csproj -c Release -r win-x64 \
  --self-contained false -p:PublishSingleFile=true -o publish

# 打包 CLI(todo.exe,与 GUI 并排)
dotnet publish src/DesktopToDoList.Cli/DesktopToDoList.Cli.csproj -c Release -r win-x64 \
  --self-contained false -p:PublishSingleFile=true -o publish
```

数据文件存放在 `%APPDATA%` 下的应用专属目录,采用「临时文件 + 原子重命名」写入,防写入中断损坏。

## 关于开发

本项目在 [Claude Code](https://claude.ai/code) 的协助下开发,人机协作完成。

## 许可

[MIT](LICENSE)
