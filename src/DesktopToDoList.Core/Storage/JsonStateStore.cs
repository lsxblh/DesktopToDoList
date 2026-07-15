using System.Text.Json;
using System.Text.Json.Serialization;
using DesktopToDoList.Core.Model;

namespace DesktopToDoList.Core.Storage;

/// <summary>
/// 生产存储：单个 JSON 文件 + 原子写（临时文件 + flush + 重命名替换，见 ADR-0002）。
/// 文件缺失或损坏时降级为空列表 + 默认设置，不抛异常。
/// </summary>
public sealed class JsonStateStore : IStateStore
{
    private readonly string _filePath;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public JsonStateStore(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    public AppState Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new AppState();
            }

            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<AppState>(json, Options) ?? new AppState();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 损坏/不可读文件降级为空状态，避免启动崩溃（ADR-0002 目标）。
            return new AppState();
        }
    }

    public void Save(AppState state)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(state, Options);
        var tempPath = _filePath + ".tmp";

        using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream))
        {
            writer.Write(json);
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

        // 原子替换：目标存在则 Replace，否则 Move。
        if (File.Exists(_filePath))
        {
            File.Replace(tempPath, _filePath, destinationBackupFileName: null);
        }
        else
        {
            File.Move(tempPath, _filePath);
        }
    }
}
