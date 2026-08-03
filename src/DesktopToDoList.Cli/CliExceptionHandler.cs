using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using System.Text.Json;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Cli;

/// <summary>
/// 不可预期异常的统一切口（spec 决策 14 / 决策 6）。任何命令 handler 抛出的、未被
/// 命令自己 catch 的异常都走这里，统一写为 <c>E_UNEXPECTED</c> JSON 错误 + exit 2。
/// <para>
/// 拆成静态方法是 <b>为了可测</b>：直接在测试里调 <see cref="Handle"/>，无需构造
/// <see cref="InvocationContext"/>（构造需要 <see cref="ParseResult"/>，代价大）。
/// <see cref="Program"/> 的 <c>UseExceptionHandler</c> lambda 把 InvocationContext 的
/// stderr 适配成 <see cref="TextWriter"/> 后转发到这里。
/// </para>
/// <para>
/// <b>不区分异常类型</b>：null ref / invalid cast / 业务外的 throw 一律归 E_UNEXPECTED。
/// 命令自己 catch 的 <see cref="System.IO.IOException"/> / <see cref="System.UnauthorizedAccessException"/>
/// 已映射为 E_IO_READ / E_IO_WRITE（见 <c>AddCommand.Handle</c> / <c>ListCommand.Handle</c>），
/// 不会到这里。
/// </para>
/// </summary>
public static class CliExceptionHandler
{
    /// <summary>
    /// 写 E_UNEXPECTED 到 <paramref name="stderr"/> 并返回 exit code 2。
    /// message 走 <see cref="Exception.Message"/>（人读可调试，agent 只看 code）。
    /// </summary>
    public static int Handle(Exception exception, TextWriter stderr)
    {
        var payload = new
        {
            ok = false,
            error = new { code = "E_UNEXPECTED", message = exception.Message },
        };
        stderr.WriteLine(JsonSerializer.Serialize(payload, CoreJson.Options));
        return 2;
    }

    /// <summary>
    /// <see cref="CommandLineBuilder.UseExceptionHandler"/> 的 lambda 适配器：
    /// 从 <see cref="InvocationContext.Console"/> 取 stderr（<see cref="IStandardStreamWriter"/>），
    /// 桥接成 <see cref="TextWriter"/> 再转发到 <see cref="Handle"/>，最后把退出码设回
    /// <see cref="InvocationContext.ExitCode"/>。
    /// </summary>
    public static void Adapt(Exception exception, InvocationContext context)
    {
        var stderr = StandardStreamWriter.CreateTextWriter(context.Console.Error);
        context.ExitCode = Handle(exception, stderr);
    }
}
