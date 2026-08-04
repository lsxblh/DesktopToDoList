using DesktopToDoList.Core.Model;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// 把 CLI 传入的 id 字符串解析成一条具体条目。支持完整 GUID 精确匹配与
/// 唯一前缀匹配（Guid 默认 36 字符，agent 复制前几位即可定位）。
/// <para>
/// 纯函数、无副作用，便于单元测试。校验顺序：空/空白 → <c>E_ARG_EMPTY</c>；
/// 合法 GUID 但不存在 → <c>E_ID_NOT_FOUND</c>；前缀命中多条 → <c>E_ID_AMBIGUOUS</c>；
/// 前缀无命中 → <c>E_ID_NOT_FOUND</c>；否则返回唯一命中项、errorCode 为 null。
/// </para>
/// </summary>
internal static class IdResolver
{
    public static Item? Resolve(IEnumerable<Item> items, string input, out string? errorCode)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            errorCode = "E_ARG_EMPTY";
            return null;
        }

        // 完整 GUID：精确匹配；不存在则直接 NOT_FOUND，不再落入前缀匹配（36 字符前缀恒等于全串，只会增加歧义噪音）。
        if (Guid.TryParse(input, out var exactId))
        {
            var exact = items.FirstOrDefault(i => i.Id == exactId);
            errorCode = exact is null ? "E_ID_NOT_FOUND" : null;
            return exact;
        }

        var matches = items
            .Where(i => i.Id.ToString().StartsWith(input, StringComparison.OrdinalIgnoreCase))
            .ToList();

        errorCode = matches.Count switch
        {
            0 => "E_ID_NOT_FOUND",
            1 => null,
            _ => "E_ID_AMBIGUOUS"
        };
        return matches.Count == 1 ? matches[0] : null;
    }
}
