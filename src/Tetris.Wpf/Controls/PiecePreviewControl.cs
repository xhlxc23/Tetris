// =====================================================================
// 文件定位：PiecePreviewControl.cs —— Next 方块预览控件
// 功能定义：
//   - 绘制下一个方块的预览
// 依赖接口用法（本文件实际调用的外部接口）：
//   - TetrominoFactory.Create(TetrominoType type, Position spawn) : Tetromino —— 取该类型形状（spawn 用原点）
//   - Tetromino.Cells : IEnumerable<Position> —— 预览绘制依据的绝对坐标
//   - TetrominoType（Enums）—— 到 Colors.xaml 画刷的键
// 对外接口：
//   - void SetPiece(TetrominoType type)
//       参数：type 下一个方块的种类
//       调用时机：Next 变化时调用，触发重绘
// 关键约定：
//   - 只读渲染，不含游戏逻辑
//   - 方块颜色引用 Resources/Colors.xaml
// 怎么用（用法示例）：
//   var preview = new PiecePreviewControl();
//   preview.SetPiece(gameState.Next); // 绘制下一个方块预览
// =====================================================================

using System.Windows;
using System.Windows.Media;
using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;

namespace Tetris.Wpf.Controls;

public sealed class PiecePreviewControl : FrameworkElement
{
    private Tetromino? piece;

    private TetrominoType? lastType;

    public void SetPiece(TetrominoType type)
    {
        if (lastType == type) return;
        SetPreview(TetrominoFactory.Create(type, new Position(0, 0)));
        lastType = type;
    }

    internal void SetPreview(Tetromino sample)
    {
        lastType = null;
        piece = sample;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (piece is null) return;
        var cells = piece.Shape;
        int minX = cells.Min(p => p.X), minY = cells.Min(p => p.Y);
        int width = cells.Max(p => p.X) - minX + 1, height = cells.Max(p => p.Y) - minY + 1;
        double size = Math.Min(22, Math.Min(ActualWidth / width, ActualHeight / height));
        if (size < 1) return;
        var brush = (Brush)FindResource(piece.Type);
        foreach (var cell in cells)
        {
            double x = (ActualWidth - width * size) / 2 + (cell.X - minX) * size;
            double y = (ActualHeight - height * size) / 2 + (cell.Y - minY) * size;
            dc.DrawRoundedRectangle(brush, null, new Rect(x, y, size - 1, size - 1), 2, 2);
        }
    }
}
