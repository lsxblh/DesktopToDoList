# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目状态

**尚未初始化代码** —— 仅有本文件、`.gitignore` 与 `docs/agents/` 配置,尚无任何源码(`.cs`/`.csproj`/`.xaml`)。方案已敲定,等待搭建。本文件记录的是**已确认的设计决策**,供后续实例直接照此动手,不要再重新征询这些已定项。代码搭起来后应重跑 `/init`,补上真实的项目结构与入口文件。

## 项目目标

Windows 桌面便签式待办应用。核心场景:随手记"学习中发现的、暂时不懂的东西",之后逐条勾掉解决。定位是**个人单机便签**,不是功能繁复的任务管理器。

## 技术栈(已定,勿改)

- **C# WPF (.NET 8)** —— 原生桌面体验,单文件可执行,依赖本机已装的 WindowsDesktop 运行时
- **本地 JSON 文件存储** —— 简单、离线、易备份,不引数据库、不做云同步

## 功能范围(已定)

| 要做 | 不做 |
|---|---|
| 纯待办列表(增/删/勾选) | ❌ 分类 / 标签(用户明确不要) |
| 已完成事项归档区 | ❌ 云同步 / 多设备 |
| 开机自启 | ❌ 数据库 |
| 窗口置顶 | ❌ 提醒/截止时间(暂不做) |

超出此范围的功能,动手前先问用户,不要自行扩张。

## 环境与构建

本机 **只有 .NET 运行时,SDK 是后装的**(`Microsoft.DotNet.SDK.8` 8.0.422,已通过 WPF 建工程+编译的实测)。`dotnet` 不在 PATH,用全路径调用:

```bash
DOTNET="C:\Program Files\dotnet\dotnet.exe"

# 新建项目(项目名待定,示例 DesktopToDoList)
"$DOTNET" new wpf -n DesktopToDoList

# 构建
"$DOTNET" build -c Release

# 运行
"$DOTNET" run --project <csproj>

# 打包成单文件 exe(便签要能直接双击运行、免装 SDK)
"$DOTNET" publish -c Release -r win-x64 --self-contained false /p:PublishSingleFile=true
```

**构建后务必收尾**:`dotnet build` 会留下常驻的 MSBuild/VBCSCompiler 进程锁住 `bin`/`obj` 目录,导致后续删除/清理报"文件被占用"。清理前先 `"$DOTNET" build-server shutdown`。

## 关键实现约定

- **开机自启**:写注册表 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`(用户级,免管理员权限),不要用启动文件夹或计划任务。修改注册表启动项属敏感操作,实现时向用户说明。
- **窗口置顶**:`Topmost="True"`;考虑便签常驻,评估去掉标准标题栏做自定义拖动。
- **数据文件**:JSON 存到 `%APPDATA%` 下的应用专属目录,不要存在 exe 同级(单文件发布时可能是临时解压目录)。每次写入前留意并发/中断导致的文件损坏。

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
