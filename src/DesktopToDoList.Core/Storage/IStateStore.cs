using DesktopToDoList.Core.Model;

namespace DesktopToDoList.Core.Storage;

/// <summary>
/// 存储接口：加载/保存全部应用状态（见 PRD 分层，唯一注入的持久化抽象）。
/// 生产实现为单个 JSON 文件 + 原子写（ADR-0002）；测试用内存 fake。
/// </summary>
public interface IStateStore
{
    /// <summary>
    /// 加载全部应用状态。文件缺失或损坏时返回空列表 + 默认设置的降级状态，不抛异常。
    /// </summary>
    AppState Load();

    /// <summary>保存全部应用状态。</summary>
    void Save(AppState state);
}
