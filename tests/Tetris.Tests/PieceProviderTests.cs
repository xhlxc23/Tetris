// =====================================================================
// 文件定位：PieceProviderTests.cs —— 方块提供器单元测试
// 覆盖：同 seed 产生同序列、7-bag 每轮七种各出现一次
// 被测接口（签名 + 断言要点）：
//   - SeededPieceProvider(int seed) —— 构造；同 seed 断言 Seed 属性一致
//   - TetrominoType Next() : TetrominoType —— 连续调用，断言同 seed 产出同一序列
//       断言 7-bag：每 7 个为一组，组内七种各出现一次；多次调用各类型频次均衡
// 依赖：Tetris.Core.Engine.SeededPieceProvider、Tetris.Core.Enums.TetrominoType
// 约定：不依赖墙钟；用固定 seed 保证可重复
// =====================================================================

using Tetris.Core.Engine;
using Tetris.Core.Enums;

namespace Tetris.Tests;

public class PieceProviderTests
{
    private static TetrominoType[] Take(int seed, int count)
    {
        var provider = new SeededPieceProvider(seed);
        var result = new TetrominoType[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = provider.Next();
        }

        return result;
    }

    [Fact]
    public void Seed_IsExposed()
    {
        Assert.Equal(1234, new SeededPieceProvider(1234).Seed);
        Assert.Equal(0, new SeededPieceProvider(0).Seed);
    }

    [Fact]
    public void SameSeed_ProducesIdenticalSequence()
    {
        var first = Take(seed: 20240607, count: 70);
        var second = Take(seed: 20240607, count: 70);

        Assert.Equal(first, second);
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentSequences()
    {
        var first = Take(seed: 1, count: 21);
        var second = Take(seed: 2, count: 21);

        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(1234)]
    [InlineData(987654)]
    public void EachGroupOfSeven_ContainsAllSevenTypesExactlyOnce(int seed)
    {
        var provider = new SeededPieceProvider(seed);
        var allTypes = Enum.GetValues<TetrominoType>();

        for (int bag = 0; bag < 10; bag++)
        {
            var types = new TetrominoType[7];
            for (int i = 0; i < types.Length; i++)
            {
                types[i] = provider.Next();
            }

            Assert.Equal(7, types.Distinct().Count());
            Assert.Equal(allTypes.OrderBy(t => t), types.OrderBy(t => t));
        }
    }

    [Fact]
    public void SevenBagGroups_AreIndependentOfEachOther()
    {
        // 连续 14 次应是两袋，每袋内部七种各一次
        var sequence = Take(seed: 777, count: 14);

        foreach (var bag in new[] { sequence.Take(7), sequence.Skip(7) })
        {
            Assert.Equal(7, bag.Distinct().Count());
            Assert.Equal(Enum.GetValues<TetrominoType>().OrderBy(t => t), bag.OrderBy(t => t));
        }
    }

    [Fact]
    public void EachTypeAppearsExactlyOncePerBag_OverManyDraws()
    {
        const int bags = 100;
        var sequence = Take(seed: 31415, count: bags * 7);

        foreach (TetrominoType type in Enum.GetValues<TetrominoType>())
        {
            Assert.Equal(bags, sequence.Count(t => t == type));
        }
    }
}
