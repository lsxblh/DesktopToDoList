using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using System.IO;
using DesktopToDoList.Cli.Protocol;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// <c>todo add "&lt;text&gt;"</c> —— 在未解决列表顶部插入一条新条目。
/// <para>
/// <b>退出码</b>（spec 决策 6）：
/// <list type="bullet">
///   <item>0 成功 → <c>{"ok":true,"data":&lt;Item&gt;}</c> 到 stdout</item>
///   <item>1 业务参数错（<see cref="TodoService.AddItem"/> 返 null 即空/纯空白文本） → <c>E_ARG_EMPTY</c> 到 stderr</item>
///   <item>2 基础设施错（AddItem 内 Save 抛 IO 异常） → <c>E_IO_WRITE</c> 到 stderr</item>
/// </list>
/// </para>
/// <para>
/// <b>不调 <see cref="TodoService.Load"/></b>：spec T2 line 44 只写"调
/// <c>TodoService.AddItem(text)</c>"，且 T1 票面已声明 Load 由 T3 ADR-0004 的
/// mtime+reload 机制统一处理。Add 不需要触发读盘（写失败的 E_IO_WRITE 走 Save 抛
/// 异常即可），故不在此提前打 Load 桩 —— 让 T3 改 TodoService 时少一处回头收尾。
/// ListCommand 反之需要调 Load 才能让 E_IO_READ 在 CLI 这层被触发并测到。
/// </para>
/// </summary>
public sealed class AddCommand
{
    private readonly TodoService _service;
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public AddCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _stdout = stdout ?? Console.Out;
        _stderr = stderr ?? Console.Error;
    }

    /// <summary>
    /// 处理一次 add 调用。返回进程退出码（0 / 1 / 2）；不可预期异常由
    /// <see cref="Program"/> 上的 <c>UseExceptionHandler</c> 统一接管为
    /// <c>E_UNEXPECTED</c>（决策 14）。
    /// </summary>
    public int Handle(string text)
    {
        Core.Model.Item? item;
        try
        {
            item = _service.AddItem(text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ResponseWriter.WriteError(_stderr, "E_IO_WRITE", ex.Message);
            return 2;
        }

        if (item is null)
        {
            ResponseWriter.WriteError(_stderr, "E_ARG_EMPTY", "text must not be empty or whitespace");
            return 1;
        }

        ResponseWriter.WriteOk(_stdout, ItemDto.From(item));
        return 0;
    }

    /// <summary>
    /// 装配到 <see cref="System.CommandLine"/> 的 <c>Command</c>，含 <c>text</c> 位置参数 + 帮助描述。
    /// 由 <see cref="Program"/> 在构造 RootCommand 时调用。
    /// </summary>
    public static Command Build(TodoService service)
    {
        var textArg = new Argument<string>("text")
        {
            Description = "新条目的文本内容。非空、不限长。"
        };

        var command = new Command("add", "在未解决列表顶部插入一条新条目。")
        {
            textArg
        };

        Handler.SetHandler(command, (InvocationContext context) =>
        {
            var text = context.ParseResult.GetValueForArgument(textArg) ?? string.Empty;
            var writer = new AddCommand(
                service,
                StandardStreamWriter.CreateTextWriter(context.Console.Out),
                StandardStreamWriter.CreateTextWriter(context.Console.Error));
            context.ExitCode = writer.Handle(text);
        });

        return command;
    }
}
