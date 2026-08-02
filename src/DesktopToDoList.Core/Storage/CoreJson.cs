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
    /// 缩进输出 + 枚举按字符串序列化。改这里会同时影响 JsonStateStore 写盘格式与 CLI 输出，
    /// 故改前需走 schema 变更流程（agent 已写解析代码，改完会破坏下游）。
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
}
