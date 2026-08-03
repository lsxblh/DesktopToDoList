using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using System.IO;
using DesktopToDoList.Cli.Protocol;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// <c>todo list</c> —— 列出当前所有未解决条目，按 <see cref="Item.Order"/> 升序（顶部在前）。
/// <para>
/// <b>退出码</b>（spec 决策 6）：
/// <list type="bullet">
///   <item>0 成功 → <c>{"ok":true,"data":[&lt;Item&gt;...]}</c> 到 stdout（空数据文件返 <c>[]</c>）</item>
///   <item>2 基础设施错（IO 读失败 / JsonStateStore 抛未吞掉的异常） → <c>E_IO_READ</c> 到 stderr</item>
/// </list>
/// </para>
/// <para>
/// <b>不抛业务错</b>：JSON 损坏走 <see cref="DesktopToDoList.Core.Storage.JsonStateStore"/>
/// 降级为空 state（ADR-0002 承诺），list 仍返空数组。数据完整性怎么告知 agent 留 T3 ADR 拍
/// （决策 3 / haiku 审查遗留）。
/// </para>
/// </summary>
public sealed class ListCommand
{
    private readonly TodoService _service;
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public ListCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _stdout = stdout ?? Console.Out;
        _stderr = stderr ?? Console.Error;
    }

    /// <summary>
    /// 处理一次 list 调用。返回进程退出码（0 / 2）；不可预期异常由
    /// <see cref="Program"/> 上的 <c>UseExceptionHandler</c> 统一接管为
    /// <c>E_UNEXPECTED</c>（决策 14）。
    /// </summary>
    public int Handle()
    {
        IReadOnlyList<Item> items;
        try
        {
            _service.Load();
            items = _service.OpenItems;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ResponseWriter.WriteError(_stderr, "E_IO_READ", ex.Message);
            return 2;
        }

        var dtoList = new List<ItemDto>(items.Count);
        foreach (var item in items)
        {
            dtoList.Add(ItemDto.From(item));
        }

        ResponseWriter.WriteOk(_stdout, dtoList);
        return 0;
    }

    /// <summary>
    /// 装配到 <see cref="System.CommandLine"/> 的 <c>Command</c>，由 <see cref="Program"/>
    /// 在构造 RootCommand 时调用。
    /// </summary>
    public static Command Build(TodoService service)
    {
        var command = new Command("list", "列出当前所有未解决条目（按 Order 升序）。");

        Handler.SetHandler(command, (InvocationContext context) =>
        {
            var writer = new ListCommand(
                service,
                StandardStreamWriter.CreateTextWriter(context.Console.Out),
                StandardStreamWriter.CreateTextWriter(context.Console.Error));
            context.ExitCode = writer.Handle();
        });

        return command;
    }
}
