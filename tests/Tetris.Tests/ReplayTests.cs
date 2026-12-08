// =====================================================================
// 文件定位：ReplayTests.cs —— 录制回放单元测试
// 覆盖：同 seed + 同命令序列 → 同终态（确定性）
// 被测接口（签名 + 断言要点）：
//   - ReplayRecorder.Start(IReadOnlyList<int> seeds) : void —— 开始录制，清空旧记录
//   - ReplayRecorder.Record(int tick, int playerIndex, GameCommand command) : void —— 追加命令
//   - ReplayRecorder.ToData() : ReplayData —— 断言 Seeds/Commands 与录制内容一致
//   - ReplayPlayer.ReplaySingle(ReplayData data) : GameState —— 重放后断言与实时对局终态一致
//   - ReplayPlayer.ReplayMatch(ReplayData data) : MatchState —— 双人重放终态一致
// 依赖：Tetris.Core.Engine.Replay 相关类型、Tetris.Core.Engine.GameEngine（对照用）
// 约定：用固定 seed + 固定命令序列，断言回放结果与直接跑引擎完全一致
// =====================================================================

using System.Text.Json;
using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class ReplayTests
{
    [Fact]
    public void Recorder_StartResetsPreviousRecording()
    {
        var recorder = new ReplayRecorder();
        recorder.Start(new[] { 1, 2 });
        recorder.Record(0, 0, GameCommand.MoveLeft);
        recorder.Record(1, 1, GameCommand.Tick);

        recorder.Start(new[] { 3 });

        var data = recorder.ToData();
        Assert.Equal(new[] { 3 }, data.Seeds);
        Assert.Empty(data.Commands);
    }

    [Fact]
    public void Recorder_ToData_KeepsSeedsAndCommandsInOrder()
    {
        var recorder = new ReplayRecorder();
        recorder.Start(new[] { 42 });
        recorder.Record(0, 0, GameCommand.MoveLeft);
        recorder.Record(1, 0, GameCommand.HardDrop);
        recorder.Record(2, 1, GameCommand.Pause);

        var data = recorder.ToData();

        Assert.Equal(new[] { 42 }, data.Seeds);
        Assert.Equal(3, data.Commands.Count);
        Assert.Equal(new ReplayCommand(0, 0, GameCommand.MoveLeft), data.Commands[0]);
        Assert.Equal(new ReplayCommand(1, 0, GameCommand.HardDrop), data.Commands[1]);
        Assert.Equal(new ReplayCommand(2, 1, GameCommand.Pause), data.Commands[2]);
    }

    [Fact]
    public void Recorder_ToData_IsAnImmutableSnapshot()
    {
        var recorder = new ReplayRecorder();
        recorder.Start(new[] { 42 });
        recorder.Record(0, 0, GameCommand.MoveLeft);
        var data = recorder.ToData();

        recorder.Record(1, 0, GameCommand.Tick);
        recorder.Start(new[] { 99 });

        Assert.Equal(new[] { 42 }, data.Seeds);
        Assert.Equal(new[] { new ReplayCommand(0, 0, GameCommand.MoveLeft) }, data.Commands);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)data.Seeds).Add(7));
    }

    [Fact]
    public void ReplayData_Snapshot_RoundTripsThroughJson()
    {
        var recorder = new ReplayRecorder();
        recorder.Start(new[] { 42 });
        recorder.Record(0, 0, GameCommand.MoveLeft);
        var data = recorder.ToData();

        var json = JsonSerializer.Serialize(data);
        var restored = JsonSerializer.Deserialize<ReplayData>(json);

        Assert.NotNull(restored);
        Assert.Equal(data.Seeds, restored!.Seeds);
        Assert.Equal(data.Commands, restored.Commands);
    }

    [Fact]
    public void ReplaySingle_ReproducesLiveGameTerminalState()
    {
        var live = RunLiveSingleGame(seed: 20240607, out var data);

        var replayed = new ReplayPlayer().ReplaySingle(data);

        TestSupport.AssertSameState(live, replayed);
    }

    [Fact]
    public void ReplaySingle_Twice_ProducesIdenticalStates()
    {
        RunLiveSingleGame(seed: 99, out var data);
        var player = new ReplayPlayer();

        var first = player.ReplaySingle(data);
        var second = player.ReplaySingle(data);

        TestSupport.AssertSameState(first, second);
    }

    [Fact]
    public void ReplayMatch_ReproducesBothPlayersAndWinner()
    {
        var live = RunLiveMatch(out var data);

        var replayed = new ReplayPlayer().ReplayMatch(data);

        TestSupport.AssertSameState(live.Player1, replayed.Player1);
        TestSupport.AssertSameState(live.Player2, replayed.Player2);
        Assert.Equal(live.Winner, replayed.Winner);
    }

    [Fact]
    public void ReplaySingle_WithWrongSeedCount_Throws()
    {
        var data = new ReplayData(new[] { 1, 2 }, Array.Empty<ReplayCommand>());

        Assert.Throws<ArgumentException>(() => new ReplayPlayer().ReplaySingle(data));
    }

    [Fact]
    public void ReplayMatch_WithSingleSeed_Throws()
    {
        var data = new ReplayData(new[] { 1 }, Array.Empty<ReplayCommand>());

        Assert.Throws<ArgumentException>(() => new ReplayPlayer().ReplayMatch(data));
    }

    [Fact]
    public void ReplayMatch_WithInvalidPlayerIndex_Throws()
    {
        var data = new ReplayData(
            new[] { 1, 2 },
            new[] { new ReplayCommand(0, 5, GameCommand.Tick) });

        Assert.Throws<ArgumentException>(() => new ReplayPlayer().ReplayMatch(data));
    }

    [Fact]
    public void ReplaySingle_WithNegativeTick_Throws()
    {
        var data = new ReplayData(
            new[] { 1 },
            new[] { new ReplayCommand(-1, 0, GameCommand.Tick) });

        Assert.Throws<ArgumentException>(() => new ReplayPlayer().ReplaySingle(data));
    }

    [Fact]
    public void ReplaySingle_WithUnknownCommand_Throws()
    {
        var data = new ReplayData(
            new[] { 1 },
            new[] { new ReplayCommand(0, 0, (GameCommand)int.MaxValue) });

        Assert.Throws<ArgumentException>(() => new ReplayPlayer().ReplaySingle(data));
    }

    /// <summary>跑一局固定脚本的单人游戏，并按 tick 记录每条命令。</summary>
    private static GameState RunLiveSingleGame(int seed, out ReplayData data)
    {
        var engine = new GameEngine(new SeededPieceProvider(seed));
        var recorder = new ReplayRecorder();
        recorder.Start(new[] { seed });

        var state = engine.NewGame();
        GameCommand[] script =
        {
            GameCommand.MoveLeft,
            GameCommand.RotateClockwise,
            GameCommand.HardDrop,
            GameCommand.Tick,
            GameCommand.MoveRight,
            GameCommand.SoftDrop,
            GameCommand.HardDrop,
            GameCommand.RotateCounterClockwise,
            GameCommand.MoveLeft,
            GameCommand.MoveLeft,
            GameCommand.HardDrop,
            GameCommand.Tick,
            GameCommand.Tick,
            GameCommand.MoveRight,
            GameCommand.RotateClockwise,
            GameCommand.HardDrop,
            GameCommand.Pause,
            GameCommand.Pause,
            GameCommand.MoveLeft,
            GameCommand.HardDrop,
            GameCommand.HardDrop,
            GameCommand.HardDrop,
            GameCommand.HardDrop,
            GameCommand.HardDrop,
            GameCommand.HardDrop
        };

        for (int tick = 0; tick < script.Length; tick++)
        {
            state = engine.Step(state, script[tick]);
            recorder.Record(tick, 0, script[tick]);
        }

        data = recorder.ToData();
        return state;
    }

    /// <summary>跑一场固定脚本的双人对战，按 tick 记录每条命令。</summary>
    private static MatchState RunLiveMatch(out ReplayData data)
    {
        var engine = new MatchEngine(
            new SeededPieceProvider(7),
            new SeededPieceProvider(9));
        var recorder = new ReplayRecorder();
        recorder.Start(new[] { 7, 9 });

        var match = engine.NewMatch();
        (int Player, GameCommand Command)[] script =
        {
            (0, GameCommand.MoveLeft),
            (0, GameCommand.HardDrop),
            (1, GameCommand.HardDrop),
            (0, GameCommand.MoveRight),
            (0, GameCommand.HardDrop),
            (1, GameCommand.Tick),
            (1, GameCommand.HardDrop),
            (0, GameCommand.RotateClockwise),
            (0, GameCommand.HardDrop),
            (1, GameCommand.MoveLeft),
            (1, GameCommand.HardDrop),
            (0, GameCommand.HardDrop),
            (0, GameCommand.HardDrop),
            (1, GameCommand.HardDrop),
            (1, GameCommand.HardDrop)
        };

        for (int tick = 0; tick < script.Length; tick++)
        {
            match = engine.Step(match, script[tick].Player, script[tick].Command);
            recorder.Record(tick, script[tick].Player, script[tick].Command);
        }

        data = recorder.ToData();
        return match;
    }
}
