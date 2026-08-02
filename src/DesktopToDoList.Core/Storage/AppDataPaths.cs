namespace DesktopToDoList.Core.Storage;

/// <summary>
/// 跨平台解析数据文件位置。CLI 和 GUI 都调它，避免各自拼路径走偏。
/// <para>
/// MVP 范围内仅走 Windows 路径：<c>%APPDATA%\DesktopToDoList\todolist.json</c>。
/// GUI 部署目标（Windows 桌面小组件）与本期 CLI 主用户（Windows 终端）都是 Windows；
/// 跨平台分支（XDG_CONFIG_HOME 等）留待真正需要时再加（spec 决策的「跨平台 fallback
/// 或类似」允许宽松实现），不要为了未来可能的需求提前写未验证的代码。
/// </para>
/// </summary>
public static class AppDataPaths
{
    /// <summary>
    /// 待办数据文件的绝对路径。应用首次运行时会自动创建父目录与文件（见
    /// <see cref="JsonStateStore.Save"/> 的原子写流程）。
    /// </summary>
    public static string TodoListJsonPath { get; } = BuildTodoListJsonPath();

    private static string BuildTodoListJsonPath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(home, "DesktopToDoList", "todolist.json");
    }
}
