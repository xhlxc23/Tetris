// =====================================================================
// 文件定位：GameBoardControl.cs —— 棋盘渲染控件
// 功能定义：
//   - 将 Board 网格绘制为 12×16 棋盘，并叠加活动方块
// 依赖接口用法（本文件实际读取的外部接口）：
//   - Board.Width / Board.Height : int —— 网格尺寸，换算每格像素大小
//   - Board.this[int x, int y] : TetrominoType? —— 遍历读取每格方块类型（null=空）
//   - Tetromino.Cells : IEnumerable<Position> —— 当前活动方块的绝对坐标，叠加绘制
//   - Tetromino.Type : TetrominoType —— 取颜色
//   - TetrominoType（Enums）—— 到 Colors.xaml 画刷的键
// 对外接口：
//   - void SetState(Board board, Tetromino? current)
//       参数：board 要绘制的棋盘；current 当前活动方块（可为 null）
//       调用时机：每次状态变化后调用一次，触发 OnRender 重绘；双人模式各建一个实例
// 关键约定：
//   - 只读渲染，不含任何游戏逻辑
//   - 用 OnRender 自绘，避免每帧重建控件造成闪烁/GC 压力
//   - 颜色映射引用 Resources/Colors.xaml
//   - 双人模式复用两个本控件实例（各自绑定不同 Board）
// 怎么用（用法示例）：
//   var view = new GameBoardControl();
//   view.SetState(gameState.Board, gameState.Current); // 绘制棋盘+活动方块
//   // 每帧或每次状态更新时调用一次；双人模式各建一个实例分别传入两个 Board
// =====================================================================

using System.Windows;
using System.Windows.Media;
using Tetris.Core.Engine;
using Tetris.Core.Models;

namespace Tetris.Wpf.Controls;

public sealed class GameBoardControl : FrameworkElement
{
    private Board board = new(GameRules.BoardWidth, GameRules.BoardHeight);
    private Tetromino? current;

    public void SetState(Board board, Tetromino? current)
    {
        this.board = board;
        this.current = current;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth / board.Width, ActualHeight / board.Height);
        if (size <= 0) return;
        double left = (ActualWidth - board.Width * size) / 2;
        double top = (ActualHeight - board.Height * size) / 2;
        void Tile(int x, int y, object brushKey)
        {
            var rect = new Rect(left + x * size, top + y * size, Math.Max(0, size - 1), Math.Max(0, size - 1));
            dc.DrawRoundedRectangle((Brush)FindResource(brushKey), null, rect, 2, 2);
        }

        for (int y = 0; y < board.Height; y++)
            for (int x = 0; x < board.Width; x++)
                Tile(x, y, (object?)board[x, y] ?? "Cell");

        if (current is null) return;
        foreach (var cell in current.Cells)
            if (board.InBounds(cell.X, cell.Y)) Tile(cell.X, cell.Y, current.Type);
    }
}
