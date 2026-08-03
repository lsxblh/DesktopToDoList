using System.Text.Json.Serialization;

namespace DesktopToDoList.Cli.Protocol;

/// <summary>
/// 错误载荷 DTO（spec §D / 决策 6）。
/// <para>
/// <b>稳定性约束</b>：<c>code</c> 给 agent 程序化分支，必须稳定、文档化、不随版本漂移
/// （决策 6 预留 <c>E_ID_NOT_FOUND</c> / <c>E_ID_AMBIGUOUS</c> / <c>E_NOT_OPEN</c> /
/// <c>E_NOT_RESOLVED</c> / <c>E_TEXT_TOO_LONG</c> 给下轮 <c>resolve</c> / <c>edit</c> /
/// <c>delete</c> 用）；<c>message</c> 人读，可微调措辞，不保证稳定。
/// </para>
/// </summary>
public sealed record ErrorPayload(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message);
