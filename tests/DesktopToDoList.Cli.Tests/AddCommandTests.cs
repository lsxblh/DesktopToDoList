using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Cli.Tests.Fakes;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// <c>todo add</c> 命令的边界行为覆盖（spec §H / T2 acceptance）。每个测试一个断言点，
/// 只测外部可观察：退出码 / stdout / stderr / 服务层最终状态（业务层走 Core.Tests）。
/// </summary>
public class AddCommandTests
{
    private static (AddCommand cmd, StringWriter stdout, StringWriter stderr, FakeStateStore store, TodoService service)
        NewCommand(AppState? initial = null)
    {
        var store = new FakeStateStore(initial);
        var service = new TodoService(store, new FakeAutostartManager());
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var cmd = new AddCommand(service, stdout, stderr);
        return (cmd, stdout, stderr, store, service);
    }

    [Fact]
    public void Add_Success_WritesOkJsonAndReturnsZero()
    {
        var (cmd, stdout, stderr, _, service) = NewCommand();

        var exit = cmd.Handle("查 Rust 生命周期");

        Assert.Equal(0, exit);
        Assert.Contains("\"ok\": true", stdout.ToString());
        Assert.Contains("\"text\": \"查 Rust 生命周期\"", stdout.ToString());
        Assert.Contains("\"status\": \"open\"", stdout.ToString());
        Assert.Empty(stderr.ToString());
        // 业务结果：item 已入服务层
        Assert.Single(service.OpenItems);
        Assert.Equal("查 Rust 生命周期", service.OpenItems[0].Text);
    }

    [Fact]
    public void Add_EmptyText_WritesArgEmptyAndReturnsOne()
    {
        var (cmd, stdout, stderr, _, service) = NewCommand();

        var exit = cmd.Handle("");

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_ARG_EMPTY\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        // 业务结果：未新增
        Assert.Empty(service.OpenItems);
    }

    [Fact]
    public void Add_WhitespaceText_WritesArgEmptyAndReturnsOne()
    {
        var (cmd, stdout, stderr, _, service) = NewCommand();

        var exit = cmd.Handle("   \t\n  ");

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_ARG_EMPTY\"", stderr.ToString());
        Assert.Empty(service.OpenItems);
    }

    [Fact]
    public void Add_MultilineText_PreservedAsIs()
    {
        // 多行文本在 Core 模型里无限制；CLI 这层仅做透传 + JSON 序列化。
        const string text = "第一行\n第二行\n第三行";
        var (cmd, _, _, _, service) = NewCommand();

        cmd.Handle(text);

        Assert.Single(service.OpenItems);
        Assert.Equal(text, service.OpenItems[0].Text);
    }

    [Fact]
    public void Add_QuotedText_PreservedAsIs()
    {
        // 引号 / 双引号在 C# 字符串里要 escape，落到 TodoService 时应是字面文本；
        // System.Text.Json 序列化时再加 JSON-level escape。
        const string text = "他说 \"你好\" 然后走了 'fine'";
        var (cmd, stdout, _, _, service) = NewCommand();

        cmd.Handle(text);

        Assert.Single(service.OpenItems);
        Assert.Equal(text, service.OpenItems[0].Text);
        // JSON 输出里要看到转义后的引号（\" 是 JSON 序列化的产物）
        Assert.Contains("\\\"你好\\\"", stdout.ToString());
    }

    [Fact]
    public void Add_ControlCharacters_PreservedAsIs()
    {
        // 制表符 / 回车等控制字符原样透传；System.Text.Json 默认会 escape 成 \t \r。
        const string text = "a\tb\rc";
        var (cmd, stdout, _, _, service) = NewCommand();

        cmd.Handle(text);

        Assert.Single(service.OpenItems);
        Assert.Equal(text, service.OpenItems[0].Text);
        // JSON 序列化后 \t 写成 \\t（两层 escape：源码字面 \t 一层、JSON 一层）
        Assert.Contains("a\\tb", stdout.ToString());
    }

    [Fact]
    public void Add_LongText_PreservedIntact()
    {
        // Windows 命令行总长 ~32K 字符；这条覆盖 32K 文本的透传完整性。
        // Core 模型无长度上限，CLI 也不应在 service 层之上加限制。
        var longText = new string('学', 32_000);
        var (cmd, stdout, _, _, service) = NewCommand();

        cmd.Handle(longText);

        Assert.Single(service.OpenItems);
        Assert.Equal(longText, service.OpenItems[0].Text);
        // 抽样校验：stdout 里能找到一段长文本（缩进 JSON 不应丢字）
        Assert.Contains(new string('学', 1_000), stdout.ToString());
    }

    [Fact]
    public void Add_ReadFailure_WritesIoReadAndReturnsTwo()
    {
        // Load 失败应被映射为 E_IO_READ（区别于 Save 失败的 E_IO_WRITE）；
        // 退出码 2 = 基础设施错（决策 6）。只有加了 _service.Load() 后这条才测试到。
        var (cmd, stdout, stderr, store, _) = NewCommand();
        store.ReadFailure = () => new IOException("permission denied (read)");

        var exit = cmd.Handle("任何文本");

        Assert.Equal(2, exit);
        Assert.Contains("\"code\": \"E_IO_READ\"", stderr.ToString());
        Assert.Contains("permission denied (read)", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Add_WriteFailure_WritesIoWriteAndReturnsTwo()
    {
        // Save 失败应被映射为 E_IO_WRITE（区别于 Load 失败的 E_IO_READ）；
        // 退出码 2 = 基础设施错（决策 6）。
        // 注：TodoService.AddItem 内部先 _state.Items.Add 再 Save —— Save 抛了的话
        // 内存里其实有这条 item 但没持久化。FakeStateStore.Save 在 throw 前没计数，
        // 所以 SaveCount=0 是「确实没成功落盘」的可靠断言；in-memory 状态是 TodoService
        // 实现细节、CLI 不应承诺，进程退出后内存丢失，无后续影响。
        var (cmd, stdout, stderr, store, _) = NewCommand();
        store.WriteFailure = () => new IOException("disk full");

        var exit = cmd.Handle("某条 todo");

        Assert.Equal(2, exit);
        Assert.Contains("\"code\": \"E_IO_WRITE\"", stderr.ToString());
        Assert.Contains("disk full", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Add_Success_OutputsSourceAgent()
    {
        // CLI 通道添加的条目来源固定标记为 agent（决策：来源按入口分），
        // agent 凭 list 输出里的 source 判断哪些条目可删。
        var (cmd, stdout, _, _, service) = NewCommand();

        cmd.Handle("查 Rust 生命周期");

        Assert.Contains("\"source\": \"agent\"", stdout.ToString());
        Assert.Equal(ItemSource.Agent, service.OpenItems.Single().Source);
    }
}
