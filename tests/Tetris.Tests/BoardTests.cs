// =====================================================================
// 文件定位：BoardTests.cs —— 棋盘单元测试
// 覆盖：棋盘尺寸、固定方块写入、越界判断、深拷贝
// 被测接口（签名 + 断言要点）：
//   - Board(int width, int height) —— 构造后断言 Width/Height 等于传入值（用 GameRules 常量）
//   - Board.this[int x, int y] : TetrominoType? —— Lock 后读取，断言格子类型正确；空格为 null
//   - Board.InBounds(int x, int y) : bool —— 边界内/外各取点断言
//   - Board.IsEmpty(int x, int y) : bool —— 空格 true、占用后 false
//   - Board.Lock(Tetromino piece) : void —— 用自定义 Shape 的 Tetromino 覆盖若干格后断言写入
//   - Board.ClearFullLines() : int —— 构造满行后断言返回消除行数
//   - Board.Clone() : Board —— 改副本的格子后断言原棋盘不变
// 依赖：Tetris.Core.Models.Board、Tetris.Core.Engine.GameRules、
//       Tetris.Core.Engine.TetrominoFactory（造方块）、Tetris.Core.Enums.TetrominoType
// 约定：测试不引入随机；棋盘填格通过 Lock 自定义 Shape 的 Tetromino 完成
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class BoardTests
{
    [Fact]
    public void Constructor_KeepsRequestedDimensions()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);

        Assert.Equal(GameRules.BoardWidth, board.Width);
        Assert.Equal(GameRules.BoardHeight, board.Height);
        Assert.Equal(12, board.Width);
        Assert.Equal(16, board.Height);
    }

    [Fact]
    public void NewBoard_HasOnlyEmptyCells()
    {
        var board = new Board(5, 4);

        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                Assert.True(board.IsEmpty(x, y));
                Assert.Null(board[x, y]);
            }
        }
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(11, 15, true)]
    [InlineData(0, 15, true)]
    [InlineData(11, 0, true)]
    [InlineData(-1, 0, false)]
    [InlineData(0, -1, false)]
    [InlineData(12, 0, false)]
    [InlineData(0, 16, false)]
    [InlineData(12, 16, false)]
    public void InBounds_MatchesBoardEdges(int x, int y, bool expected)
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);

        Assert.Equal(expected, board.InBounds(x, y));
    }

    [Fact]
    public void Lock_WritesEveryPieceCellWithItsType()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        // 相对点阵：T 形，锚点 (3,4)
        var piece = TestSupport.Piece(
            TetrominoType.T,
            new Position(3, 4),
            new Position(1, 0),
            new Position(0, 1),
            new Position(1, 1),
            new Position(2, 1));

        board.Lock(piece);

        Assert.Equal(TetrominoType.T, board[4, 4]);
        Assert.Equal(TetrominoType.T, board[3, 5]);
        Assert.Equal(TetrominoType.T, board[4, 5]);
        Assert.Equal(TetrominoType.T, board[5, 5]);
        Assert.True(board.IsEmpty(4, 3));
        Assert.Null(board[0, 0]);
    }

    [Fact]
    public void Lock_IgnoresCellsOutsideTheBoard()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        var piece = TestSupport.Piece(
            TetrominoType.L,
            new Position(11, 15),
            new Position(0, 0),
            new Position(1, 0),   // → (12,15)，越界
            new Position(0, 1));  // → (11,16)，越界

        var exception = Record.Exception(() => board.Lock(piece));

        Assert.Null(exception);
        Assert.Equal(TetrominoType.L, board[11, 15]);
        Assert.False(board.InBounds(12, 15));
        Assert.False(board.InBounds(11, 16));
    }

    [Fact]
    public void Lock_NullPiece_Throws()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);

        Assert.Throws<ArgumentNullException>(() => board.Lock(null!));
    }

    [Fact]
    public void Clone_IsDeepCopy_ModifyingCloneDoesNotAffectOriginal()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        board.Lock(TestSupport.SingleCell(TetrominoType.O, new Position(0, 0)));

        var clone = board.Clone();
        clone.Lock(TestSupport.SingleCell(TetrominoType.I, new Position(1, 1)));

        Assert.True(board.IsEmpty(1, 1));
        Assert.False(clone.IsEmpty(1, 1));
        Assert.Equal(TetrominoType.O, board[0, 0]);
    }

    [Fact]
    public void Clone_IsDeepCopy_ModifyingOriginalDoesNotAffectClone()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        board.Lock(TestSupport.SingleCell(TetrominoType.T, new Position(2, 2)));

        var clone = board.Clone();
        board.Lock(TestSupport.SingleCell(TetrominoType.Z, new Position(3, 3)));

        Assert.True(clone.IsEmpty(3, 3));
        Assert.Equal(TetrominoType.T, clone[2, 2]);
    }

    [Fact]
    public void Clone_CopiesDimensionsAndEveryCell()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        board.Lock(TestSupport.SingleCell(TetrominoType.Z, new Position(2, 3)));
        board.Lock(TestSupport.SingleCell(TetrominoType.S, new Position(9, 12)));

        var clone = board.Clone();

        Assert.Equal(board.Width, clone.Width);
        Assert.Equal(board.Height, clone.Height);
        TestSupport.AssertSameBoard(board, clone);
    }

    [Fact]
    public void ClearFullLines_RemovesFilledRowAndShiftsRowsAbove()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        TestSupport.FillRow(board, 15, TetrominoType.I);
        TestSupport.FillRow(board, 14, TetrominoType.O, holeColumn: 0);

        int cleared = board.ClearFullLines();

        Assert.Equal(1, cleared);
        Assert.Equal(TetrominoType.O, board[1, 15]);   // 第 14 行整体下移到第 15 行
        Assert.True(board.IsEmpty(0, 15));             // 空洞仍在
        Assert.True(board.IsEmpty(1, 14));
        Assert.True(board.IsEmpty(5, 0));
    }
}
