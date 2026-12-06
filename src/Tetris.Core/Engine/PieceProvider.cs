// =====================================================================
// 文件定位：PieceProvider.cs —— 带种子的 7-bag 方块提供器
// 功能定义：
//   - 以 7-bag 算法产出方块类型；同一 seed 产出同一序列
// 依赖接口用法（本文件实现/引用的外部接口）：
//   - IPieceProvider（Interfaces）—— 本类实现该接口，必须提供：
//       TetrominoType Next()；随机数只允许在此实现内产生
//   - TetrominoType（Enums）—— Next() 的返回类型
// 对外接口：
//   - SeededPieceProvider(int seed)
//       参数：seed 随机种子；同 seed 必产出同一序列
//   - Seed : int —— 只读，构造时传入的种子
//   - TetrominoType Next() : TetrominoType —— 返回下一个方块类型，每次调用推进序列
// 关键约定：
//   - 7-bag：每 7 个方块为一组，组内七种各出现一次（公平且便于测试）
//   - 确定性：同 seed 同序列，是回放可复现的前提；随机只来自这里
// 怎么用（用法示例）：
//   var provider = new SeededPieceProvider(1234);
//   TetrominoType t = provider.Next();          // 每次调用推进序列
//   var engine = new GameEngine(provider);      // 注入引擎
// =====================================================================

using System;
using System.Collections.Generic;
using Tetris.Core.Enums;
using Tetris.Core.Interfaces;

namespace Tetris.Core.Engine;

public sealed class SeededPieceProvider : IPieceProvider
{
    // 7-bag 的七种类型，每袋装满后洗牌一次
    private static readonly TetrominoType[] AllTypes =
    {
        TetrominoType.I, TetrominoType.O, TetrominoType.T,
        TetrominoType.S, TetrominoType.Z, TetrominoType.J, TetrominoType.L
    };

    private readonly Random _random;
    private readonly List<TetrominoType> _bag = new();
    private int _bagIndex;

    public int Seed { get; }

    public SeededPieceProvider(int seed)
    {
        Seed = seed;
        // 用固定 seed 创建唯一 Random 实例：同 seed → 同序列（回放确定性的基础）
        _random = new Random(seed);
        RefillBag();
    }

    public TetrominoType Next()
    {
        // 当前袋取完则重新装袋洗牌，保证每 7 个方块内七种各出现一次
        if (_bagIndex >= _bag.Count)
        {
            RefillBag();
        }

        return _bag[_bagIndex++];
    }

    private void RefillBag()
    {
        _bag.Clear();
        _bag.AddRange(AllTypes);

        // Fisher-Yates 洗牌：仅依赖 _random，同 seed 必产同一排列
        for (int i = _bag.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
        }

        _bagIndex = 0;
    }
}
