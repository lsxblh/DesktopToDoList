using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Storage;
using Xunit;

namespace DesktopToDoList.Core.Tests;

public class JsonStateStoreTests : IDisposable
{
    private readonly string _path;

    public JsonStateStoreTests()
    {
        _path = Path.Combine(Path.GetTempPath(), $"todotest_{Guid.NewGuid():N}.json");
    }

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        var tmp = _path + ".tmp";
        if (File.Exists(tmp)) File.Delete(tmp);
    }

    [Fact]
    public void Load_MissingFile_ReturnsEmptyState()
    {
        var store = new JsonStateStore(_path);

        var state = store.Load();

        Assert.Empty(state.Items);
        Assert.NotNull(state.Settings);
        Assert.NotNull(state.Window);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsEmptyStateWithoutThrowing()
    {
        File.WriteAllText(_path, "{ this is not valid json ]");
        var store = new JsonStateStore(_path);

        var state = store.Load();

        Assert.Empty(state.Items);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsItems()
    {
        var store = new JsonStateStore(_path);
        var state = new AppState
        {
            Items =
            {
                new Item { Id = Guid.NewGuid(), Text = "条目一", Status = ItemStatus.Open, Order = -1 }
            }
        };

        store.Save(state);
        var loaded = store.Load();

        Assert.Single(loaded.Items);
        Assert.Equal("条目一", loaded.Items[0].Text);
        Assert.Equal(ItemStatus.Open, loaded.Items[0].Status);
        Assert.Equal(-1, loaded.Items[0].Order);
    }

    [Fact]
    public void Save_LeavesNoTempFileBehind()
    {
        var store = new JsonStateStore(_path);

        store.Save(new AppState());

        Assert.True(File.Exists(_path));
        Assert.False(File.Exists(_path + ".tmp"));
    }
}
