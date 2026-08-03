using System.Text.Json;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Cli.Protocol;

/// <summary>
/// 把命令结果序列化为 spec §D 的统一外壳：<c>{"ok": true, "data": ...}</c> 或
/// <c>{"ok": false, "error": {"code": "E_X", "message": "..."}}</c>。
/// <para>
/// <b>匿名类型构造外壳</b>：<c>new { ok = true, data = ... }</c> 天然给出
/// lowercase 键（<c>ok</c> / <c>data</c> / <c>error</c>），不必为外壳专门写 DTO。
/// 嵌套数据（<see cref="ItemDto"/>）和错误体（<see cref="ErrorPayload"/>）走
/// 显式 <c>JsonPropertyName</c>，因为其键需要稳定且具语义。
/// </para>
/// <para>
/// <b>复用 <see cref="CoreJson.Options"/></b>（spec 决策 F / 审查补 2b）：CLI 不
/// 自造 <c>JsonSerializerOptions</c>，保证缩进 / 枚举策略与磁盘文件一致。
/// </para>
/// </summary>
internal static class ResponseWriter
{
    /// <summary>成功响应。data 是命令 payload（add = 单 Item / list = Item 数组 / ...）。</summary>
    public static void WriteOk(TextWriter writer, object data)
    {
        var payload = new { ok = true, data };
        writer.WriteLine(JsonSerializer.Serialize(payload, CoreJson.Options));
    }

    /// <summary>错误响应，到 stderr。code 走稳定枚举、message 人读。</summary>
    public static void WriteError(TextWriter writer, string code, string message)
    {
        var payload = new { ok = false, error = new { code, message } };
        writer.WriteLine(JsonSerializer.Serialize(payload, CoreJson.Options));
    }
}
