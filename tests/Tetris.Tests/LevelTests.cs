// =====================================================================
// 文件定位：LevelTests.cs —— 等级规则单元测试
// 覆盖：累计消行升级、下落速度随等级变化
// 被测接口（签名 + 断言要点）：
//   - static int GameRules.LevelForLines(int totalLines) —— 累计消行数推等级（每 10 行升 1 级）
//   - static int GameRules.DropIntervalMs(int level) —— 等级越高返回间隔越小
//       断言：LevelForLines(0)=1、LevelForLines(10)=2；DropIntervalMs 随 level 单调递减
// 依赖：Tetris.Core.Engine.GameRules
// 约定：纯函数，直接断言返回值
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class LevelTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(19, 2)]
    [InlineData(20, 3)]
    [InlineData(25, 3)]
    [InlineData(99, 10)]
    public void LevelForLines_AddsOneLevelPerTenLines(int totalLines, int expected)
    {
        Assert.Equal(expected, GameRules.LevelForLines(totalLines));
    }

    [Fact]
    public void LevelForLines_UsesLinesPerLevelConstant()
    {
        Assert.Equal(10, GameRules.LinesPerLevel);

        for (int total = 0; total <= 100; total++)
        {
            Assert.Equal(total / GameRules.LinesPerLevel + 1, GameRules.LevelForLines(total));
        }
    }

    [Fact]
    public void DropIntervalMs_LevelOne_EqualsInitialInterval()
    {
        Assert.Equal(800, GameRules.InitialDropIntervalMs);
        Assert.Equal(GameRules.InitialDropIntervalMs, GameRules.DropIntervalMs(1));
    }

    [Fact]
    public void DropIntervalMs_LevelTwo_ScalesByDropSpeedFactor()
    {
        Assert.Equal(0.85, GameRules.DropSpeedFactor, precision: 10);

        int expected = (int)(GameRules.InitialDropIntervalMs * GameRules.DropSpeedFactor);
        Assert.Equal(expected, GameRules.DropIntervalMs(2));
        Assert.Equal(680, GameRules.DropIntervalMs(2));
    }

    [Fact]
    public void DropIntervalMs_BecomesShorterEveryLevel()
    {
        for (int level = 2; level <= 20; level++)
        {
            Assert.True(
                GameRules.DropIntervalMs(level) < GameRules.DropIntervalMs(level - 1),
                $"第 {level} 级的间隔应短于第 {level - 1} 级");
        }
    }

    [Fact]
    public void DropIntervalMs_StaysPositiveAndBelowInitialInterval()
    {
        for (int level = 1; level <= 20; level++)
        {
            int interval = GameRules.DropIntervalMs(level);
            Assert.InRange(interval, 1, GameRules.InitialDropIntervalMs);
        }
    }

    [Fact]
    public void ClearingTenthLine_LevelsUp()
    {
        // 已累计 9 行，再消 1 行 → 10 行 → 2 级
        var board = TestSupport.BoardWithRowsExceptColumn(new[] { 15 }, holeColumn: 0);
        var state = new GameState(
            board,
            TestSupport.SingleCell(TetrominoType.O, new Position(0, 0)),
            TetrominoType.T,
            score: 900,
            level: 1,
            linesCleared: 9,
            status: GameStatus.Running);
        var engine = new GameEngine(new SequencePieceProvider(TetrominoType.T));

        var after = engine.Step(state, GameCommand.HardDrop);

        Assert.Equal(10, after.LinesCleared);
        Assert.Equal(2, after.Level);
        Assert.Equal(1000, after.Score);
    }

    [Fact]
    public void LevelUp_ShortensDropInterval()
    {
        int before = GameRules.DropIntervalMs(GameRules.LevelForLines(9));
        int after = GameRules.DropIntervalMs(GameRules.LevelForLines(10));

        Assert.Equal(1, GameRules.LevelForLines(9));
        Assert.Equal(2, GameRules.LevelForLines(10));
        Assert.True(after < before);
    }
}
