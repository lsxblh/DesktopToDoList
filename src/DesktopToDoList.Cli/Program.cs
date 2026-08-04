using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using System.Text;
using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Cli.Help;
using DesktopToDoList.Core.Services;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Cli;

/// <summary>
/// CLI 入口。装配顺序：<c>JsonStateStore → TodoService → AddCommand / ListCommand → RootCommand</c>。
/// TodoService 的 mtime/reload-if-stale（GUI 一致性 C，ADR-0004）已随 T3 落地，
/// 装配链在此最终定型：TodoService 第三参数传数据文件路径。
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        // 中文 todo 文本不乱码的底线：Windows GBK 控制台默认编码会让 stdout 上的中文
        // 变问号 / 错字。设 UTF-8 后 agent 解析不受影响（stdout 是 UTF-8 bytes），
        // 用户「随时可见」需求也保住（spec 自审补 1）。
        Console.OutputEncoding = Encoding.UTF8;

        var rootCommand = BuildRootCommand();

        var builder = new CommandLineBuilder(rootCommand)
            .UseDefaults() // 启用 --help / --version / parse error reporting
            .UseExceptionHandler(CliExceptionHandler.Adapt) // E_UNEXPECTED 接管（决策 14）
            .UseHelpBuilder(context => new TodoHelpBuilder(
                LocalizationResources.Instance,
                MaxHelpWidth));

        return builder.Build().Parse(args).Invoke(new SystemConsole());
    }

    /// <summary>help 文本最大宽度。80 在大多数终端里刚好两列对齐且不换行。</summary>
    private const int MaxHelpWidth = 80;

    /// <summary>
    /// 构造 RootCommand 与装配链。T1 故意写得最小；T3（ADR-0004）给 TodoService 加
    /// mtime 跟踪后，此处传入数据文件路径——CLI 命令的 Handle 仍显式调
    /// <c>service.Load()</c> 无条件加载（CLI 进程短命、每次启动 state 为空），
    /// <c>LoadIfStale()</c> 是 GUI 侧的增量检查，不替代 CLI 的 Load()。
    /// </summary>
    private static RootCommand BuildRootCommand()
    {
        // 数据文件路径与 GUI 共用 Core 的 AppDataPaths（spec「自审补 2」）。
        // TodoService 第三参数 = 数据文件路径：CLI 传真实 path 使 mtime 跟踪可用，
        // 但 CLI 命令 Handle 调的是 Load() 而非 LoadIfStale()，故不参与 CLI 判旧逻辑。
        var store = new JsonStateStore(AppDataPaths.TodoListJsonPath);
        var autostart = new NullAutostartManager();
        var service = new TodoService(store, autostart, AppDataPaths.TodoListJsonPath);

        var root = new RootCommand("DesktopToDoList CLI —— 让 agent 帮用户管理 todo");

        root.AddCommand(AddCommand.Build(service));
        root.AddCommand(ListCommand.Build(service));
        root.AddCommand(DeleteCommand.Build(service));

        return root;
    }

    /// <summary>
    /// CLI 不触发自启行为 —— 自启是 GUI 装机时的副作用，由 WPF 项目里的
    /// 注册表自启实现写 <c>HKCU\...\Run</c>。CLI 进程短命、也不该在用户登录时启动。
    /// <para>
    /// <b>Enable() 显式返 false</b>：本进程没真的写注册表，按
    /// <see cref="DesktopToDoList.Core.Services.IAutostartManager.Enable"/> 契约
    /// 返「未真写入」。这样万一以后 T3 / 远期 CLI 加了首次自启流程（如 daemon 模式），
    /// 不会因为这里返 true 而让 <c>TodoService.InitializeAutostart</c> 错锁
    /// <c>AutostartInformed</c> 闸门、然后用户看到一条「已为你开启自启」但根本没真开
    /// 的告知。Disable 是 void，无所谓。
    /// </para>
    /// </summary>
    private sealed class NullAutostartManager : DesktopToDoList.Core.Services.IAutostartManager
    {
        public bool IsEnabled() => false;
        public bool Enable() => false;
        public void Disable() { }
    }
}
