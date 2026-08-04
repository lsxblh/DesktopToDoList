using System.CommandLine;
using System.CommandLine.Help;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Cli.Help;

/// <summary>
/// 自定义 help 布局：在默认段（synopsis / usage / subcommands / options）前插 4 段
/// 面向 agent 的元信息（这是什么 / 谁该用 / 数据文件路径 / 退出码表）。
/// 走 <see cref="HelpBuilder"/> 子类化（spec 审查补 2d）—— 不关掉默认 help
/// 再手动 handler，兼容性最好。
/// <para>
/// 注意 <see cref="HelpBuilder.Default"/> 是静态类（不能实例化也不能继承），其
/// <c>SynopsisSection</c> / <c>SubcommandsSection</c> 等「段方法」实际是返回
/// <see cref="HelpSectionDelegate"/> 的工厂；本类继承基类 <see cref="HelpBuilder"/>，
/// 在 <see cref="Write"/> 里先写自定义段、再调这些工厂拿到标准段 delegate 渲染。
/// </para>
/// </summary>
public sealed class TodoHelpBuilder : HelpBuilder
{
    public TodoHelpBuilder(LocalizationResources localizationResources, int maxWidth)
        : base(localizationResources, maxWidth)
    {
    }

    /// <inheritdoc />
    public override void Write(HelpContext context)
    {
        WriteCustomSections(context);
        HelpBuilder.Default.SynopsisSection()(context);
        HelpBuilder.Default.CommandUsageSection()(context);
        HelpBuilder.Default.SubcommandsSection()(context);
        HelpBuilder.Default.OptionsSection()(context);
    }

    private static void WriteCustomSections(HelpContext context)
    {
        var w = context.Output;
        w.WriteLine("这是什么:");
        w.WriteLine("  todo 是 DesktopToDoList 的命令行版；与桌面小组件共享同一份 JSON 数据，");
        w.WriteLine("  让 agent 能在不打开 GUI 的情况下帮你管理待办。");
        w.WriteLine();
        w.WriteLine("谁该用:");
        w.WriteLine("  自动化工具 / agent / 脚本。需要结构化 JSON 输出来程序化解析。");
        w.WriteLine("  真人日常管理请用桌面 app（todo.exe 不是为交互式体验设计）。");
        w.WriteLine();
        w.WriteLine("权限边界:");
        w.WriteLine("  agent 只能 add(添加) 与 list(查看);勾掉任务由用户本人在 GUI 完成。");
        w.WriteLine("  delete 是写错了要重写的兜底,仅可删 agent 添加的未解决条目,不可逆、无确认。");
        w.WriteLine();
        w.WriteLine("数据文件:");
        w.WriteLine($"  {AppDataPaths.TodoListJsonPath}");
        w.WriteLine("  GUI 与 CLI 共享此文件;任一方修改,另一方 ≤2s 自动刷新(无需重启)。");
        w.WriteLine();
        w.WriteLine("退出码:");
        w.WriteLine("  0  成功");
        w.WriteLine("  1  业务参数错:E_ARG_EMPTY / E_ID_NOT_FOUND / E_ID_AMBIGUOUS / E_NOT_OPEN / E_SOURCE_MISMATCH");
        w.WriteLine("  2  基础设施错:E_IO_READ / E_IO_WRITE / E_UNEXPECTED");
        w.WriteLine();
    }
}
