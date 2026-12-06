// =====================================================================
// 文件定位：InputManager.cs —— 键盘到命令的映射
// 功能定义：
//   - 将按键转换为 GameCommand，支持双人各自独立按键
// 依赖接口用法（本文件实际使用的外部接口）：
//   - GameCommand（Enums）—— 把按键翻译成的目标命令
//   - 说明：只产出命令，不调用引擎；引擎调用由订阅方（MainWindow）完成
// 对外接口：
//   - InputManager(UIElement source)
//       参数：source 监听键盘事件的界面元素（通常为主窗口）
//   - event Action<int, GameCommand>? CommandReceived
//       事件参数：playerIndex 0=玩家1 / 1=玩家2；command 翻译后的命令
//       约定：P1 方向键、P2 WASD（可配置）；每次按键触发一次
// 关键约定：
//   - P1 方向键、P2 WASD（具体按键可配置）
//   - 只产出命令，不直接修改游戏状态
// 怎么用（用法示例）：
//   var input = new InputManager(window);
//   input.CommandReceived += (player, cmd) => Dispatch(player, cmd); // 订阅命令回调
// =====================================================================

using System.Windows;
using System.Windows.Input;
using Tetris.Core.Enums;

namespace Tetris.Wpf.Services;

public sealed class InputManager
{
    public event Action<int, GameCommand>? CommandReceived;
    public bool Enabled { get; set; }
    public bool TwoPlayers { get; set; }

    public InputManager(UIElement source)
    {
        source.PreviewKeyDown += (_, e) =>
        {
            if (!Enabled || Keyboard.Modifiers != ModifierKeys.None) return;
            (int Player, GameCommand Command)? action = e.Key switch
            {
                Key.Left => (0, GameCommand.MoveLeft),
                Key.Right => (0, GameCommand.MoveRight),
                Key.Up => (0, GameCommand.RotateClockwise),
                Key.Z => (0, GameCommand.RotateCounterClockwise),
                Key.Down => (0, GameCommand.SoftDrop),
                Key.Space => (0, GameCommand.HardDrop),
                Key.A => (1, GameCommand.MoveLeft),
                Key.D => (1, GameCommand.MoveRight),
                Key.W => (1, GameCommand.RotateClockwise),
                Key.Q => (1, GameCommand.RotateCounterClockwise),
                Key.S => (1, GameCommand.SoftDrop),
                Key.F => (1, GameCommand.HardDrop),
                Key.P => (0, GameCommand.Pause),
                _ => null
            };
            if (action is not { } key || (key.Player == 1 && !TwoPlayers)) return;
            e.Handled = true;
            if (e.IsRepeat && key.Command is not (GameCommand.MoveLeft or GameCommand.MoveRight or GameCommand.SoftDrop)) return;
            CommandReceived?.Invoke(key.Player, key.Command);
        };
    }
}
