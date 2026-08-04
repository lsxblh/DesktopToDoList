using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Core.Model;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// id → 条目的解析规则（完整 GUID 精确 / 唯一前缀）。纯函数、零副作用。
/// </summary>
public class IdResolverTests
{
    private static Item Item(Guid id) => new() { Id = id, Text = id.ToString("D"), Status = ItemStatus.Open };

    [Fact]
    public void Resolve_ExactGuid_ReturnsMatchingItem()
    {
        var id = Guid.NewGuid();
        var items = new[] { Item(Guid.NewGuid()), Item(id), Item(Guid.NewGuid()) };

        var result = IdResolver.Resolve(items, id.ToString("D"), out var error);

        Assert.NotNull(result);
        Assert.Equal(id, result!.Id);
        Assert.Null(error);
    }

    [Fact]
    public void Resolve_UniquePrefix_ReturnsMatchingItem()
    {
        var target = Guid.NewGuid();
        var items = new[] { Item(target), Item(Guid.NewGuid()), Item(Guid.NewGuid()) };

        var result = IdResolver.Resolve(items, target.ToString("N")[..8], out var error);

        Assert.NotNull(result);
        Assert.Equal(target, result!.Id);
        Assert.Null(error);
    }

    [Fact]
    public void Resolve_Prefix_IsCaseInsensitive()
    {
        var target = Guid.NewGuid();
        var items = new[] { Item(target) };
        var prefix = target.ToString("N")[..6];

        var upper = IdResolver.Resolve(items, prefix.ToUpperInvariant(), out _);
        var lower = IdResolver.Resolve(items, prefix.ToLowerInvariant(), out _);

        Assert.Equal(target, upper!.Id);
        Assert.Equal(target, lower!.Id);
    }

    [Fact]
    public void Resolve_AmbiguousPrefix_ReturnsAmbiguous()
    {
        // 两个 id 前 8 位相同 → 短前缀命中多条 → E_ID_AMBIGUOUS（spec §E 预留码转正）。
        var a = new Guid("AAAAAAAA-0000-0000-0000-000000000001");
        var b = new Guid("AAAAAAAA-0000-0000-0000-000000000002");
        var items = new[] { Item(a), Item(b) };

        var result = IdResolver.Resolve(items, "aaaa", out var error);

        Assert.Null(result);
        Assert.Equal("E_ID_AMBIGUOUS", error);
    }

    [Fact]
    public void Resolve_NoMatch_ReturnsNotFound()
    {
        var items = new[] { Item(Guid.NewGuid()) };

        var result = IdResolver.Resolve(items, "zzzz", out var error);

        Assert.Null(result);
        Assert.Equal("E_ID_NOT_FOUND", error);
    }

    [Fact]
    public void Resolve_ExactGuidNotPresent_ReturnsNotFound()
    {
        // 输入是完整 GUID 但不存在：直接 NOT_FOUND，不落入前缀匹配（36 字符前缀恒等于全串）。
        var items = new[] { Item(Guid.NewGuid()) };

        var result = IdResolver.Resolve(items, Guid.NewGuid().ToString("D"), out var error);

        Assert.Null(result);
        Assert.Equal("E_ID_NOT_FOUND", error);
    }

    [Fact]
    public void Resolve_EmptyOrWhitespace_ReturnsArgEmpty()
    {
        var items = new[] { Item(Guid.NewGuid()) };

        var result = IdResolver.Resolve(items, "", out var error);
        var resultWs = IdResolver.Resolve(items, "   ", out var errorWs);

        Assert.Null(result);
        Assert.Equal("E_ARG_EMPTY", error);
        Assert.Null(resultWs);
        Assert.Equal("E_ARG_EMPTY", errorWs);
    }
}
