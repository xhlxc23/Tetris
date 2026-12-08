// =====================================================================
// 文件定位：ScoreTests.cs —— 计分单元测试
// 覆盖：消行计分（100×k），与等级无关
// 被测接口（签名 + 断言要点）：
//   - static int GameRules.ScoreForLines(int lines) —— 传入 0~4，断言返回 0/100/200/300/400
// 依赖：Tetris.Core.Engine.GameRules
// 约定：纯函数，直接断言返回值；验证与等级无关（固定任意 level 比较）
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class ScoreTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 100)]
    [InlineData(2, 200)]
    [InlineData(3, 300)]
    [InlineData(4, 400)]
    public void ScoreForLines_ReturnsHundredPerLine(int lines, int expected)
    {
        Assert.Equal(expected, GameRules.ScoreForLines(lines));
    }

    [Fact]
    public void ScoreForLines_UsesScorePerLineConstant()
    {
        Assert.Equal(100, GameRules.ScorePerLine);

        for (int cleared = 0; cleared <= 4; cleared++)
        {
            Assert.Equal(cleared * GameRules.ScorePerLine, GameRules.ScoreForLines(cleared));
        }
    }

    [Fact]
    public void ClearOneLine_Awards100Points()
    {
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 15 }, holeColumn: 0);
        var state = StateWith(
            board,
            TestSupport.SingleCell(TetrominoType.T, new Position(0, 0)),
            score: 0,
            level: 1,
            linesCleared: 0);
        var engine = new GameEngine(new SequencePieceProvider(TetrominoType.O));

        var after = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(1, after.LinesCleared);
        Assert.Equal(100, after.Score);
        TestSupport.AssertAllEmpty(after.Board);
    }

    [Fact]
    public void ClearOneLine_AtHighLevel_StillAwards100Points()
    {
        // 等级只影响下落速度，不影响单行得分
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 15 }, holeColumn: 0);
        var state = StateWith(
            board,
            TestSupport.SingleCell(TetrominoType.T, new Position(0, 0)),
            score: 1000,
            level: 5,
            linesCleared: 44);
        var engine = new GameEngine(new SequencePieceProvider(TetrominoType.O));

        var after = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(1100, after.Score);
        Assert.Equal(45, after.LinesCleared);
    }

    [Fact]
    public void ClearFourLines_Awards400Points()
    {
        // 第 12~15 行只缺第 2 列，I 竖着从缺口落到底，一次填满四行
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 12, 13, 14, 15 }, holeColumn: 2);
        var current = TetrominoFactory.Create(TetrominoType.I, new Position(0, 0)).Rotate(+1);
        var state = StateWith(board, current, score: 0, level: 1, linesCleared: 0);
        var engine = new GameEngine(new SequencePieceProvider(TetrominoType.O));

        var after = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(4, after.LinesCleared);
        Assert.Equal(400, after.Score);
        Assert.Equal(1, after.Level);
        TestSupport.AssertAllEmpty(after.Board);
    }

    private static GameState StateWith(Board board, Tetromino current, int score, int level, int linesCleared) =>
        new(board, current, TetrominoType.O, score, level, linesCleared, GameStatus.Running);
}
