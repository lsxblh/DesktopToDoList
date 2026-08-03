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
/// 注意：<see cref="TodoService"/> 构造签名在 T3 之前不稳定（GUI 一致性 C 可能加新依赖），
/// 故此处故意写得最小 —— T3 落 ADR 后回头最终定（spec 决策 13 / haiku 审查 #9）。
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
    /// 构造 RootCommand 与装配链。T1 故意写得最小：只 new 服务 + 挂子命令，不调
    /// <c>service.Load()</c> 等副作用方法 —— Load 由各命令的 Handle 显式触发
    /// （T2 决定，理由见 <c>AddCommand</c> / <c>ListCommand</c> 注释）。
    /// T3 改 TodoService 构造签名时这里同步改。
    /// </summary>
    private static RootCommand BuildRootCommand()
    {
        // TodoService 当前构造签名是 (IStateStore, IAutostartManager)。CLI 不需要自启
        // （CLI 进程短命，不该在用户登录时启动），传一个永远 no-op 的自启 fake 即可。
        // T3 改 TodoService 构造签名时这里同步改。
        var store = new JsonStateStore(AppDataPaths.TodoListJsonPath);
        var autostart = new NullAutostartManager();
        var service = new TodoService(store, autostart);

        var root = new RootCommand("DesktopToDoList CLI —— 让 agent 帮用户管理 todo");

        root.AddCommand(AddCommand.Build(service));
        root.AddCommand(ListCommand.Build(service));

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
