// =====================================================================
// 文件定位：GameEngineTests.cs —— 单局引擎单元测试
// 覆盖：暂停/继续、游戏结束判定、非 Running 状态下的操作限制
// 被测接口（签名 + 断言要点）：
//   - GameEngine(IPieceProvider pieceProvider) —— 注入方块来源
//   - GameState NewGame() : GameState —— 断言初始 Status=Ready、空棋盘、有当前方块与 Next
//   - GameState Step(GameState state, GameCommand command) : GameState
//       断言：非 Running 状态下移动/旋转命令返回状态不变；Pause 切换状态；堆到顶→GameOver
// 依赖：Tetris.Core.Engine.GameEngine、Tetris.Core.Models.GameState、
//       Tetris.Core.Enums.GameCommand、Tetris.Core.Enums.GameStatus、
//       TestDoubles.SequencePieceProvider
// 约定：用 SequencePieceProvider 固定序列，保证每局可重复以精确断言
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class GameEngineTests
{
    private static GameEngine Engine(params TetrominoType[] sequence) =>
        new(new SequencePieceProvider(sequence));

    [Fact]
    public void NewGame_StartsReadyWithFirstPieceAndNext()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.I);

        var state = engine.NewGame();

        Assert.Equal(GameStatus.Ready, state.Status);
        Assert.Equal(0, state.Score);
        Assert.Equal(1, state.Level);
        Assert.Equal(0, state.LinesCleared);
        Assert.NotNull(state.Current);
        Assert.Equal(TetrominoType.T, state.Current!.Type);
        Assert.Equal(TetrominoType.I, state.Next);
        TestSupport.AssertAllEmpty(state.Board);
    }

    [Fact]
    public void NewGame_SpawnsPieceHorizontallyCenteredAtTop()
    {
        var engine = Engine(TetrominoType.I, TetrominoType.O);

        var state = engine.NewGame();
        var cells = state.Current!.Cells.ToArray();

        Assert.All(cells, cell => Assert.InRange(cell.X, 0, GameRules.BoardWidth - 1));
        Assert.Equal(0, cells.Min(cell => cell.Y));
        Assert.Equal(4, cells.Min(cell => cell.X));   // I 宽 4，居中后占用 4~7 列
        Assert.Equal(7, cells.Max(cell => cell.X));
    }

    [Fact]
    public void FirstCommand_StartsGameAndMovesPiece()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var start = engine.NewGame();
        int x = start.Current!.Position.X;

        var after = engine.Step(start, GameCommand.MoveLeft);

        Assert.Equal(GameStatus.Running, after.Status);
        Assert.Equal(x - 1, after.Current!.Position.X);
        Assert.Equal(GameStatus.Ready, start.Status);   // 入参未被修改
    }

    [Fact]
    public void MoveRight_MovesPieceOneColumnRight()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var start = engine.NewGame();
        int x = start.Current!.Position.X;

        var after = engine.Step(start, GameCommand.MoveRight);

        Assert.Equal(x + 1, after.Current!.Position.X);
        Assert.Equal(start.Current.Position.Y, after.Current.Position.Y);
    }

    [Fact]
    public void MoveLeft_AtWall_LeavesPieceAndBoardUnchanged()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var state = engine.NewGame();
        for (int i = 0; i < 10; i++)
        {
            state = engine.Step(state, GameCommand.MoveLeft);
        }

        var atWall = state.Current!.Position;
        string board = TestSupport.Snapshot(state.Board);

        var blocked = engine.Step(state, GameCommand.MoveLeft);

        Assert.Equal(atWall, blocked.Current!.Position);
        Assert.Equal(state.Score, blocked.Score);
        Assert.Equal(state.LinesCleared, blocked.LinesCleared);
        Assert.Equal(state.Next, blocked.Next);
        Assert.Equal(board, TestSupport.Snapshot(blocked.Board));
        Assert.Equal(GameStatus.Running, blocked.Status);
    }

    [Fact]
    public void Tick_MovesCurrentPieceDownOneRow()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var state = engine.NewGame();
        var position = state.Current!.Position;

        var after = engine.Step(state, GameCommand.Tick);

        Assert.Equal(position.Y + 1, after.Current!.Position.Y);
        Assert.Equal(position.X, after.Current.Position.X);
        Assert.Equal(GameStatus.Running, after.Status);
    }

    [Fact]
    public void SoftDrop_MovesCurrentPieceDownOneRow()
    {
        var engine = Engine(TetrominoType.O, TetrominoType.T);
        var state = engine.NewGame();
        var position = state.Current!.Position;

        var after = engine.Step(state, GameCommand.SoftDrop);

        Assert.Equal(position.Y + 1, after.Current!.Position.Y);
    }

    [Fact]
    public void HardDrop_LocksPieceAtBottomAndAdvancesToNextPiece()
    {
        var engine = Engine(TetrominoType.O, TetrominoType.T, TetrominoType.L);
        var state = engine.NewGame();

        var after = engine.Step(state, GameCommand.HardDrop);

        // O 在 (5,0) 出生，硬降后落到第 14~15 行
        Assert.Equal(TetrominoType.O, after.Board[5, 14]);
        Assert.Equal(TetrominoType.O, after.Board[6, 14]);
        Assert.Equal(TetrominoType.O, after.Board[5, 15]);
        Assert.Equal(TetrominoType.O, after.Board[6, 15]);
        Assert.Equal(0, after.Score);
        Assert.Equal(0, after.LinesCleared);
        // 当前方块升级为原 Next，Next 再向后取一个
        Assert.Equal(TetrominoType.T, after.Current!.Type);
        Assert.Equal(TetrominoType.L, after.Next);
    }

    [Fact]
    public void HardDrop_ClearsFullLineAndScoresIt()
    {
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 15 }, holeColumn: 0);
        var state = new GameState(
            board,
            TestSupport.SingleCell(TetrominoType.T, new Position(0, 0)),
            TetrominoType.O,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);
        var engine = Engine(TetrominoType.O);

        var after = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(1, after.LinesCleared);
        Assert.Equal(100, after.Score);
        TestSupport.AssertAllEmpty(after.Board);
    }

    [Fact]
    public void HardDrop_WhenPieceAlreadyRestsOnFloor_LocksImmediately()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        var current = TetrominoFactory.Create(TetrominoType.O, new Position(0, 14));
        var state = new GameState(
            board,
            current,
            TetrominoType.T,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);
        var engine = Engine(TetrominoType.T);

        var after = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(TetrominoType.O, after.Board[0, 14]);
        Assert.Equal(TetrominoType.O, after.Board[1, 15]);
        Assert.Equal(TetrominoType.T, after.Current!.Type);
    }

    [Fact]
    public void Pause_TogglesBetweenRunningAndPaused()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var running = engine.Step(engine.NewGame(), GameCommand.MoveLeft);

        var paused = engine.Step(running, GameCommand.Pause);
        var resumed = engine.Step(paused, GameCommand.Pause);

        Assert.Equal(GameStatus.Running, running.Status);
        Assert.Equal(GameStatus.Paused, paused.Status);
        Assert.Equal(GameStatus.Running, resumed.Status);
        Assert.Equal(paused.Current!.Position, resumed.Current!.Position);
    }

    [Fact]
    public void Paused_IgnoresGameplayCommands()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.I);
        var running = engine.Step(engine.NewGame(), GameCommand.MoveLeft);
        var paused = engine.Step(running, GameCommand.Pause);
        string board = TestSupport.Snapshot(paused.Board);
        var position = paused.Current!.Position;

        foreach (GameCommand command in new[]
                 {
                     GameCommand.MoveLeft, GameCommand.MoveRight,
                     GameCommand.RotateClockwise, GameCommand.RotateCounterClockwise,
                     GameCommand.SoftDrop, GameCommand.HardDrop, GameCommand.Tick
                 })
        {
            var after = engine.Step(paused, command);

            Assert.Equal(GameStatus.Paused, after.Status);
            Assert.Equal(position, after.Current!.Position);
            Assert.Equal(paused.Score, after.Score);
            Assert.Equal(paused.LinesCleared, after.LinesCleared);
            Assert.Equal(paused.Next, after.Next);
            Assert.Equal(board, TestSupport.Snapshot(after.Board));
        }
    }

    [Fact]
    public void Pause_WhileReady_IsIgnored()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var state = engine.NewGame();

        var after = engine.Step(state, GameCommand.Pause);

        Assert.Equal(GameStatus.Ready, after.Status);
    }

    [Fact]
    public void Pause_WhileGameOver_KeepsGameOver()
    {
        var engine = Engine(TetrominoType.T);
        var over = engine.Step(TestSupport.TopOutReadyState(), GameCommand.HardDrop);

        var after = engine.Step(over, GameCommand.Pause);

        Assert.Equal(GameStatus.GameOver, after.Status);
    }

    [Fact]
    public void SpawnOverlap_EndsGame()
    {
        var engine = Engine(TetrominoType.T);

        var after = engine.Step(TestSupport.TopOutReadyState(), GameCommand.HardDrop);

        Assert.Equal(GameStatus.GameOver, after.Status);
        Assert.Equal(0, after.LinesCleared);
    }

    [Fact]
    public void GameOver_IgnoresCommandsUntilRestart()
    {
        var engine = Engine(TetrominoType.T);
        var over = engine.Step(TestSupport.TopOutReadyState(), GameCommand.HardDrop);
        Assert.Equal(GameStatus.GameOver, over.Status);
        var position = over.Current!.Position;

        var ignored = engine.Step(over, GameCommand.MoveLeft);
        Assert.Equal(GameStatus.GameOver, ignored.Status);
        Assert.Equal(position, ignored.Current!.Position);

        var restarted = engine.Step(over, GameCommand.Restart);
        Assert.Equal(GameStatus.Ready, restarted.Status);
        Assert.Equal(0, restarted.Score);
        Assert.Equal(0, restarted.LinesCleared);
        TestSupport.AssertAllEmpty(restarted.Board);
    }

    [Fact]
    public void Restart_ResetsProgress()
    {
        var engine = Engine(TetrominoType.O, TetrominoType.T, TetrominoType.I);
        var state = engine.Step(engine.NewGame(), GameCommand.HardDrop);
        Assert.False(state.Board.IsEmpty(5, 15));

        var restarted = engine.Step(state, GameCommand.Restart);

        Assert.Equal(GameStatus.Ready, restarted.Status);
        Assert.Equal(0, restarted.Score);
        Assert.Equal(1, restarted.Level);
        Assert.Equal(0, restarted.LinesCleared);
        TestSupport.AssertAllEmpty(restarted.Board);
    }

    [Fact]
    public void FailedMove_DoesNotConsumePieceSequence()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.I, TetrominoType.L);
        var state = engine.NewGame();

        // 一路撞到左墙：之后都是非法命令
        for (int i = 0; i < 10; i++)
        {
            state = engine.Step(state, GameCommand.MoveLeft);
        }

        Assert.Equal(TetrominoType.I, state.Next);

        var afterDrop = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(TetrominoType.I, afterDrop.Current!.Type);
        Assert.Equal(TetrominoType.L, afterDrop.Next);
    }

    [Fact]
    public void Step_DoesNotMutateInputState()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O, TetrominoType.I);
        var state = engine.Step(engine.NewGame(), GameCommand.HardDrop);
        string board = TestSupport.Snapshot(state.Board);
        var position = state.Current!.Position;
        int score = state.Score;

        engine.Step(state, GameCommand.MoveLeft);

        Assert.Equal(GameStatus.Running, state.Status);
        Assert.Equal(score, state.Score);
        Assert.Equal(position, state.Current!.Position);
        Assert.Equal(board, TestSupport.Snapshot(state.Board));
    }

    [Fact]
    public void UnknownCommand_ReturnsEquivalentState()
    {
        var engine = Engine(TetrominoType.T, TetrominoType.O);
        var state = engine.Step(engine.NewGame(), GameCommand.MoveRight);
        string board = TestSupport.Snapshot(state.Board);

        var after = engine.Step(state, (GameCommand)999);

        Assert.Equal(state.Status, after.Status);
        Assert.Equal(state.Score, after.Score);
        Assert.Equal(state.Current!.Position, after.Current!.Position);
        Assert.Equal(board, TestSupport.Snapshot(after.Board));
    }
}
