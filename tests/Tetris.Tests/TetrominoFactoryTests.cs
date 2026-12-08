// =====================================================================
// 文件定位：TetrominoFactoryTests.cs —— 方块工厂单元测试
// 覆盖：七种方块形状点阵正确、旋转态数量正确
// 被测接口（签名 + 断言要点）：
//   - static Tetromino TetrominoFactory.Create(TetrominoType type, Position spawn)
//       断言：返回方块的 Type/Position 与传入一致；每种类型 Shape 格数正确（I=4 等）
//   - Tetromino.Rotate(int direction) : Tetromino —— 断言四次 +1 旋转回到原形状
// 依赖：Tetris.Core.Engine.TetrominoFactory、Tetris.Core.Models.Tetromino、
//       Tetris.Core.Models.Position、Tetris.Core.Enums.TetrominoType
// 约定：纯构造与变换，不引入随机
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Tests.TestDoubles;

namespace Tetris.Tests;

public class TetrominoFactoryTests
{
    public static TheoryData<TetrominoType> AllTypes =>
        new()
        {
            TetrominoType.I,
            TetrominoType.O,
            TetrominoType.T,
            TetrominoType.S,
            TetrominoType.Z,
            TetrominoType.J,
            TetrominoType.L
        };

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void Create_SetsTypePositionAndSpawnRotation(TetrominoType type)
    {
        var piece = TetrominoFactory.Create(type, new Position(4, 2));

        Assert.Equal(type, piece.Type);
        Assert.Equal(new Position(4, 2), piece.Position);
        Assert.Equal(0, piece.Rotation);
        Assert.Equal(4, piece.Shape.Count);
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void Create_EveryTypeHasFourCellsInsideBoundingBox(TetrominoType type)
    {
        var piece = TetrominoFactory.Create(type, new Position(0, 0));

        for (int rotation = 0; rotation < 4; rotation++)
        {
            Assert.Equal(4, piece.Shape.Count);
            Assert.Equal(4, piece.Shape.Distinct().Count());
            Assert.All(piece.Shape, cell =>
            {
                Assert.InRange(cell.X, 0, 3);
                Assert.InRange(cell.Y, 0, 3);
            });

            piece = piece.Rotate(+1);
        }
    }

    [Fact]
    public void I_HorizontalSpawn_IsFourCellsInOneRow()
    {
        var piece = TetrominoFactory.Create(TetrominoType.I, new Position(0, 0));

        Assert.All(piece.Shape, cell => Assert.Equal(1, cell.Y));
        Assert.Equal(new[] { 0, 1, 2, 3 }, piece.Shape.Select(cell => cell.X).OrderBy(x => x));
    }

    [Fact]
    public void O_Spawn_IsTwoByTwoSquare()
    {
        var piece = TetrominoFactory.Create(TetrominoType.O, new Position(0, 0));

        Assert.Equal(
            new[]
            {
                new Position(0, 0),
                new Position(1, 0),
                new Position(0, 1),
                new Position(1, 1)
            }.OrderBy(p => p.Y).ThenBy(p => p.X),
            piece.Shape.OrderBy(p => p.Y).ThenBy(p => p.X));
    }

    [Fact]
    public void T_Spawn_HasThreeCellBarAndCenterNub()
    {
        var piece = TetrominoFactory.Create(TetrominoType.T, new Position(0, 0));

        Assert.Equal(3, piece.Shape.Count(cell => cell.Y == 1));       // 下面一排 3 格
        Assert.Single(piece.Shape, cell => cell.Y == 0);                // 上面 1 格
        Assert.Contains(new Position(1, 0), piece.Shape);               // 且位于中间
    }

    [Fact]
    public void SpawnShapes_HaveExpectedBoundingBoxes()
    {
        var i = TetrominoFactory.Create(TetrominoType.I, new Position(0, 0)).Shape;
        Assert.Equal(4, i.Max(p => p.X) - i.Min(p => p.X) + 1);
        Assert.Equal(1, i.Max(p => p.Y) - i.Min(p => p.Y) + 1);

        var o = TetrominoFactory.Create(TetrominoType.O, new Position(0, 0)).Shape;
        Assert.Equal(2, o.Max(p => p.X) - o.Min(p => p.X) + 1);
        Assert.Equal(2, o.Max(p => p.Y) - o.Min(p => p.Y) + 1);

        foreach (TetrominoType type in new[] { TetrominoType.T, TetrominoType.S, TetrominoType.Z, TetrominoType.J, TetrominoType.L })
        {
            var shape = TetrominoFactory.Create(type, new Position(0, 0)).Shape;
            Assert.Equal(3, shape.Max(p => p.X) - shape.Min(p => p.X) + 1);
            Assert.Equal(2, shape.Max(p => p.Y) - shape.Min(p => p.Y) + 1);
        }
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void RotatingFourTimes_ReturnsToSpawnShape(TetrominoType type)
    {
        var piece = TetrominoFactory.Create(type, new Position(1, 1));
        var shape = piece.Shape.ToArray();
        var cells = piece.Cells.ToArray();

        var result = piece;
        for (int i = 0; i < 4; i++)
        {
            result = result.Rotate(+1);
        }

        Assert.Equal(0, result.Rotation);
        Assert.Equal(shape, result.Shape);
        Assert.Equal(cells, result.Cells);
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void RotationStates_AreFourDistinctShapesExceptO(TetrominoType type)
    {
        var piece = TetrominoFactory.Create(type, new Position(0, 0));
        var shapes = new List<string>();

        for (int i = 0; i < 4; i++)
        {
            shapes.Add(string.Join(";", piece.Shape.Select(cell => $"{cell.X},{cell.Y}")));
            piece = piece.Rotate(+1);
        }

        int expectedStateCount = type == TetrominoType.O ? 1 : 4;
        Assert.Equal(expectedStateCount, shapes.Distinct().Count());
    }

    [Fact]
    public void RotationTable_WithoutFourStates_IsRejected()
    {
        var onlyOneState = new[] { new[] { new Position(0, 0) } };

        Assert.Throws<ArgumentException>(
            () => new Tetromino(TetrominoType.T, new Position(0, 0), 0, onlyOneState));
    }

    [Fact]
    public void Create_UnknownType_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TetrominoFactory.Create((TetrominoType)999, new Position(0, 0)));
    }
}
