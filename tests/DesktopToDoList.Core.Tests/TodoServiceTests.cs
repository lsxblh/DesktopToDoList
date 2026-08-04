using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;
using DesktopToDoList.Core.Tests.Fakes;
using Xunit;

namespace DesktopToDoList.Core.Tests;

public class TodoServiceTests
{
    private static TodoService NewService(out FakeStateStore store, AppState? initial = null)
        => NewService(out store, out _, initial);

    private static TodoService NewService(out FakeStateStore store, out FakeAutostartManager autostart, AppState? initial = null)
    {
        store = new FakeStateStore(initial);
        autostart = new FakeAutostartManager();
        return new TodoService(store, autostart);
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

    // ---- T4 勾选归档 + 恢复 ----

    [Fact]
    public void ResolveItem_MovesItemOutOfOpenList()
    {
        var service = NewService(out _);
        var item = service.AddItem("搞懂 async")!;

        service.ResolveItem(item.Id);

        Assert.Empty(service.OpenItems);
        Assert.Single(service.ResolvedItems);
        Assert.Equal("搞懂 async", service.ResolvedItems[0].Text);
    }

    [Fact]
    public void ResolveItem_SetsResolvedStatusAndTimestamp()
    {
        var service = NewService(out _);
        var item = service.AddItem("搞懂 span")!;

        service.ResolveItem(item.Id);

        var resolved = service.ResolvedItems[0];
        Assert.Equal(ItemStatus.Resolved, resolved.Status);
        Assert.NotNull(resolved.ResolvedAt);
    }

    [Fact]
    public void ResolveItem_PersistsViaStore()
    {
        var service = NewService(out var store);
        var item = service.AddItem("记一条")!;
        var savesBefore = store.SaveCount;

        service.ResolveItem(item.Id);

        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.Equal(ItemStatus.Resolved, store.LastSaved!.Items.Single().Status);
    }

    [Fact]
    public void ResolveItem_UnknownId_NoOpAndNoSave()
    {
        var service = NewService(out var store);
        service.AddItem("在列表里");
        var savesBefore = store.SaveCount;

        service.ResolveItem(Guid.NewGuid());

        Assert.Single(service.OpenItems);
        Assert.Equal(savesBefore, store.SaveCount);
    }

    [Fact]
    public void RestoreItem_MovesItemBackToOpenList()
    {
        var service = NewService(out _);
        var item = service.AddItem("误勾了")!;
        service.ResolveItem(item.Id);

        service.RestoreItem(item.Id);

        Assert.Empty(service.ResolvedItems);
        Assert.Single(service.OpenItems);
        Assert.Equal("误勾了", service.OpenItems[0].Text);
    }

    [Fact]
    public void RestoreItem_ClearsStatusAndTimestamp()
    {
        var service = NewService(out _);
        var item = service.AddItem("反悔")!;
        service.ResolveItem(item.Id);

        service.RestoreItem(item.Id);

        var restored = service.OpenItems[0];
        Assert.Equal(ItemStatus.Open, restored.Status);
        Assert.Null(restored.ResolvedAt);
    }

    [Fact]
    public void RestoreItem_GoesToTopOfOpenList()
    {
        var service = NewService(out _);
        service.AddItem("A");
        service.AddItem("B");
        var toResolve = service.AddItem("C")!; // 当前顶部
        service.ResolveItem(toResolve.Id);
        // 此刻未解决列表为 B, A（C 已归档）

        service.RestoreItem(toResolve.Id);

        // 恢复后 C 回到顶部（见工单决策：回到顶部）。
        Assert.Equal(new[] { "C", "B", "A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void RestoreItem_PersistsViaStore()
    {
        var service = NewService(out var store);
        var item = service.AddItem("持久化")!;
        service.ResolveItem(item.Id);
        var savesBefore = store.SaveCount;

        service.RestoreItem(item.Id);

        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.Equal(ItemStatus.Open, store.LastSaved!.Items.Single().Status);
    }

    [Fact]
    public void ResolvedItems_OrderedByResolvedAtDescending()
    {
        var older = new DateTime(2026, 1, 1, 10, 0, 0);
        var newer = new DateTime(2026, 1, 2, 10, 0, 0);
        var initial = new AppState
        {
            Items =
            {
                new Item { Id = Guid.NewGuid(), Text = "先解决的", Status = ItemStatus.Resolved, ResolvedAt = older },
                new Item { Id = Guid.NewGuid(), Text = "后解决的", Status = ItemStatus.Resolved, ResolvedAt = newer }
            }
        };
        var service = NewService(out _, initial);
        service.Load();

        // 最近解决的在最上。
        Assert.Equal(new[] { "后解决的", "先解决的" }, service.ResolvedItems.Select(i => i.Text));
    }

    [Fact]
    public void AddItem_AfterResolve_StillGoesToTop()
    {
        var service = NewService(out _);
        service.AddItem("A");
        var b = service.AddItem("B")!;
        service.ResolveItem(b.Id); // 归档一条，但它仍在 _state.Items 里参与 minOrder

        service.AddItem("C");

        // 新条目须落在未解决列表顶部，不受已归档条目的次序值干扰。
        Assert.Equal(new[] { "C", "A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void ResolveItem_AlreadyResolved_NoOpAndNoSave()
    {
        var service = NewService(out var store);
        var item = service.AddItem("只此一条")!;
        service.ResolveItem(item.Id);
        var savesBefore = store.SaveCount;

        service.ResolveItem(item.Id); // 已是已解决，重复勾选

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Single(service.ResolvedItems);
    }

    [Fact]
    public void RestoreItem_NotResolved_NoOpAndNoSave()
    {
        var service = NewService(out var store);
        var item = service.AddItem("未解决的")!;
        var savesBefore = store.SaveCount;

        service.RestoreItem(item.Id); // 本就未解决，无从恢复

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Single(service.OpenItems);
    }

    // ---- T5 就地编辑条目文本 ----

    [Fact]
    public void EditItem_UpdatesTextAndPersists()
    {
        var service = NewService(out var store);
        var item = service.AddItem("原文本")!;
        var savesBefore = store.SaveCount;

        var result = service.EditItem(item.Id, "改后的文本");

        Assert.True(result);
        Assert.Equal("改后的文本", service.OpenItems[0].Text);
        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.Equal("改后的文本", store.LastSaved!.Items.Single().Text);
    }

    [Fact]
    public void EditItem_EmptyText_RejectedAndNoSave()
    {
        var service = NewService(out var store);
        var item = service.AddItem("原文本")!;
        var savesBefore = store.SaveCount;

        var result = service.EditItem(item.Id, "");

        Assert.False(result);
        Assert.Equal("原文本", service.OpenItems[0].Text);
        Assert.Equal(savesBefore, store.SaveCount);
    }

    [Fact]
    public void EditItem_WhitespaceText_RejectedAndNoSave()
    {
        var service = NewService(out var store);
        var item = service.AddItem("原文本")!;
        var savesBefore = store.SaveCount;

        var result = service.EditItem(item.Id, "   ");

        Assert.False(result);
        Assert.Equal("原文本", service.OpenItems[0].Text);
        Assert.Equal(savesBefore, store.SaveCount);
    }

    [Fact]
    public void EditItem_UnknownId_RejectedAndNoSave()
    {
        var service = NewService(out var store);
        service.AddItem("在列表里");
        var savesBefore = store.SaveCount;

        var result = service.EditItem(Guid.NewGuid(), "新文本");

        Assert.False(result);
        Assert.Equal(savesBefore, store.SaveCount);
    }

    [Fact]
    public void EditItem_DoesNotChangeStatusOrOrder()
    {
        var service = NewService(out _);
        service.AddItem("A");
        var b = service.AddItem("B")!; // 当前顶部
        var orderBefore = b.Order;

        service.EditItem(b.Id, "B 改");

        var edited = service.OpenItems[0];
        Assert.Equal("B 改", edited.Text);
        Assert.Equal(ItemStatus.Open, edited.Status);
        Assert.Equal(orderBefore, edited.Order);
        // 次序未变：编辑后仍在顶部，列表次序不乱。
        Assert.Equal(new[] { "B 改", "A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void EditItem_ResolvedItem_CanEditWithoutRestoring()
    {
        var service = NewService(out _);
        var item = service.AddItem("归档前")!;
        service.ResolveItem(item.Id);

        var result = service.EditItem(item.Id, "归档后改文本");

        Assert.True(result);
        // 编辑不改状态：条目仍在归档区，未被拉回未解决列表。
        Assert.Empty(service.OpenItems);
        Assert.Equal("归档后改文本", service.ResolvedItems[0].Text);
        Assert.Equal(ItemStatus.Resolved, service.ResolvedItems[0].Status);
    }

    [Fact]
    public void EditItem_UnchangedText_NoSave()
    {
        var service = NewService(out var store);
        var item = service.AddItem("原样")!;
        var savesBefore = store.SaveCount;

        // 文本与原文相同（如误入编辑后原样失焦）：视为成功但不落盘。
        var result = service.EditItem(item.Id, "原样");

        Assert.True(result);
        Assert.Equal(savesBefore, store.SaveCount);
    }

    // ---- T6 拖拽排序 ----

    [Fact]
    public void MoveItem_ReordersToTarget()
    {
        var service = NewService(out _);
        service.AddItem("A");
        service.AddItem("B");
        var c = service.AddItem("C")!;
        // 未解决列表当前为 C, B, A（新增进顶部）。

        // 把顶部的 C 移到最后（索引 2）。
        service.MoveItem(c.Id, 2);

        Assert.Equal(new[] { "B", "A", "C" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_ToTop_ReordersToFront()
    {
        var service = NewService(out _);
        var a = service.AddItem("A")!;
        service.AddItem("B");
        service.AddItem("C");
        // 列表为 C, B, A；把底部的 A 拖到顶部（索引 0）。

        service.MoveItem(a.Id, 0);

        Assert.Equal(new[] { "A", "C", "B" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_OrderSurvivesReload()
    {
        var service = NewService(out var store);
        service.AddItem("A");
        service.AddItem("B");
        var c = service.AddItem("C")!;
        var savesBefore = store.SaveCount;

        service.MoveItem(c.Id, 2); // -> B, A, C

        // 重排落盘一次，且重启（用持久化后的状态新建服务并加载）后次序原样恢复。
        Assert.Equal(savesBefore + 1, store.SaveCount);
        var reloaded = new TodoService(new FakeStateStore(store.LastSaved), new FakeAutostartManager());
        reloaded.Load();
        Assert.Equal(new[] { "B", "A", "C" }, reloaded.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_ThenAddItem_StillGoesToTop()
    {
        var service = NewService(out _);
        service.AddItem("A");
        service.AddItem("B");
        var c = service.AddItem("C")!;
        service.MoveItem(c.Id, 2); // 重排为 B, A, C

        service.AddItem("D");

        // 即使拖过序，新增仍进顶部，行为稳定可预测。
        Assert.Equal(new[] { "D", "B", "A", "C" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_SameIndex_NoSave()
    {
        var service = NewService(out var store);
        service.AddItem("A");
        var b = service.AddItem("B")!; // 顶部，索引 0
        var savesBefore = store.SaveCount;

        service.MoveItem(b.Id, 0); // 移到它已在的位置

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Equal(new[] { "B", "A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_IndexPastEnd_ClampsToBottom()
    {
        var service = NewService(out _);
        service.AddItem("A");
        service.AddItem("B");
        var c = service.AddItem("C")!;
        // 列表为 C, B, A；拖到列表末尾之后（索引 == 数量），应夹到末尾。

        service.MoveItem(c.Id, 3);

        Assert.Equal(new[] { "B", "A", "C" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_UnknownId_NoOpAndNoSave()
    {
        var service = NewService(out var store);
        service.AddItem("A");
        service.AddItem("B");
        var savesBefore = store.SaveCount;

        service.MoveItem(Guid.NewGuid(), 0);

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Equal(new[] { "B", "A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void MoveItem_ResolvedItem_NoOpAndNoSave()
    {
        var service = NewService(out var store);
        service.AddItem("A");
        var b = service.AddItem("B")!;
        service.ResolveItem(b.Id); // B 进归档，不在未解决列表
        var savesBefore = store.SaveCount;

        service.MoveItem(b.Id, 0); // 试图重排一个已归档条目

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Single(service.ResolvedItems);
        Assert.Equal(new[] { "A" }, service.OpenItems.Select(i => i.Text));
    }

    // ---- T7 删除 + 撤销 ----
    // 落盘决策：即删即落盘 + 内存撤销。整份状态单文件保存，无法「延迟到撤销超时才落盘」
    // （撤销窗口内任何其他操作都会 Save 整份 state）。DeleteItem 立即移除并落盘、返回被删条目；
    // UndoDelete 把条目原样加回并落盘（Status/Order/ResolvedAt 都在对象上，自然落回原区原位）。
    // 超时是纯 UI 职责（丢弃内存引用、隐藏提示条），不碰服务层，故无对应测试。

    [Fact]
    public void DeleteItem_OpenItem_RemovesAndReturnsIt()
    {
        var service = NewService(out _);
        service.AddItem("留下");
        var target = service.AddItem("删掉")!;

        var deleted = service.DeleteItem(target.Id);

        Assert.NotNull(deleted);
        Assert.Equal("删掉", deleted!.Text);
        Assert.Equal(new[] { "留下" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void DeleteItem_ResolvedItem_RemovesFromArchive()
    {
        var service = NewService(out _);
        var target = service.AddItem("归档后删")!;
        service.ResolveItem(target.Id);

        var deleted = service.DeleteItem(target.Id);

        Assert.NotNull(deleted);
        Assert.Empty(service.ResolvedItems);
        Assert.Empty(service.OpenItems);
    }

    [Fact]
    public void DeleteItem_PersistsViaStore()
    {
        var service = NewService(out var store);
        var target = service.AddItem("要删")!;
        var savesBefore = store.SaveCount;

        service.DeleteItem(target.Id);

        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.Empty(store.LastSaved!.Items);
    }

    [Fact]
    public void DeleteItem_UnknownId_ReturnsNullAndNoSave()
    {
        var service = NewService(out var store);
        service.AddItem("在列表里");
        var savesBefore = store.SaveCount;

        var deleted = service.DeleteItem(Guid.NewGuid());

        Assert.Null(deleted);
        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Single(service.OpenItems);
    }

    [Fact]
    public void UndoDelete_RestoresOpenItemToOriginalPosition()
    {
        var service = NewService(out _);
        service.AddItem("A");
        var b = service.AddItem("B")!;
        service.AddItem("C");
        // 未解决列表为 C, B, A（新增进顶部）。删掉中间的 B。
        var deleted = service.DeleteItem(b.Id)!;
        Assert.Equal(new[] { "C", "A" }, service.OpenItems.Select(i => i.Text));

        service.UndoDelete(deleted);

        // B 的次序值原样保留，撤销后落回原来的中间位置。
        Assert.Equal(new[] { "C", "B", "A" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void UndoDelete_RestoresResolvedItemToArchive()
    {
        var service = NewService(out _);
        var target = service.AddItem("归档条目")!;
        service.ResolveItem(target.Id);
        var deleted = service.DeleteItem(target.Id)!;

        service.UndoDelete(deleted);

        // 撤销后回到归档区、仍为已解决，不被拉回未解决列表。
        Assert.Empty(service.OpenItems);
        Assert.Single(service.ResolvedItems);
        Assert.Equal(ItemStatus.Resolved, service.ResolvedItems[0].Status);
        Assert.Equal("归档条目", service.ResolvedItems[0].Text);
    }

    [Fact]
    public void UndoDelete_PersistsViaStore()
    {
        var service = NewService(out var store);
        var target = service.AddItem("删了又撤")!;
        service.DeleteItem(target.Id);
        var savesBefore = store.SaveCount;

        service.UndoDelete(target);

        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.Single(store.LastSaved!.Items);
        Assert.Equal("删了又撤", store.LastSaved.Items.Single().Text);
    }

    // ---- T8 开机自启 ----
    // 自启走注入接口 IAutostartManager（fake 记 Enable/Disable 调用），服务层只读写设置模型的
    // Autostart / AutostartInformed 并在恰当时机调接口。默认开启（US 27）；SetAutostart 为用户
    // 显式切换；InitializeAutostart 是首启闸门，仅首次写注册表 + 告知一次（US 29）。

    [Fact]
    public void Autostart_DefaultsToEnabled()
    {
        var service = NewService(out _);

        // 全新状态：默认开机自启（US 27，规格「默认开启」）。
        Assert.True(service.AutostartEnabled);
    }

    [Fact]
    public void SetAutostart_Disable_CallsManagerAndPersists()
    {
        var service = NewService(out var store, out var autostart);
        var savesBefore = store.SaveCount;

        service.SetAutostart(false);

        Assert.False(service.AutostartEnabled);
        Assert.Equal(1, autostart.DisableCount);
        Assert.Equal(0, autostart.EnableCount);
        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.False(store.LastSaved!.Settings.Autostart);
    }

    [Fact]
    public void SetAutostart_Enable_CallsManagerAndPersists()
    {
        // 从「已关闭」的持久状态起，用户重新打开自启。
        var initial = new AppState();
        initial.Settings.Autostart = false;
        var service = NewService(out var store, out var autostart, initial);
        service.Load();

        service.SetAutostart(true);

        Assert.True(service.AutostartEnabled);
        Assert.Equal(1, autostart.EnableCount);
        Assert.Equal(1, store.SaveCount);
        Assert.True(store.LastSaved!.Settings.Autostart);
    }

    [Fact]
    public void SetAutostart_SameValue_NoOpAndNoSave()
    {
        // 默认已是开启，再设为开启应短路：不重复调接口、不落盘。
        var service = NewService(out var store, out var autostart);
        var savesBefore = store.SaveCount;

        service.SetAutostart(true);

        Assert.Equal(0, autostart.EnableCount);
        Assert.Equal(0, autostart.DisableCount);
        Assert.Equal(savesBefore, store.SaveCount);
    }

    [Fact]
    public void InitializeAutostart_FirstRun_WritesEnablesInformsAndPersists()
    {
        var service = NewService(out var store, out var autostart);

        var shouldInform = service.InitializeAutostart();

        // 首启且默认开启：写注册表、返回 true 供 UI 告知一次、置 informed 并落盘。
        Assert.True(shouldInform);
        Assert.Equal(1, autostart.EnableCount);
        Assert.True(store.LastSaved!.Settings.AutostartInformed);
        Assert.Equal(1, store.SaveCount);
    }

    [Fact]
    public void InitializeAutostart_AlreadyInformed_NoOpAndNoInform()
    {
        // 已告知过（如第二次启动）：不再碰注册表、不落盘、不告知。
        var initial = new AppState();
        initial.Settings.AutostartInformed = true;
        var service = NewService(out var store, out var autostart, initial);
        service.Load();

        var shouldInform = service.InitializeAutostart();

        Assert.False(shouldInform);
        Assert.Equal(0, autostart.EnableCount);
        Assert.Equal(0, autostart.DisableCount);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void InitializeAutostart_FirstRunButDisabled_RemovesAndDoesNotInform()
    {
        // 首启但设置为关闭（理论上首版默认开启，此处覆盖 Autostart=false 的分支）：
        // 与注册表对齐（Disable）、置 informed、落盘，但不弹告知（未写入自启项）。
        var initial = new AppState();
        initial.Settings.Autostart = false;
        var service = NewService(out var store, out var autostart, initial);
        service.Load();

        var shouldInform = service.InitializeAutostart();

        Assert.False(shouldInform);
        Assert.Equal(1, autostart.DisableCount);
        Assert.True(store.LastSaved!.Settings.AutostartInformed);
        Assert.Equal(1, store.SaveCount);
    }

    [Fact]
    public void InitializeAutostart_EnableFails_DoesNotLockInformedAndRetries()
    {
        // Enable 写入失败（如拿不到可执行文件路径）：不谎报已开启、不锁 informed、不落盘，
        // 首启闸门保持开着，下次启动会重试。
        var store = new FakeStateStore();
        var autostart = new FakeAutostartManager(enableSucceeds: false);
        var service = new TodoService(store, autostart);

        var shouldInform = service.InitializeAutostart();

        Assert.False(shouldInform);
        Assert.Equal(1, autostart.EnableCount);
        Assert.Equal(0, store.SaveCount);
        // 再次启动仍视为首启（informed 未锁），会再次尝试。
        Assert.False(service.InitializeAutostart());
        Assert.Equal(2, autostart.EnableCount);
    }

    // ---- T9 归档区自动清理（保留最近 N 条） ----
    // 启动时清理一遍：归档条目超过 ArchiveDefaults.MaxArchived 条时，按 ResolvedAt 降序只留
    // 最近的 N 条、永久删除更旧的（不可撤销，用户没在看，弹撤销无意义）。未超则 no-op 不落盘；
    // 只动归档条目，不碰未解决条目。触发时机是纯 UI/启动职责（App 在 Load 后显式调用）。

    // 造 count 条已归档条目，ResolvedAt 依次递增（i 越大解决得越晚、越"新"）。
    private static AppState ArchiveOf(int count)
    {
        var state = new AppState();
        var baseTime = new DateTime(2026, 1, 1, 0, 0, 0);
        for (var i = 0; i < count; i++)
        {
            state.Items.Add(new Item
            {
                Id = Guid.NewGuid(),
                Text = $"归档{i}",
                Status = ItemStatus.Resolved,
                ResolvedAt = baseTime.AddMinutes(i)
            });
        }

        return state;
    }

    [Fact]
    public void PruneArchive_OverLimit_KeepsMostRecentNAndDeletesOlder()
    {
        // 上限 + 5 条：清理后应剩恰好 N 条，且删掉的是最旧的（ResolvedAt 最小的那几条）。
        var service = NewService(out _, ArchiveOf(ArchiveDefaults.MaxArchived + 5));
        service.Load();

        service.PruneArchive();

        var kept = service.ResolvedItems;
        Assert.Equal(ArchiveDefaults.MaxArchived, kept.Count);
        // 删掉的是 归档0..归档4（最旧 5 条），留下的都是较新的。
        Assert.DoesNotContain(kept, i => i.Text == "归档0");
        Assert.DoesNotContain(kept, i => i.Text == "归档4");
        Assert.Contains(kept, i => i.Text == "归档5");
        Assert.Contains(kept, i => i.Text == $"归档{ArchiveDefaults.MaxArchived + 4}");
    }

    [Fact]
    public void PruneArchive_OverLimit_Persists()
    {
        var service = NewService(out var store, ArchiveOf(ArchiveDefaults.MaxArchived + 3));
        service.Load();
        var savesBefore = store.SaveCount;

        service.PruneArchive();

        Assert.Equal(savesBefore + 1, store.SaveCount);
        Assert.Equal(ArchiveDefaults.MaxArchived, store.LastSaved!.Items.Count);
    }

    [Fact]
    public void PruneArchive_ExactlyAtLimit_NoOpAndNoSave()
    {
        var service = NewService(out var store, ArchiveOf(ArchiveDefaults.MaxArchived));
        service.Load();
        var savesBefore = store.SaveCount;

        service.PruneArchive();

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Equal(ArchiveDefaults.MaxArchived, service.ResolvedItems.Count);
    }

    [Fact]
    public void PruneArchive_UnderLimit_NoOpAndNoSave()
    {
        var service = NewService(out var store, ArchiveOf(3));
        service.Load();
        var savesBefore = store.SaveCount;

        service.PruneArchive();

        Assert.Equal(savesBefore, store.SaveCount);
        Assert.Equal(3, service.ResolvedItems.Count);
    }

    [Fact]
    public void PruneArchive_DoesNotTouchOpenItems()
    {
        // 归档超限、同时有一批未解决条目：清理只删旧归档，未解决条目一条不动。
        var state = ArchiveOf(ArchiveDefaults.MaxArchived + 5);
        for (var i = 0; i < 4; i++)
        {
            state.Items.Add(new Item
            {
                Id = Guid.NewGuid(),
                Text = $"未解决{i}",
                Status = ItemStatus.Open,
                Order = i
            });
        }
        var service = NewService(out _, state);
        service.Load();

        service.PruneArchive();

        Assert.Equal(4, service.OpenItems.Count);
        Assert.Equal(ArchiveDefaults.MaxArchived, service.ResolvedItems.Count);
    }

    // ---- CLI v0.1:条目来源(Manual / Agent) ----

    [Fact]
    public void AddItem_DefaultSource_IsManual()
    {
        var service = NewService(out var store);

        var item = service.AddItem("某条");

        Assert.NotNull(item);
        Assert.Equal(ItemSource.Manual, item!.Source);
        Assert.Equal(ItemSource.Manual, store.LastSaved!.Items.Single().Source);
    }

    [Fact]
    public void AddItem_AgentSource_SetsAgent()
    {
        var service = NewService(out var store);

        var item = service.AddItem("某条", ItemSource.Agent);

        Assert.NotNull(item);
        Assert.Equal(ItemSource.Agent, item!.Source);
        Assert.Equal(ItemSource.Agent, store.LastSaved!.Items.Single().Source);
    }
}
