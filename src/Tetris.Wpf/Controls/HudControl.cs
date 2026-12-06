// =====================================================================
// 文件定位：HudControl.cs —— 信息面板控件
// 功能定义：
//   - 显示分数（十六进制）、等级、已消行数
// 依赖接口用法（本文件实际读取的外部接口）：
//   - GameState.Score : int —— 分数，格式化为十六进制显示
//   - GameState.Level : int —— 等级
//   - GameState.LinesCleared : int —— 已消行数
// 对外接口：
//   - void Update(GameState state)
//       参数：state 最新单局状态
//       调用时机：每次状态变化后调用，刷新显示；Core 的 Score 始终为 int，十六进制仅在此格式化
// 关键约定：
//   - 分数的十六进制格式化仅在此层完成，Core 中 Score 始终为 int
// 怎么用（用法示例）：
//   var hud = new HudControl();
//   hud.Update(gameState); // 显示分数（十六进制）、等级、已消行数
// =====================================================================

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Tetris.Core.Models;

namespace Tetris.Wpf.Controls;

public sealed class HudControl : FrameworkElement
{
    private readonly StackPanel panel = new();
    private readonly TextBlock score = new() { FontSize = 24, FontFamily = new("Consolas") };
    private readonly TextBlock level = new();
    private readonly TextBlock lines = new();

    public HudControl()
    {
        panel.Children.Add(new TextBlock { Text = "得分 · HEX", Style = (Style)FindResource("Caption") });
        panel.Children.Add(score);
        panel.Children.Add(level);
        panel.Children.Add(lines);
        AddVisualChild(panel);
        AddLogicalChild(panel);
        Display(0, 1, 0);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) =>
        index == 0 ? panel : throw new ArgumentOutOfRangeException(nameof(index));
    protected override System.Collections.IEnumerator LogicalChildren =>
        new[] { panel }.GetEnumerator();

    protected override Size MeasureOverride(Size available)
    {
        panel.Measure(available);
        return panel.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        panel.Arrange(new Rect(finalSize));
        return finalSize;
    }

    public void Update(GameState state) => Display(state.Score, state.Level, state.LinesCleared);

    public static string FormatScore(int value) => $"0x{value:X}";

    public void Display(int points, int currentLevel, int cleared)
    {
        score.Text = FormatScore(points);
        level.Text = $"等级　{currentLevel}";
        lines.Text = $"消行　{cleared}";
    }
}
