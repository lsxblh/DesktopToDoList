using System.Text.Json.Serialization;
using DesktopToDoList.Core.Model;

namespace DesktopToDoList.Cli.Protocol;

/// <summary>
/// CLI 输出用的条目 DTO。把 Core 的 PascalCase 属性映射成 spec §D / 决策 5
/// 要求的 lowercase JSON 键（<c>id</c> / <c>text</c> / <c>status</c> / <c>order</c> / <c>resolvedAt</c> / <c>source</c>）。
/// <para>
/// <see cref="Status"/> 用 <c>string</c> 而非枚举，再手动 ToLowerInvariant 到
/// <c>"open"</c> / <c>"resolved"</c>——Core 的 <c>JsonStringEnumConverter</c> 会按 C# 名字
/// 输出 <c>"Open"</c>，与 spec 不符，而 CLI 不能改 Core 的序列化器（磁盘 schema 共享）。
/// </para>
/// <para>
/// <b>不复用 Core.Item 直接序列化</b>：Item 属性是 PascalCase（<c>Id</c> / <c>Text</c>），
/// 加 <c>JsonPropertyName</c> 会污染存储文件 schema；CLI 这一层独立投影最干净。
/// <c>source</c> 同 <c>status</c> 手动 ToLowerInvariant 到 <c>"manual"</c> / <c>"agent"</c>，
/// agent 据它判断哪些条目可删。
/// </para>
/// </summary>
public sealed record ItemDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("order")] double Order,
    [property: JsonPropertyName("resolvedAt")] DateTime? ResolvedAt,
    [property: JsonPropertyName("source")] string Source)
{
    public static ItemDto From(Item item) => new(
        item.Id,
        item.Text,
        item.Status.ToString().ToLowerInvariant(),
        item.Order,
        item.ResolvedAt,
        item.Source.ToString().ToLowerInvariant());
}
