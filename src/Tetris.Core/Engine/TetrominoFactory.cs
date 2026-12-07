// =====================================================================
// 文件定位：TetrominoFactory.cs —— 方块工厂
// 功能定义：
//   - 维护七种方块的形状（含 4 个旋转态点阵），在出生位置创建方块
// 依赖接口用法（本文件实际调用的外部接口）：
//   - TetrominoType（Enums）—— 按 type 查预定义形状表
//   - Position（Models）—— 作为方块锚点：new Position(spawn.X, spawn.Y)
//   - Tetromino 构造函数（Models）—— new Tetromino(type, position, rotation, rotationShapes)
//       参数：type 种类；position 锚点；rotation 初始旋转态 0；rotationShapes 4 个旋转态点阵
// 对外接口：
//   - static Tetromino Create(TetrominoType type, Position spawn)
//       参数：type 要创建的方块种类；spawn 出生位置（包围盒左上角坐标）
//       返回：旋转态为 0 的新方块实例；七种形状与 4 个旋转态点阵由本类预定义
// 关键约定：
//   - 旋转采用预定义点阵（4 个旋转态），不做矩阵运算
//   - 不实现 wall kick：贴墙/重叠时旋转直接失败（由引擎回退）
//   - 出生位置与初始旋转态由本类约定：一律旋转态 0，spawn 是包围盒左上角
//   - 点阵坐标为包围盒内的相对坐标，原点在左上角，X 向右、Y 向下
// 怎么用（用法示例）：
//   var piece = TetrominoFactory.Create(TetrominoType.I, new Position(5, 0));
//   var rotated = piece.Rotate(+1); // 后续用 piece.Move/Rotate 平移旋转
// =====================================================================

using Tetris.Core.Enums;
using Tetris.Core.Models;

namespace Tetris.Core.Engine;

public static class TetrominoFactory
{
    /// <summary>初始旋转态：所有方块均以该朝向出生。</summary>
    private const int SpawnRotation = 0;

    /// <summary>I：包围盒 4×4，长条。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> I = Rotations(
        new[] { P(0, 1), P(1, 1), P(2, 1), P(3, 1) },   // 0 横放，位于第 1 行
        new[] { P(2, 0), P(2, 1), P(2, 2), P(2, 3) },   // 1 竖放，位于第 2 列
        new[] { P(0, 2), P(1, 2), P(2, 2), P(3, 2) },   // 2 横放，位于第 2 行
        new[] { P(1, 0), P(1, 1), P(1, 2), P(1, 3) });  // 3 竖放，位于第 1 列

    /// <summary>O：包围盒 2×2，旋转后形状不变。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> O = Rotations(
        new[] { P(0, 0), P(1, 0), P(0, 1), P(1, 1) },
        new[] { P(0, 0), P(1, 0), P(0, 1), P(1, 1) },
        new[] { P(0, 0), P(1, 0), P(0, 1), P(1, 1) },
        new[] { P(0, 0), P(1, 0), P(0, 1), P(1, 1) });

    /// <summary>T：包围盒 3×3，T 形。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> T = Rotations(
        new[] { P(1, 0), P(0, 1), P(1, 1), P(2, 1) },   // 0 尖朝上
        new[] { P(1, 0), P(1, 1), P(2, 1), P(1, 2) },   // 1 尖朝右
        new[] { P(0, 1), P(1, 1), P(2, 1), P(1, 2) },   // 2 尖朝下
        new[] { P(1, 0), P(0, 1), P(1, 1), P(1, 2) });  // 3 尖朝左

    /// <summary>S：包围盒 3×3，S 形。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> S = Rotations(
        new[] { P(1, 0), P(2, 0), P(0, 1), P(1, 1) },   // 0 上右、下左
        new[] { P(1, 0), P(1, 1), P(2, 1), P(2, 2) },   // 1 竖放
        new[] { P(1, 1), P(2, 1), P(0, 2), P(1, 2) },   // 2 上右、下左（下移一行）
        new[] { P(0, 0), P(0, 1), P(1, 1), P(1, 2) });  // 3 竖放（左移一列）

    /// <summary>Z：包围盒 3×3，Z 形。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> Z = Rotations(
        new[] { P(0, 0), P(1, 0), P(1, 1), P(2, 1) },   // 0 上左、下右
        new[] { P(2, 0), P(1, 1), P(2, 1), P(1, 2) },   // 1 竖放
        new[] { P(0, 1), P(1, 1), P(1, 2), P(2, 2) },   // 2 上左、下右（下移一行）
        new[] { P(1, 0), P(0, 1), P(1, 1), P(0, 2) });  // 3 竖放（左移一列）

    /// <summary>J：包围盒 3×3，左钩形。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> J = Rotations(
        new[] { P(0, 0), P(0, 1), P(1, 1), P(2, 1) },   // 0 钩在左上
        new[] { P(1, 0), P(2, 0), P(1, 1), P(1, 2) },   // 1 钩在右上
        new[] { P(0, 1), P(1, 1), P(2, 1), P(2, 2) },   // 2 钩在右下
        new[] { P(1, 0), P(1, 1), P(0, 2), P(1, 2) });  // 3 钩在左下

    /// <summary>L：包围盒 3×3，右钩形。</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> L = Rotations(
        new[] { P(2, 0), P(0, 1), P(1, 1), P(2, 1) },   // 0 钩在右上
        new[] { P(1, 0), P(1, 1), P(1, 2), P(2, 2) },   // 1 钩在右下
        new[] { P(0, 1), P(1, 1), P(2, 1), P(0, 2) },   // 2 钩在左下
        new[] { P(0, 0), P(1, 0), P(1, 1), P(1, 2) });  // 3 钩在左上

    /// <summary>
    /// 在 <paramref name="spawn"/> 处、以旋转态 0 创建指定类型的方块。
    /// spawn 为包围盒左上角所在的棋盘坐标。
    /// </summary>
    public static Tetromino Create(TetrominoType type, Position spawn) =>
        new(type, spawn, SpawnRotation, TableFor(type));

    /// <summary>按类型取出 4 个旋转态的预定义点阵。</summary>
    private static IReadOnlyList<IReadOnlyList<Position>> TableFor(TetrominoType type) => type switch
    {
        TetrominoType.I => I,
        TetrominoType.O => O,
        TetrominoType.T => T,
        TetrominoType.S => S,
        TetrominoType.Z => Z,
        TetrominoType.J => J,
        TetrominoType.L => L,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "未知的方块类型。")
    };

    /// <summary>把 4 个旋转态点阵打包为只读结构，避免调用处重复写类型。</summary>
    private static IReadOnlyList<IReadOnlyList<Position>> Rotations(
        Position[] state0,
        Position[] state1,
        Position[] state2,
        Position[] state3) =>
        new[] { state0, state1, state2, state3 };

    /// <summary>点阵坐标的简写构造。</summary>
    private static Position P(int x, int y) => new(x, y);
}
