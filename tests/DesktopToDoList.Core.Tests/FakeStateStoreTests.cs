using DesktopToDoList.Core.Tests.Fakes;
using Xunit;

namespace DesktopToDoList.Core.Tests;

/// <summary>
/// T1 新加 <see cref="Fakes.FakeStateStore"/> 失败注入属性（ReadFailure / WriteFailure）的
/// 行为契约：非 null 时每次对应调用都抛，置回 null 恢复。CLI 测 <c>E_IO_READ</c> /
/// <c>E_IO_WRITE</c> 错误映射靠这两个属性（见 T2 验收）。
/// </summary>
public class FakeStateStoreTests
{
    [Fact]
    public void DefaultState_DoesNotThrow()
    {
        var store = new Fakes.FakeStateStore();

        var loaded = store.Load();
        store.Save(new()); // 不抛即过。

        Assert.NotNull(loaded);
    }

    [Fact]
    public void ReadFailure_NonNull_LoadThrows()
    {
        var expected = new IOException("disk gone");
        var store = new Fakes.FakeStateStore { ReadFailure = () => expected };

        var thrown = Assert.Throws<IOException>(() => store.Load());
        Assert.Same(expected, thrown);
    }

    [Fact]
    public void WriteFailure_NonNull_SaveThrows()
    {
        var expected = new UnauthorizedAccessException("readonly");
        var store = new Fakes.FakeStateStore { WriteFailure = () => expected };

        var thrown = Assert.Throws<UnauthorizedAccessException>(() => store.Save(new()));
        Assert.Same(expected, thrown);
    }

    [Fact]
    public void ReadFailure_PersistentUntilReset()
    {
        var store = new Fakes.FakeStateStore { ReadFailure = () => new IOException("x") };

        Assert.Throws<IOException>(() => store.Load());
        Assert.Throws<IOException>(() => store.Load()); // 第二次仍抛 = 持续失败
        Assert.Equal(0, store.SaveCount);

        store.ReadFailure = null;
        var loaded = store.Load(); // 显式置回 null 后恢复
        Assert.NotNull(loaded);
    }

    [Fact]
    public void WriteFailure_PersistentUntilReset()
    {
        var store = new Fakes.FakeStateStore { WriteFailure = () => new IOException("x") };

        Assert.Throws<IOException>(() => store.Save(new()));
        Assert.Throws<IOException>(() => store.Save(new()));
        Assert.Equal(0, store.SaveCount); // SaveCount 计数前就抛，不应加

        store.WriteFailure = null;
        store.Save(new());
        Assert.Equal(1, store.SaveCount);
    }
}
