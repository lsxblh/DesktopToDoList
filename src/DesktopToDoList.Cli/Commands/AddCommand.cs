using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using System.IO;
using DesktopToDoList.Cli.Protocol;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// <c>todo add "&lt;text&gt;"</c> —— 在未解决列表顶部插入一条新条目（来源标记为 <c>agent</c>）。
/// <para>
/// <b>退出码</b>（spec 决策 6）：
/// <list type="bullet">
///   <item>0 成功 → <c>{"ok":true,"data":&lt;Item&gt;}</c> 到 stdout</item>
///   <item>1 业务参数错（<see cref="TodoService.AddItem"/> 返 null 即空/纯空白文本） → <c>E_ARG_EMPTY</c> 到 stderr</item>
///   <item>2 基础设施错（Load 抛 IO 异常 → <c>E_IO_READ</c>；Save 抛 IO 异常 → <c>E_IO_WRITE</c>）到 stderr</item>
/// </list>
/// </para>
/// <para>
/// <b>为什么 Handle 内先 <see cref="TodoService.Load"/></b>：CLI 进程每次启动
/// <c>TodoService</c> 构造时内建 state 为空（<c>new AppState()</c>），不 Load
/// 就直接 AddItem → Save 会把磁盘上已有的数据全部覆盖为"只有这条新条目 + 空窗口
/// + 空设置"，造成跨进程数据丢失。这不是 T1 计划里说的"Load 由 T3 mtime+reload
/// 统一处理"的范围 —— 那条计划指的是 GUI 端避免 stale read 的时机优化，不是指
/// CLI 要不要初始加载。CLI 任何写命令的 Handle 都必须先 Load，否则每调用一次
/// 就丢弃磁盘上全部旧数据。T3 改 TodoService 构造签名（mtime+reload-if-stale）
/// 时，这里的 Load() 调法同步调整（可能改成 LoadIfStale() 或构造自动 Load）。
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
        try
        {
            _service.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ResponseWriter.WriteError(_stderr, "E_IO_READ", ex.Message);
            return 2;
        }

        Core.Model.Item? item;
        try
        {
            item = _service.AddItem(text, ItemSource.Agent);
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