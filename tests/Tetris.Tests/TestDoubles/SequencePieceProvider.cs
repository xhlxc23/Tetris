// =====================================================================
// 文件定位：SequencePieceProvider.cs —— 测试用固定序列方块提供器
// 功能定义：
//   - 按给定序列依次吐出方块类型，使测试不依赖随机、完全可预期
// 依赖接口用法（本文件实现的外部接口）：
//   - IPieceProvider（Interfaces）—— 实现其契约，必须提供：
//       TetrominoType Next()；序列耗尽策略在本类内决定
//   - TetrominoType（Enums）—— Next() 的返回类型
// 对外接口：
//   - SequencePieceProvider(params TetrominoType[] sequence)
//       参数：sequence 固定方块序列（可变参数，也可传数组）；内部拷贝，调用方后续修改不影响
//   - TetrominoType Next() : TetrominoType —— 按顺序取下一个；序列耗尽后从头循环
//   - int Count { get; } —— 固定序列的长度（只读，便于测试断言）
// 关键约定：
//   - 仅用于测试，不进入生产代码（生产用 SeededPieceProvider）；保证测试完全可预期
//   - 耗尽策略：循环。即第 n 次调用返回 sequence[n % Count]；
//     这样测试可以反复取方块，不必精确计算引擎会取几次
//   - 构造时传空序列视为编程错误，直接抛 ArgumentException（循环没有意义）
// 怎么用（用法示例）：
//   var provider = new SequencePieceProvider(TetrominoType.T, TetrominoType.I);
//   TetrominoType first = provider.Next(); // T
//   var engine = new GameEngine(provider); // 注入引擎，得到可预期的序列
// =====================================================================

using Tetris.Core.Enums;
using Tetris.Core.Interfaces;

namespace Tetris.Tests.TestDoubles;

public sealed class SequencePieceProvider : IPieceProvider
{
    private readonly TetrominoType[] _sequence;
    private int _index;

    public SequencePieceProvider(params TetrominoType[] sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        if (sequence.Length == 0)
        {
            throw new ArgumentException("固定序列不能为空。", nameof(sequence));
        }

        // 内部拷贝：调用方之后修改原数组不会影响已构造的提供器
        _sequence = (TetrominoType[])sequence.Clone();
    }

    /// <summary>固定序列的长度（一个循环内可取的方块个数）。</summary>
    public int Count => _sequence.Length;

    public TetrominoType Next()
    {
        // 约定：序列耗尽后从头循环，测试可无限取用
        TetrominoType next = _sequence[_index];
        _index = (_index + 1) % _sequence.Length;
        return next;
    }
}
