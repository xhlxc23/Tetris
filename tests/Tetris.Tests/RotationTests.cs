// =====================================================================
// 文件定位：RotationTests.cs —— 旋转单元测试
// 覆盖：正常旋转、旋转失败不改变原方块
// 被测接口（签名 + 断言要点）：
//   - Tetromino.Rotate(int direction) : Tetromino —— direction +1 顺时针 / -1 逆时针
//       断言：返回新实例的 Shape/Cells 符合目标旋转态；原实例的 Rotation 与 Shape 不变
//   - Tetromino.Move(int dx, int dy) : Tetromino —— 辅助：平移后再旋转
// 依赖：Tetris.Core.Models.Tetromino、Tetris.Core.Engine.TetrominoFactory、
//       Tetris.Core.Enums.TetrominoType、Tetris.Core.Models.Position
// 约定：用 TetrominoFactory.Create 造方块；不引入随机
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class RotationTests
{
    [Fact]
    public void RotateClockwise_ReturnsNewPieceAndKeepsOriginalUnchanged()
    {
        var piece = TetrominoFactory.Create(TetrominoType.T, new Position(5, 5));
        var originalShape = piece.Shape.ToArray();

        var rotated = piece.Rotate(+1);

        Assert.NotSame(piece, rotated);
        Assert.Equal(0, piece.Rotation);
        Assert.Equal(1, rotated.Rotation);
        Assert.Equal(piece.Position, rotated.Position);
        Assert.Equal(originalShape, piece.Shape);
        Assert.NotEqual(piece.Shape, rotated.Shape);
    }

    [Fact]
    public void RotateCounterClockwise_FromSpawn_ReachesThirdState()
    {
        var piece = TetrominoFactory.Create(TetrominoType.L, new Position(4, 0));

        var rotated = piece.Rotate(-1);

        Assert.Equal(3, rotated.Rotation);
        // 逆时针一次与顺时针三次应得到同一朝向
        var clockwiseThreeTimes = piece.Rotate(+1).Rotate(+1).Rotate(+1);
        Assert.Equal(clockwiseThreeTimes.Shape, rotated.Shape);
    }

    [Theory]
    [InlineData(TetrominoType.I)]
    [InlineData(TetrominoType.O)]
    [InlineData(TetrominoType.T)]
    [InlineData(TetrominoType.S)]
    [InlineData(TetrominoType.Z)]
    [InlineData(TetrominoType.J)]
    [InlineData(TetrominoType.L)]
    public void RotateFourTimes_ReturnsToOriginalShape(TetrominoType type)
    {
        var piece = TetrominoFactory.Create(type, new Position(3, 6));
        var shape = piece.Shape.ToArray();

        var result = piece;
        for (int i = 0; i < 4; i++)
        {
            result = result.Rotate(+1);
        }

        Assert.Equal(0, result.Rotation);
        Assert.Equal(shape, result.Shape);
        Assert.Equal(piece.Cells, result.Cells);
    }

    [Fact]
    public void RotateByZero_ReturnsEquivalentPiece()
    {
        var piece = TetrominoFactory.Create(TetrominoType.S, new Position(2, 2));

        var same = piece.Rotate(0);

        Assert.NotSame(piece, same);
        Assert.Equal(piece.Rotation, same.Rotation);
        Assert.Equal(piece.Shape, same.Shape);
    }

    [Fact]
    public void Rotation_IsNormalizedIntoZeroThroughThree()
    {
        // 只提供单一形状的构造方式可传入任意旋转态，构造时应归一到 0~3
        var shape = new[] { new Position(0, 0), new Position(0, 1) };

        Assert.Equal(3, new Tetromino(TetrominoType.T, new Position(0, 0), -1, shape).Rotation);
        Assert.Equal(3, new Tetromino(TetrominoType.T, new Position(0, 0), 7, shape).Rotation);
        Assert.Equal(0, new Tetromino(TetrominoType.T, new Position(0, 0), 4, shape).Rotation);
        Assert.Equal(1, new Tetromino(TetrominoType.T, new Position(0, 0), 5, shape).Rotation);
    }

    [Fact]
    public void Constructor_CopiesAndProtectsRotationShapes()
    {
        var sourceShape = new[] { new Position(0, 0), new Position(1, 0) };
        IReadOnlyList<Position>[] sourceRotations =
            [sourceShape, sourceShape, sourceShape, sourceShape];

        var piece = new Tetromino(TetrominoType.I, new Position(0, 0), 0, sourceRotations);
        sourceShape[0] = new Position(9, 9);
        sourceRotations[0] = new[] { new Position(8, 8) };

        Assert.Equal(new Position(0, 0), piece.Shape[0]);
        var exposedShape = Assert.IsAssignableFrom<IList<Position>>(piece.Shape);
        Assert.Throws<NotSupportedException>(() => exposedShape[0] = new Position(7, 7));
    }

    [Fact]
    public void T_RotatedClockwise_MatchesExpectedPointSet()
    {
        var piece = TetrominoFactory.Create(TetrominoType.T, new Position(2, 3));

        var rotated = piece.Rotate(+1);

        var expected = new[]
        {
            new Position(1, 0),
            new Position(1, 1),
            new Position(2, 1),
            new Position(1, 2)
        };
        Assert.Equal(expected, rotated.Shape);
        Assert.Equal(
            expected.Select(p => new Position(p.X + 2, p.Y + 3)),
            rotated.Cells);
    }

    [Fact]
    public void O_Rotation_KeepsSameOccupiedCells()
    {
        var piece = TetrominoFactory.Create(TetrominoType.O, new Position(5, 0));
        var cells = piece.Cells.ToArray();

        for (int i = 0; i < 4; i++)
        {
            piece = piece.Rotate(+1);
            Assert.Equal(cells, piece.Cells);
        }
    }

    [Fact]
    public void Cells_AreShapeOffsetsAppliedToPosition()
    {
        var piece = TetrominoFactory.Create(TetrominoType.J, new Position(6, 2));

        Assert.Equal(
            piece.Shape.Select(p => new Position(p.X + 6, p.Y + 2)),
            piece.Cells);
    }

    [Fact]
    public void Rotate_WhenTargetCellsLeaveBoard_IsRejectedAndPieceStays()
    {
        // I 竖放在第 11 列：顺时针会变成横放（x=9..12），最右一格越界 → 旋转失败
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        var current = TetrominoFactory.Create(TetrominoType.I, new Position(9, 0)).Rotate(+1);
        var state = new GameState(
            board,
            current,
            TetrominoType.O,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);
        var engine = new GameEngine(new SequencePieceProvider(TetrominoType.O));
        var cellsBefore = current.Cells.ToArray();

        var after = engine.Step(state, GameCommand.RotateClockwise);

        Assert.Equal(1, after.Current!.Rotation);
        Assert.Equal(current.Position, after.Current.Position);
        Assert.Equal(cellsBefore, after.Current.Cells);
        Assert.Equal(GameStatus.Running, after.Status);
        Assert.True(board.IsEmpty(9, 0));   // 棋盘未被修改
    }

    [Fact]
    public void Rotate_WhenTargetCellsOverlapFixedBlocks_IsRejected()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        // T 在 (4,0) 旋转态 0；堵住旋转态 2 才需要用的 (4,1)
        board.Lock(TestSupport.SingleCell(TetrominoType.O, new Position(4, 1)));
        var current = TetrominoFactory.Create(TetrominoType.T, new Position(4, 0));
        var state = new GameState(
            board,
            current,
            TetrominoType.I,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);
        var engine = new GameEngine(new SequencePieceProvider(TetrominoType.I));

        // 顺时针两次 → 旋转态 2，其中 (0,1) 相对坐标即绝对 (4,1)，已被占用，
        // 因此第二次旋转被拒绝，停在旋转态 1
        var after = engine.Step(engine.Step(state, GameCommand.RotateClockwise), GameCommand.RotateClockwise);

        Assert.Equal(1, after.Current!.Rotation);
    }
}
