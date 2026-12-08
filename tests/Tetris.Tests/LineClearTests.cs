// =====================================================================
// 文件定位：LineClearTests.cs —— 消行单元测试
// 覆盖：单行、双行、多行消除及返回行数
// 被测接口（签名 + 断言要点）：
//   - Board.ClearFullLines() : int —— 构造含满行的棋盘，断言返回消除行数与上方下移正确
//   - Board.Lock(Tetromino piece) : void —— 用自定义 Shape 覆盖整行来构造满行
// 依赖：Tetris.Core.Models.Board、Tetris.Core.Models.Tetromino、
//       Tetris.Core.Models.Position、Tetris.Core.Enums.TetrominoType
// 约定：直接 new Tetromino(type, pos, 0, customCells) 构造覆盖整行的方块来填棋盘
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class LineClearTests
{
    private static Board NewBoard() => new(GameRules.BoardWidth, GameRules.BoardHeight);

    [Fact]
    public void NoFullRows_ReturnsZeroAndLeavesBoardUntouched()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 15, TetrominoType.T, holeColumn: 0);   // 缺一格，不满
        board.Lock(TestSupport.SingleCell(TetrominoType.L, new Position(4, 10)));
        string before = TestSupport.Snapshot(board);

        int cleared = board.ClearFullLines();

        Assert.Equal(0, cleared);
        Assert.Equal(before, TestSupport.Snapshot(board));
    }

    [Fact]
    public void IncompleteRow_IsNotCleared()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 14, TetrominoType.O, holeColumn: 5);
        TestSupport.FillRow(board, 15, TetrominoType.I);

        int cleared = board.ClearFullLines();

        Assert.Equal(1, cleared);
        // 第 14 行（缺一格）保留并下移到第 15 行，空洞仍在
        Assert.Equal(TetrominoType.O, board[0, 15]);
        Assert.True(board.IsEmpty(5, 15));
    }

    [Fact]
    public void SingleFullRow_ReturnsOneAndShiftsRowsAboveDown()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 15, TetrominoType.I);
        board.Lock(TestSupport.SingleCell(TetrominoType.J, new Position(3, 14)));

        int cleared = board.ClearFullLines();

        Assert.Equal(1, cleared);
        Assert.Equal(TetrominoType.J, board[3, 15]);
        Assert.Equal(1, TestSupport.CountCells(board));
        Assert.True(board.IsEmpty(3, 14));
        Assert.True(board.IsEmpty(3, 13));
    }

    [Fact]
    public void TwoFullRows_ReturnsTwo()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 14, TetrominoType.I);
        TestSupport.FillRow(board, 15, TetrominoType.O);
        board.Lock(TestSupport.SingleCell(TetrominoType.T, new Position(0, 13)));

        int cleared = board.ClearFullLines();

        Assert.Equal(2, cleared);
        Assert.Equal(TetrominoType.T, board[0, 15]);   // 标记下移两行
        Assert.Equal(1, TestSupport.CountCells(board));
        Assert.True(board.IsEmpty(0, 14));
        Assert.True(board.IsEmpty(0, 13));
    }

    [Fact]
    public void NonContiguousFullRows_ReturnsTwoAndPreservesRowOrder()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 12, TetrominoType.I);
        TestSupport.FillRow(board, 14, TetrominoType.O);
        board.Lock(TestSupport.SingleCell(TetrominoType.J, new Position(0, 11)));   // 上方标记 A
        board.Lock(TestSupport.SingleCell(TetrominoType.L, new Position(1, 13)));   // 中间标记 B

        int cleared = board.ClearFullLines();

        Assert.Equal(2, cleared);
        // 消两行后整体压紧：A 落在第 13 行、B 落在第 14 行，相对顺序不变
        Assert.Equal(TetrominoType.J, board[0, 13]);
        Assert.Equal(TetrominoType.L, board[1, 14]);
        Assert.Equal(2, TestSupport.CountCells(board));
        Assert.True(board.IsEmpty(0, 15));
    }

    [Fact]
    public void FourFullRows_ReturnsFourAndEmptiesBoard()
    {
        var board = NewBoard();
        foreach (int row in new[] { 12, 13, 14, 15 })
        {
            TestSupport.FillRow(board, row, TetrominoType.Z);
        }

        int cleared = board.ClearFullLines();

        Assert.Equal(4, cleared);
        TestSupport.AssertAllEmpty(board);
    }

    [Fact]
    public void FullTopRow_ReturnsOneAndEmptiesBoard()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 0, TetrominoType.S);

        int cleared = board.ClearFullLines();

        Assert.Equal(1, cleared);
        TestSupport.AssertAllEmpty(board);
    }

    [Fact]
    public void ClearFullLines_PreservesCellsAboveTheClearedBlock()
    {
        var board = NewBoard();
        TestSupport.FillRow(board, 15, TetrominoType.I);
        board.Lock(TestSupport.SingleCell(TetrominoType.L, new Position(11, 0)));    // 顶部标记

        int cleared = board.ClearFullLines();

        Assert.Equal(1, cleared);
        // 消掉最底行后，顶部第 0 行的标记只下移一行
        Assert.Equal(TetrominoType.L, board[11, 1]);
        Assert.Equal(1, TestSupport.CountCells(board));
        Assert.True(board.IsEmpty(11, 0));
    }
}
