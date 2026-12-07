// =====================================================================
// 文件定位：CollisionDetector.cs —— 无状态碰撞检测
// 功能定义：
//   - 判断一组绝对坐标能否放入棋盘（边界内且与已固定方块不重叠）
// 依赖接口用法（本文件实际调用的外部接口）：
//   - Board.InBounds(int x, int y) : bool —— 判断坐标是否越界
//   - Board.this[int x, int y] : TetrominoType? —— 读取该格是否已有方块（null=空）
//   - Position —— 坐标，取 cell.X / cell.Y 逐个检查
//   - 说明：不调用 Board 的写方法，只读取；不修改棋盘
// 对外接口：
//   - static bool CanPlace(Board board, IEnumerable<Position> cells)
//       参数：board 目标棋盘；cells 待放置的绝对坐标集合（可由 Tetromino.Cells 获得）
//       返回：true 全部在边界内且不与已固定方块重叠；false 任一越界或重叠
//       说明：空集合视为可放置，返回 true
// 关键约定：
//   - 无状态纯函数，不修改棋盘
//   - 输入为绝对坐标（可由 Tetromino.Cells 获得）
//   - 供 GameEngine 做移动/旋转/落块的合法性判断
// 怎么用（用法示例）：
//   bool ok = CollisionDetector.CanPlace(board, piece.Cells); // 绝对坐标
//   if (ok) state = engine.Step(state, GameCommand.MoveLeft); // 合法才应用
// =====================================================================

using Tetris.Core.Models;

namespace Tetris.Core.Engine;

public static class CollisionDetector
{
    public static bool CanPlace(Board board, IEnumerable<Position> cells)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(cells);

        foreach (Position cell in cells)
        {
            // 越界（左/右/上/下）或与已固定方块重叠，均视为不可放置
            if (!board.InBounds(cell.X, cell.Y) || !board.IsEmpty(cell.X, cell.Y))
            {
                return false;
            }
        }

        return true;
    }
}
