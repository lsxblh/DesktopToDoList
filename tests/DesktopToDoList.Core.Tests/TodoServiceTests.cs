using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;
using DesktopToDoList.Core.Tests.Fakes;
using Xunit;

namespace DesktopToDoList.Core.Tests;

public class TodoServiceTests
{
    private static TodoService NewService(out FakeStateStore store, AppState? initial = null)
    {
        store = new FakeStateStore(initial);
        return new TodoService(store);
    }

    [Fact]
    public void AddItem_EmptyText_DoesNotAdd()
    {
        var service = NewService(out var store);

        var result = service.AddItem("");

        Assert.Null(result);
        Assert.Empty(service.OpenItems);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void AddItem_WhitespaceText_DoesNotAdd()
    {
        var service = NewService(out var store);

        var result = service.AddItem("   ");

        Assert.Null(result);
        Assert.Empty(service.OpenItems);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void AddItem_NewItem_GoesToTop()
    {
        var service = NewService(out _);

        service.AddItem("第一条");
        service.AddItem("第二条");
        service.AddItem("第三条");

        var open = service.OpenItems;
        Assert.Equal(new[] { "第三条", "第二条", "第一条" }, open.Select(i => i.Text));
    }

    [Fact]
    public void AddItem_PersistsViaStore()
    {
        var service = NewService(out var store);

        service.AddItem("记一条");

        Assert.Equal(1, store.SaveCount);
        Assert.NotNull(store.LastSaved);
        Assert.Single(store.LastSaved!.Items);
        Assert.Equal("记一条", store.LastSaved.Items[0].Text);
    }

    [Fact]
    public void AddItem_LongText_StoredIntact()
    {
        var service = NewService(out _);
        var longText = new string('学', 500) + " 一句很长的学习方向";

        var item = service.AddItem(longText);

        Assert.NotNull(item);
        Assert.Equal(longText, item!.Text);
    }

    [Fact]
    public void Load_RebuildsStateFromStore()
    {
        var initial = new AppState
        {
            Items =
            {
                new Item { Id = Guid.NewGuid(), Text = "旧条目A", Status = ItemStatus.Open, Order = 1 },
                new Item { Id = Guid.NewGuid(), Text = "旧条目B", Status = ItemStatus.Open, Order = 0 }
            }
        };
        var service = NewService(out _, initial);

        service.Load();

        Assert.Equal(new[] { "旧条目B", "旧条目A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void AddItem_AfterLoad_StillGoesToTop()
    {
        var initial = new AppState
        {
            Items = { new Item { Id = Guid.NewGuid(), Text = "已有", Status = ItemStatus.Open, Order = 0 } }
        };
        var service = NewService(out _, initial);
        service.Load();

        service.AddItem("新条目");

        Assert.Equal("新条目", service.OpenItems[0].Text);
    }

    [Fact]
    public void Save_DelegatesToStore()
    {
        var service = NewService(out var store);

        service.Save();

        Assert.Equal(1, store.SaveCount);
    }

    // ---- T3 桌面小组件：位置持久化、设置尺寸 vs 临时尺寸 ----

    [Fact]
    public void SavePosition_PersistsCoordinatesViaStore()
    {
        var service = NewService(out var store);

        service.SavePosition(120.5, 340.0);

        Assert.Equal(1, store.SaveCount);
        Assert.Equal(120.5, store.LastSaved!.Window.X);
        Assert.Equal(340.0, store.LastSaved.Window.Y);
    }

    [Fact]
    public void Position_RestoredAfterLoad()
    {
        var initial = new AppState
        {
            Window = new WindowState { X = 88.0, Y = 200.0 }
        };
        var service = NewService(out _, initial);

        service.Load();

        Assert.Equal(88.0, service.WindowX);
        Assert.Equal(200.0, service.WindowY);
    }

    [Fact]
    public void WindowPosition_NullWhenNeverSet()
    {
        var service = NewService(out _);

        Assert.Null(service.WindowX);
        Assert.Null(service.WindowY);
    }

    [Fact]
    public void SavePosition_DoesNotAffectSettledSize()
    {
        var service = NewService(out var store);

        service.SavePosition(10.0, 20.0);

        // 设置尺寸未被拖动位置污染，仍回落到出厂默认。
        Assert.Null(store.LastSaved!.Window.Width);
        Assert.Null(store.LastSaved.Window.Height);
        Assert.Equal(WidgetDefaults.Width, service.SettledWidth);
        Assert.Equal(WidgetDefaults.Height, service.SettledHeight);
    }

    [Fact]
    public void SettledSize_FallsBackToDefaultsWhenNeverSet()
    {
        var service = NewService(out _);

        Assert.Equal(WidgetDefaults.Width, service.SettledWidth);
        Assert.Equal(WidgetDefaults.Height, service.SettledHeight);
    }

    [Fact]
    public void SettledSize_ReadsPersistedSettingWhenPresent()
    {
        var initial = new AppState
        {
            Window = new WindowState { Width = 500.0, Height = 700.0 }
        };
        var service = NewService(out _, initial);

        service.Load();

        Assert.Equal(500.0, service.SettledWidth);
        Assert.Equal(700.0, service.SettledHeight);
    }
}
