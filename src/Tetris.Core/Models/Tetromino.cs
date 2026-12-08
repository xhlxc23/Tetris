// =====================================================================
// 文件定位：Tetromino.cs —— 方块（形状 + 位置 + 旋转态）
// 功能定义：
//   - 描述一个活动方块：类型、位置、旋转态，以及当前旋转态占用的格子
// 依赖接口用法（本文件引用的外部类型与方式）：
//   - TetrominoType（Enums）—— 方块种类枚举（I/O/T/S/Z/J/L）
//       用法：作为 Type 属性的类型，以及工厂按种类取形状的索引
//   - Position（Models）—— readonly record struct Position(int X, int Y)，值语义
//       用法：new Position(5, 0) 构造；p with { Y = p.Y + 1 } 生成下移坐标
//   - 说明：本文件不调用其他文件的方法，仅声明式引用以上两个类型，
//           4 个旋转态点阵由 TetrominoFactory 在创建时传入（Models 层不依赖 Engine 层）
// 对外接口：
//   - Tetromino(TetrominoType type, Position position, int rotation,
//               IReadOnlyList<Position> shape)
//       参数：type 方块种类；position 锚点位置（左上角）；rotation 旋转态 0~3；
//             shape 当前旋转态的相对坐标点阵（相对 position）
//       说明：只提供单一形状，该形状会铺满 4 个旋转态，Rotate 不改变点阵；
//             标准七种方块请走 TetrominoFactory.Create
//   - Tetromino(TetrominoType type, Position position, int rotation,
//               IReadOnlyList<IReadOnlyList<Position>> rotationShapes)
//       参数：rotationShapes 按旋转态 0~3 排列的 4 组点阵（长度必须为 4）
//       说明：工厂使用此构造；Rotate 只在已持有的点阵间切换索引
//   - Type : TetrominoType —— 只读，方块种类
//   - Position : Position —— 只读，锚点位置
//   - Rotation : int —— 只读，旋转态 0~3（构造时自动归一到该范围）
//   - Shape : IReadOnlyList<Position> —— 只读，当前旋转态的相对坐标
//   - Cells : IEnumerable<Position> —— 只读，当前旋转态的绝对坐标（Shape + Position）
//   - Move(int dx, int dy) : Tetromino —— 平移 dx 列 / dy 行，返回新实例，原实例不变
//   - Rotate(int direction) : Tetromino —— direction +1 顺时针 / -1 逆时针，返回新实例
//   - Clone() : Tetromino —— 返回与本实例状态相同的新实例
// 关键约定：
//   - 不可变：Move/Rotate 不修改原方块；失败时由引擎决定不采用返回的新实例
//   - Shape 为相对 Position 的坐标；七种形状与 4 个旋转态由 TetrominoFactory 预定义
//   - Rotate 只切换旋转态索引，不做矩阵运算，也不产生新的形状数据；
//     贴墙/重叠的合法性由引擎用 CollisionDetector 校验后决定是否采用
// 怎么用（用法示例）：
//   var piece = TetrominoFactory.Create(TetrominoType.T, new Position(5, 0));
//   var moved   = piece.Move(-1, 0);   // 左移一格，返回新实例，piece 不变
//   var rotated = piece.Rotate(+1);    // 顺时针旋转，返回新实例
//   foreach (var cell in piece.Cells) { /* 当前旋转态的绝对坐标 */ }
// =====================================================================

using Tetris.Core.Enums;

namespace Tetris.Core.Models;

public sealed class Tetromino
{
    /// <summary>旋转态数量：0 = 初始朝向，1 = 顺时针 90°，2 = 180°，3 = 逆时针 90°。</summary>
    private const int RotationStateCount = 4;

    /// <summary>四个旋转态的相对坐标点阵，索引即旋转态；内容不可变，可安全共享。</summary>
    private readonly IReadOnlyList<IReadOnlyList<Position>> _rotationShapes;

    public TetrominoType Type { get; }
    public Position Position { get; }
    public int Rotation { get; }

    /// <summary>当前旋转态的相对坐标点阵。</summary>
    public IReadOnlyList<Position> Shape => _rotationShapes[Rotation];

    public Tetromino(TetrominoType type, Position position, int rotation, IReadOnlyList<Position> shape)
        : this(type, position, rotation, RepeatAsAllStates(shape))
    {
    }

    public Tetromino(
        TetrominoType type,
        Position position,
        int rotation,
        IReadOnlyList<IReadOnlyList<Position>> rotationShapes)
        : this(type, position, rotation, rotationShapes, copyShapes: true)
    {
    }

    private Tetromino(
        TetrominoType type,
        Position position,
        int rotation,
        IReadOnlyList<IReadOnlyList<Position>> rotationShapes,
        bool copyShapes)
    {
        ArgumentNullException.ThrowIfNull(rotationShapes);
        if (rotationShapes.Count != RotationStateCount)
        {
            throw new ArgumentException(
                $"旋转态点阵必须包含 {RotationStateCount} 项，实际为 {rotationShapes.Count} 项。",
                nameof(rotationShapes));
        }

        Type = type;
        Position = position;
        Rotation = NormalizeRotation(rotation);
        _rotationShapes = copyShapes ? CopyRotationShapes(rotationShapes) : rotationShapes;
    }

    public IEnumerable<Position> Cells => Shape.Select(p => new Position(Position.X + p.X, Position.Y + p.Y));

    public Tetromino Move(int dx, int dy) =>
        new(Type, new Position(Position.X + dx, Position.Y + dy), Rotation, _rotationShapes, copyShapes: false);

    public Tetromino Rotate(int direction)
    {
        if (direction == 0)
        {
            return Clone();
        }

        return new Tetromino(Type, Position, Rotation + Math.Sign(direction), _rotationShapes, copyShapes: false);
    }

    public Tetromino Clone() =>
        new(Type, Position, Rotation, _rotationShapes, copyShapes: false);

    /// <summary>把任意整数旋转态归一到 0~3，避免索引越界。</summary>
    private static int NormalizeRotation(int rotation) =>
        ((rotation % RotationStateCount) + RotationStateCount) % RotationStateCount;

    /// <summary>把单一形状铺满 4 个旋转态槽位，用于只提供一种形状的构造方式。</summary>
    private static IReadOnlyList<IReadOnlyList<Position>> RepeatAsAllStates(IReadOnlyList<Position> shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return new[] { shape, shape, shape, shape };
    }

    private static IReadOnlyList<IReadOnlyList<Position>> CopyRotationShapes(
        IReadOnlyList<IReadOnlyList<Position>> rotationShapes)
    {
        var copy = new IReadOnlyList<Position>[RotationStateCount];
        for (int i = 0; i < RotationStateCount; i++)
        {
            var shape = rotationShapes[i]
                ?? throw new ArgumentException("旋转态点阵不能为 null。", nameof(rotationShapes));
            copy[i] = Array.AsReadOnly(shape.ToArray());
        }

        return Array.AsReadOnly(copy);
    }
}
