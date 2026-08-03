using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopToDoList.Core.Storage;

/// <summary>
/// 共享的 JSON 序列化选项。Core 内的 <see cref="JsonStateStore"/> 与 CLI 命令都从这里取，
/// 保证读盘 / 写盘 / CLI 输出的字节级一致（agent 解析的 schema 与磁盘上的 schema 对齐）。
/// </summary>
public static class CoreJson
{
    /// <summary>
    /// 缩进输出 + 枚举按字符串序列化 + 非 ASCII 字符保持原样（<c>UnsafeRelaxedJsonEscaping</c>）。
    /// <para>
    /// <b>关于 encoder 选 unsafe-relaxed</b>：默认 encoder 会把中文 / Emoji 等非 ASCII
    /// 转义成 <c>\uXXXX</c>，CLI 用户在终端看会"乱码"（看到 <c>查</c> 而不是
    /// <c>查</c>）。改 unsafe-relaxed 后，写出去的 JSON 字符串里中文按 UTF-8 字面
    /// 落地——纯 JSON 解析语义不变（旧 / 新格式都能解析出同一字符串），CLI 终端显示
    /// 中文不丢字，磁盘文件人类可读。这是 forward-only 的 schema 微调，不是破坏性变更。
    /// </para>
    /// <para>
    /// 改这里会同时影响 JsonStateStore 写盘格式与 CLI 输出——已写入的旧数据（带
    /// <c>\uXXXX</c>）仍可读，新数据写为更可读的中文字面。Agent 解析不受影响。
    /// </para>
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };
}
