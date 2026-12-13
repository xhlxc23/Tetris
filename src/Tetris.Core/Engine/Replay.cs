// =====================================================================
// 文件定位：Replay.cs —— 录制与回放
// 功能定义：
//   - 以“种子 + 命令序列”记录整局，支持确定性回放
// 依赖接口用法（本文件实际调用的外部接口）：
//   - SeededPieceProvider(int seed) : IPieceProvider —— 用录制的种子重建方块来源
//   - GameEngine(IPieceProvider) / NewGame() : GameState / Step(GameState, GameCommand) : GameState
//       —— 单人回放时逐条重演命令
//   - MatchEngine(IPieceProvider, IPieceProvider) / NewMatch() : MatchState
//       / Step(MatchState, int playerIndex, GameCommand) : MatchState —— 双人回放
//   - GameCommand（Enums）—— 命令序列的元素类型
//   - GameState / MatchState（Models）—— 回放的返回载体
// 对外接口：
//   - record ReplayCommand(int Tick, int PlayerIndex, GameCommand Command)
//       字段：Tick 重力步进序号；PlayerIndex 0/1（单人忽略）；Command 该步的命令
//   - record ReplayData(IReadOnlyList<int> Seeds, IReadOnlyList<ReplayCommand> Commands)
//       字段：Seeds 单人 1 个 / 双人 2 个；Commands 按 Tick 排序的命令序列
//   - ReplayRecorder.Start(IReadOnlyList<int> seeds) : void —— 开始录制，清空旧记录
//   - ReplayRecorder.Record(int tick, int playerIndex, GameCommand command) : void —— 追加一条命令
//   - ReplayRecorder.ToData() : ReplayData —— 导出可序列化的录制数据
//   - ReplayPlayer.ReplaySingle(ReplayData data) : GameState —— 回放单人局，返回终态
//   - ReplayPlayer.ReplayMatch(ReplayData data) : MatchState —— 回放双人局，返回终态
// 关键约定：
//   - Tick 为重力步进序号，命令按 tick 排序，保证回放精确到每一步
//   - 单人：Seeds 含 1 个；双人：Seeds 含 2 个（对应 Player1/Player2）
//   - 文件读写不在 Core：由 WPF 层 ReplayFileStore 负责序列化
//   - 回放暂停/倍速由调用方控制推进节奏，本层只做确定性重放
// 怎么用（录制 → 回放）：
//   var rec = new ReplayRecorder();
//   rec.Start(new[] { 42 });                  // 单人：1 个 seed；双人：2 个
//   rec.Record(0, 0, GameCommand.MoveLeft);   // tick 0、玩家 0 左移
//   ReplayData data = rec.ToData();
//   var player = new ReplayPlayer();
//   GameState end = player.ReplaySingle(data); // 确定性重建整局终态
// =====================================================================

using System.Linq;
using Tetris.Core.Enums;
using Tetris.Core.Models;

namespace Tetris.Core.Engine;

/**
 * - Tick：这条命令是第几步（用来排序和回放）；
 * - PlayerIndex：是哪个玩家在动，0 或 1（单人一般就是 0）；
 * - Command：具体动作。
 */
public sealed record ReplayCommand(int Tick, int PlayerIndex, GameCommand Command);

/**
 * 回放一整局需要的全部输入：种子 + 命令序列。
 */
public sealed record ReplayData(IReadOnlyList<int> Seeds, IReadOnlyList<ReplayCommand> Commands);

/**
 * 把种子和命令"记下来"，不跑游戏、也不读写文件。
 * 存文件是 WPF 层的 ReplayFileStore 干的，这样 Core 层就不用管存在哪。
 */
public sealed class ReplayRecorder
{
    private readonly List<int> _seeds = new();
    private readonly List<ReplayCommand> _commands = new();

    public void Start(IReadOnlyList<int> seeds)
    {
        _seeds.Clear();
        _seeds.AddRange(seeds);
        _commands.Clear();
    }

    public void Record(int tick, int playerIndex, GameCommand command) =>
        _commands.Add(new ReplayCommand(tick, playerIndex, command));

    public ReplayData ToData() => new(
        Array.AsReadOnly(_seeds.ToArray()),
        Array.AsReadOnly(_commands.ToArray()));
}

public sealed class ReplayPlayer
{
    // 会返回重演后的最终快照。
    public GameState ReplaySingle(ReplayData data)
    {
        ValidateData(data, expectedSeedCount: 1, isMatch: false);
        var engine = new GameEngine(new SeededPieceProvider(data.Seeds[0]));
        var state = engine.NewGame();

        foreach (var cmd in data.Commands.OrderBy(c => c.Tick))
        {
            state = engine.Step(state, cmd.Command);
        }

        return state;
    }

    // MatchState 保存两名玩家的局面和胜负结果；这里返回重演后的最终对战快照。
    public MatchState ReplayMatch(ReplayData data)
    {
        ValidateData(data, expectedSeedCount: 2, isMatch: true);
        var engine = new MatchEngine(
            new SeededPieceProvider(data.Seeds[0]),
            new SeededPieceProvider(data.Seeds[1]));
        var match = engine.NewMatch();

        foreach (var cmd in data.Commands.OrderBy(c => c.Tick))
        {
            match = engine.Step(match, cmd.PlayerIndex, cmd.Command);
        }

        return match;
    }

    private static void ValidateData(ReplayData data, int expectedSeedCount, bool isMatch)
    {

        ArgumentNullException.ThrowIfNull(data);

        if (data.Seeds is null || data.Seeds.Count != expectedSeedCount)
        {
            throw new ArgumentException(
                $"Replay data must contain exactly {expectedSeedCount} seed(s).",
                nameof(data));
        }

        if (data.Commands is null)
        {
            throw new ArgumentException("Replay data must contain a command list.", nameof(data));
        }

        foreach (var command in data.Commands)
        {
            if (command is null || command.Tick < 0 ||
                !Enum.IsDefined(command.Command) ||
                (isMatch && command.PlayerIndex is not (0 or 1)))
            {
                throw new ArgumentException("Replay data contains an invalid command.", nameof(data));
            }
        }
    }
}
