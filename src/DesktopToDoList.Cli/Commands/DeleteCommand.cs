using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using System.IO;
using DesktopToDoList.Cli.Protocol;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// <c>todo delete "&lt;id&gt;"</c> —— 删除一条由 agent 添加的未解决条目（兜底擦除，不可逆）。
/// <para>
/// <b>权限边界</b>（产品原则，见 decisions）：AI 只能加/看，勾掉是用户本人独有；删除是
/// "写错了要重写"的被迫让步兜底，故仅限 <b>未解决 + agent 来源</b> 的条目。已解决条目是
/// 用户完成的东西、manual 条目是用户亲手写的，都不可删。
/// </para>
/// <para>
/// <b>退出码</b>（spec 决策 6）：
/// <list type="bullet">
///   <item>0 成功 → <c>{"ok":true,"data":&lt;被删 Item&gt;}</c> 到 stdout（回显确认）</item>
///   <item>1 业务参数错：空 id → <c>E_ARG_EMPTY</c>；无命中 → <c>E_ID_NOT_FOUND</c>；前缀歧义 → <c>E_ID_AMBIGUOUS</c>；已解决 → <c>E_NOT_OPEN</c>；非 agent 来源 → <c>E_SOURCE_MISMATCH</c></item>
///   <item>2 基础设施错（Load 抛 IO → <c>E_IO_READ</c>；DeleteItem/Save 抛 IO → <c>E_IO_WRITE</c>）</item>
/// </list>
/// </para>
/// <para>
/// <b>为何先 <see cref="TodoService.Load"/> 再查</b>：同 <see cref="AddCommand"/>，CLI 进程内
/// state 是构造时空的，必须先读盘，否则基于内存查 id 会看不到 GUI 刚写入的条目、且 DeleteItem
/// 的 Save 会覆盖整份磁盘数据。
/// </para>
/// </summary>
public sealed class DeleteCommand
{
    private readonly TodoService _service;
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public DeleteCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _stdout = stdout ?? Console.Out;
        _stderr = stderr ?? Console.Error;
    }

    /// <summary>
    /// 处理一次 delete 调用。返回进程退出码（0 / 1 / 2）；不可预期异常由
    /// <see cref="Program"/> 上的 <c>UseExceptionHandler</c> 统一接管为 <c>E_UNEXPECTED</c>。
    /// </summary>
    public int Handle(string id)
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

        // 全列表匹配（未解决 + 归档），区分"找不到"与"找到了但已解决/非 agent"。
        var items = _service.OpenItems.Concat(_service.ResolvedItems);
        var item = IdResolver.Resolve(items, id, out var resolveError);
        if (resolveError is not null)
        {
            ResponseWriter.WriteError(_stderr, resolveError, ResolveErrorMessage(resolveError, id));
            return 1;
        }

        if (item!.Status != ItemStatus.Open)
        {
            ResponseWriter.WriteError(_stderr, "E_NOT_OPEN",
                "item is already resolved; only open items can be deleted");
            return 1;
        }

        if (item.Source != ItemSource.Agent)
        {
            ResponseWriter.WriteError(_stderr, "E_SOURCE_MISMATCH",
                "only items added by an agent can be deleted");
            return 1;
        }

        Core.Model.Item? deleted;
        try
        {
            deleted = _service.DeleteItem(item.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ResponseWriter.WriteError(_stderr, "E_IO_WRITE", ex.Message);
            return 2;
        }

        if (deleted is null)
        {
            // 解析与校验均通过后理论不可达；防御性兜底，避免静默丢条目。
            ResponseWriter.WriteError(_stderr, "E_UNEXPECTED", "item disappeared during delete");
            return 2;
        }

        ResponseWriter.WriteOk(_stdout, ItemDto.From(deleted));
        return 0;
    }

    private static string ResolveErrorMessage(string code, string id) => code switch
    {
        "E_ARG_EMPTY" => "id must not be empty or whitespace",
        "E_ID_NOT_FOUND" => $"no item matches id: {id}",
        "E_ID_AMBIGUOUS" => $"id prefix is ambiguous, matches multiple items: {id}",
        _ => $"cannot resolve id: {id}"
    };

    /// <summary>
    /// 装配到 <see cref="System.CommandLine"/> 的 <c>Command</c>，含 <c>id</c> 位置参数 + 帮助描述。
    /// 由 <see cref="Program"/> 在构造 RootCommand 时调用。
    /// </summary>
    public static Command Build(TodoService service)
    {
        var idArg = new Argument<string>("id")
        {
            Description = "条目 id，支持唯一前缀匹配（完整 GUID 亦可）。"
        };

        var command = new Command("delete", "删除一条由 agent 添加的未解决条目（不可逆）。")
        {
            idArg
        };

        Handler.SetHandler(command, (InvocationContext context) =>
        {
            var id = context.ParseResult.GetValueForArgument(idArg) ?? string.Empty;
            var writer = new DeleteCommand(
                service,
                StandardStreamWriter.CreateTextWriter(context.Console.Out),
                StandardStreamWriter.CreateTextWriter(context.Console.Error));
            context.ExitCode = writer.Handle(id);
        });

        return command;
    }
}
