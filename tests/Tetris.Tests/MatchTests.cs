// =====================================================================
// 文件定位：MatchTests.cs —— 双人对战单元测试
// 覆盖：消多行向对方注入垃圾行、胜负判定
// 被测接口（签名 + 断言要点）：
//   - MatchEngine(IPieceProvider player1Provider, IPieceProvider player2Provider) —— 注入两人 provider
//   - MatchState NewMatch() : MatchState —— 断言两名玩家各为 Ready 且 Winner 为 null
//   - MatchState Step(MatchState state, int playerIndex, GameCommand command) : MatchState
//       playerIndex 0/1；断言操作只影响指定玩家；消多行后对方收到垃圾行；一方 GameOver 时 Winner 置位
// 依赖：Tetris.Core.Engine.MatchEngine、Tetris.Core.Models.MatchState、
//       Tetris.Core.Models.GameState、TestDoubles.SequencePieceProvider
// 约定：用 SequencePieceProvider 固定方块序列，避免随机干扰断言
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class MatchTests
{
    private static MatchEngine Engine() =>
        new(
            new SequencePieceProvider(TetrominoType.T, TetrominoType.O, TetrominoType.I),
            new SequencePieceProvider(TetrominoType.O, TetrominoType.T, TetrominoType.L));

    private static GameState FreshState(TetrominoType currentType) =>
        new(
            new Board(GameRules.BoardWidth, GameRules.BoardHeight),
            TetrominoFactory.Create(currentType, new Position(5, 0)),
            TetrominoType.T,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Ready);

    [Fact]
    public void NewMatch_GivesBothPlayersReadyStateAndNoWinner()
    {
        var engine = Engine();

        var match = engine.NewMatch();

        Assert.Null(match.Winner);
        Assert.Equal(GameStatus.Ready, match.Player1.Status);
        Assert.Equal(GameStatus.Ready, match.Player2.Status);
        TestSupport.AssertAllEmpty(match.Player1.Board);
        TestSupport.AssertAllEmpty(match.Player2.Board);
    }

    [Fact]
    public void Step_AppliesCommandOnlyToSelectedPlayer()
    {
        var engine = Engine();
        var match = engine.NewMatch();
        string opponentBoard = TestSupport.Snapshot(match.Player2.Board);
        var opponentPosition = match.Player2.Current!.Position;

        var after = engine.Step(match, 0, GameCommand.MoveLeft);

        Assert.Equal(GameStatus.Running, after.Player1.Status);
        Assert.Equal(GameStatus.Ready, after.Player2.Status);
        Assert.Equal(opponentPosition, after.Player2.Current!.Position);
        Assert.Equal(opponentBoard, TestSupport.Snapshot(after.Player2.Board));
        Assert.Equal(GameStatus.Ready, match.Player1.Status);   // 入参未被修改
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(42)]
    public void Step_WithInvalidPlayerIndex_IsIgnored(int playerIndex)
    {
        var engine = Engine();
        var match = engine.NewMatch();

        var after = engine.Step(match, playerIndex, GameCommand.MoveLeft);

        Assert.Null(after.Winner);
        Assert.Equal(GameStatus.Ready, after.Player1.Status);
        Assert.Equal(GameStatus.Ready, after.Player2.Status);
    }

    [Fact]
    public void DoubleLineClear_SendsOneGarbageLineToOpponent()
    {
        var engine = Engine();
        var match = MatchWithDoubleClearForPlayerOne();
        int opponentCells = TestSupport.CountCells(match.Player2.Board);

        var after = engine.Step(match, 0, GameCommand.HardDrop);

        Assert.Equal(2, after.Player1.LinesCleared);
        Assert.Equal(200, after.Player1.Score);
        Assert.Null(after.Winner);

        // 对方底部多出一整行（仅空洞列空着）
        Assert.Equal(opponentCells + 11, TestSupport.CountCells(after.Player2.Board));
        Assert.Equal(TetrominoType.O, after.Player2.Board[0, 15]);
        Assert.True(after.Player2.Board.IsEmpty(2, 15));
        Assert.Equal(TetrominoType.O, after.Player2.Board[11, 15]);

        // 对方的分数与当前方块不受影响
        Assert.Equal(0, after.Player2.Score);
        Assert.Equal(TetrominoType.O, after.Player2.Current!.Type);
    }

    [Fact]
    public void SingleLineClear_SendsNoGarbage()
    {
        var engine = Engine();
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 15 }, holeColumn: 0);
        var player1 = new GameState(
            board,
            TestSupport.SingleCell(TetrominoType.T, new Position(0, 0)),
            TetrominoType.O,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);
        var match = new MatchState(player1, FreshState(TetrominoType.O), winner: null);

        var after = engine.Step(match, 0, GameCommand.HardDrop);

        Assert.Equal(1, after.Player1.LinesCleared);
        TestSupport.AssertAllEmpty(after.Player2.Board);
    }

    [Fact]
    public void PlayerOneTopOut_MakesPlayerTwoTheWinner()
    {
        var engine = Engine();
        var match = new MatchState(
            TestSupport.TopOutReadyState(),
            FreshState(TetrominoType.O),
            winner: null);

        var after = engine.Step(match, 0, GameCommand.HardDrop);

        Assert.Equal(GameStatus.GameOver, after.Player1.Status);
        Assert.Equal(2, after.Winner);
    }

    [Fact]
    public void PlayerTwoTopOut_MakesPlayerOneTheWinner()
    {
        var engine = Engine();
        var match = new MatchState(
            FreshState(TetrominoType.O),
            TestSupport.TopOutReadyState(),
            winner: null);

        var after = engine.Step(match, 1, GameCommand.HardDrop);

        Assert.Equal(GameStatus.GameOver, after.Player2.Status);
        Assert.Equal(1, after.Winner);
    }

    [Fact]
    public void GarbageLine_PushingFixedCellsAboveBoard_MakesOpponentLose()
    {
        var engine = Engine();
        var match = MatchWithDoubleClearForPlayerOne();
        var defender = FreshState(TetrominoType.O);
        defender.Board.Lock(TestSupport.SingleCell(TetrominoType.J, new Position(0, 0)));
        match = new MatchState(match.Player1, defender, winner: null);

        var after = engine.Step(match, 0, GameCommand.HardDrop);

        Assert.Equal(GameStatus.GameOver, after.Player2.Status);
        Assert.Equal(1, after.Winner);
        Assert.Equal(TetrominoType.J, match.Player2.Board[0, 0]); // 输入快照未被修改
    }

    [Fact]
    public void Step_AfterWinnerIsDecided_IsIgnored()
    {
        var engine = Engine();
        var match = new MatchState(
            TestSupport.TopOutReadyState(),
            FreshState(TetrominoType.O),
            winner: null);
        var decided = engine.Step(match, 0, GameCommand.HardDrop);
        Assert.Equal(2, decided.Winner);

        var later = engine.Step(decided, 0, GameCommand.MoveLeft);

        Assert.Equal(2, later.Winner);
        Assert.Equal(decided.Player1.Status, later.Player1.Status);
        Assert.Equal(decided.Player1.Score, later.Player1.Score);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 4)]
    public void GarbageLinesFor_MatchesAgreedTable(int clearedLines, int expected)
    {
        Assert.Equal(expected, GameRules.GarbageLinesFor(clearedLines));
    }

    /// <summary>
    /// 玩家 1 的棋盘第 14、15 行只缺第 2 列；I 竖着落进缺口后一次消 2 行。
    /// </summary>
    private static MatchState MatchWithDoubleClearForPlayerOne()
    {
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 14, 15 }, holeColumn: 2);
        var current = TetrominoFactory.Create(TetrominoType.I, new Position(0, 0)).Rotate(+1);
        var player1 = new GameState(
            board,
            current,
            TetrominoType.O,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);

        return new MatchState(player1, FreshState(TetrominoType.O), winner: null);
    }
}
