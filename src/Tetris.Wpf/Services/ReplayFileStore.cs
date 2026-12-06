// =====================================================================
// 文件定位：ReplayFileStore.cs —— 回放文件读写
// 功能定义：
//   - ReplayData 的序列化与反序列化（文件 IO）
// 依赖接口用法（本文件读写的外部类型）：
//   - ReplayData —— 含 Seeds (IReadOnlyList<int>) 与 Commands (IReadOnlyList<ReplayCommand>)
//   - ReplayCommand —— 含 Tick / PlayerIndex / Command
//   - 说明：只做序列化/反序列化与文件 IO，不参与回放逻辑；格式采用 JSON
// 对外接口：
//   - void Save(ReplayData data, string path)
//       参数：data 要保存的回放数据；path 目标文件路径
//   - ReplayData Load(string path)
//       参数：path 回放文件路径；返回反序列化后的 ReplayData（供 ReplayPlayer 重放）
// 关键约定：
//   - 仅做 IO，不参与回放逻辑；格式可采用 JSON
//   - 序列化需完整覆盖 Seeds 与命令序列（含 PlayerIndex）
// 怎么用（用法示例）：
//   var store = new ReplayFileStore();
//   store.Save(replayData, "replay.json");
//   ReplayData data = store.Load("replay.json"); // 供 ReplayPlayer 重放
// =====================================================================

using System.IO;
using System.Text.Json;
using Tetris.Core.Engine;

namespace Tetris.Wpf.Services;

public sealed class ReplayFileStore
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        RespectRequiredConstructorParameters = true
    };

    public void Save(ReplayData data, string path)
    {
        string json = JsonSerializer.Serialize(data);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, json);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    public ReplayData Load(string path)
    {
        using var file = File.OpenRead(path);
        var data = JsonSerializer.Deserialize<ReplayData>(file, ReadOptions);
        if (data?.Seeds is not { Count: 1 or 2 } || data.Commands is null)
            throw new InvalidDataException("回放缺少玩家种子或命令列表。");
        int lastTick = 0;
        foreach (var command in data.Commands)
        {
            if (command is null || command.Tick < lastTick || command.PlayerIndex < 0 ||
                command.PlayerIndex >= data.Seeds.Count || !Enum.IsDefined(command.Command))
                throw new InvalidDataException("回放的命令顺序、玩家或操作无效。");
            lastTick = command.Tick;
        }
        return data;
    }
}
