// =====================================================================
// 文件定位：CollisionTests.cs —— 碰撞检测单元测试
// 覆盖：左右边界、底部越界、与固定方块重叠
// 被测接口（签名 + 断言要点）：
//   - static bool CollisionDetector.CanPlace(Board board, IEnumerable<Position> cells)
//       入参：空棋盘 new Board(w,h) + 一组绝对坐标；断言合法位置 true、越界/重叠 false
// 依赖：Tetris.Core.Engine.CollisionDetector、Tetris.Core.Models.Board、
//       Tetris.Core.Models.Position、Tetris.Core.Engine.GameRules
// 约定：直接构造 Position 列表作 cells，不依赖随机
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class CollisionTests
{
    private static Board EmptyBoard() => new(GameRules.BoardWidth, GameRules.BoardHeight);

    [Fact]
    public void CanPlace_ValidCellsOnEmptyBoard_ReturnsTrue()
    {
        var board = EmptyBoard();
        var cells = new[]
        {
            new Position(0, 0),
            new Position(5, 7),
            new Position(11, 15)
        };

        Assert.True(CollisionDetector.CanPlace(board, cells));
    }

    [Fact]
    public void CanPlace_FreshlySpawnedPiece_ReturnsTrue()
    {
        var board = EmptyBoard();
        var piece = TetrominoFactory.Create(TetrominoType.I, new Position(4, 0));

        Assert.True(CollisionDetector.CanPlace(board, piece.Cells));
    }

    [Theory]
    [InlineData(-1, 5)]   // 左越界
    [InlineData(12, 5)]   // 右越界
    [InlineData(5, -1)]   // 上越界
    [InlineData(5, 16)]   // 底越界
    public void CanPlace_OutOfBoundsCell_ReturnsFalse(int x, int y)
    {
        var board = EmptyBoard();

        Assert.False(CollisionDetector.CanPlace(board, new[] { new Position(x, y) }));
    }

    [Fact]
    public void CanPlace_OverlappingFixedCell_ReturnsFalse()
    {
        var board = EmptyBoard();
        board.Lock(TestSupport.SingleCell(TetrominoType.T, new Position(5, 5)));

        Assert.False(CollisionDetector.CanPlace(board, new[] { new Position(5, 5) }));
    }

    [Fact]
    public void CanPlace_OneBadCellAmongMany_ReturnsFalse()
    {
        var board = EmptyBoard();
        board.Lock(TestSupport.SingleCell(TetrominoType.Z, new Position(7, 3)));
        var cells = new[]
        {
            new Position(1, 1),
            new Position(2, 1),
            new Position(7, 3),   // 与已固定方块重叠
            new Position(3, 1)
        };

        Assert.False(CollisionDetector.CanPlace(board, cells));
    }

    [Fact]
    public void CanPlace_EmptyCellCollection_ReturnsTrue()
    {
        // 约定：空集合视为“没有格子需要放”，返回 true
        Assert.True(CollisionDetector.CanPlace(EmptyBoard(), Array.Empty<Position>()));
    }

    [Fact]
    public void CanPlace_DoesNotModifyBoard()
    {
        var board = EmptyBoard();
        board.Lock(TestSupport.SingleCell(TetrominoType.J, new Position(2, 2)));
        string before = TestSupport.Snapshot(board);

        CollisionDetector.CanPlace(board, new[] { new Position(2, 3), new Position(2, 2) });

        Assert.Equal(before, TestSupport.Snapshot(board));
    }

    [Fact]
    public void CanPlace_NullBoard_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => CollisionDetector.CanPlace(null!, new[] { new Position(0, 0) }));
    }

    [Fact]
    public void CanPlace_NullCells_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CollisionDetector.CanPlace(EmptyBoard(), null!));
    }
}
