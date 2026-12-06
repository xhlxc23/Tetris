// =====================================================================
// 文件定位：GameLoop.cs —— 游戏主循环
// 功能定义：
//   - 用 DispatcherTimer 定时产生 Tick 命令驱动引擎步进；处理暂停与回放倍速
// 依赖接口用法（本文件实际调用的外部接口）：
//   - GameEngine.Step(GameState state, GameCommand command) : GameState —— 每次定时 Tick 推进状态
//   - GameRules.DropIntervalMs(int level) : int —— 由当前等级算定时器间隔
//   - GameState.Level : int —— 取当前等级以调整速度
//   - GameCommand.Tick —— 定时发出的命令
// 对外接口：
//   - GameLoop(GameEngine engine, Action<GameState> onStateChanged)
//       参数：engine 单局引擎；onStateChanged 每次推进后回调，接收新状态（供界面刷新）
//   - void Start(GameState initialState) —— 以初始状态开始，按 DropIntervalMs 间隔定时 Tick
//   - void Pause() —— 暂停计时，不推进状态
//   - void Resume() —— 从暂停处恢复计时
//   - void SetSpeed(double multiplier) —— 倍速（1.0=正常；实际间隔 = DropIntervalMs(level) / multiplier）
// 关键约定：
//   - 间隔取自 GameRules.DropIntervalMs(level)，随等级加速
//   - Core 不感知墙钟时间，时间节奏完全由本层控制
// 怎么用（用法示例）：
//   var loop = new GameLoop(engine, Render); // 注入引擎
//   loop.Start(state);                    // 开始按 DropIntervalMs 定时 Tick
//   loop.Pause(); loop.Resume();     // 暂停 / 继续
//   loop.SetSpeed(2.0);              // 回放倍速
// =====================================================================

using System.Windows.Threading;
using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;

namespace Tetris.Wpf.Services;

public sealed class GameLoop
{
    private readonly DispatcherTimer timer = new();
    private GameState? state;
    private int level = 1;
    private double speed = 1;

    public GameLoop(Action tick)
    {
        timer.Tick += (_, _) => tick();
        SetLevel(1);
    }

    public GameLoop(GameEngine engine, Action<GameState> onStateChanged)
    {
        timer.Tick += (_, _) =>
        {
            if (state is null) return;
            state = engine.Step(state, GameCommand.Tick);
            SetLevel(state.Level);
            if (state.Status is GameStatus.GameOver or GameStatus.Paused) Pause();
            onStateChanged(state);
        };
        SetLevel(1);
    }

    public void Start(GameState initialState)
    {
        state = initialState;
        SetLevel(initialState.Level);
        Resume();
    }

    public void SetLevel(int value)
    {
        level = value;
        var interval = TimeSpan.FromMilliseconds(Math.Max(1, GameRules.DropIntervalMs(level) / speed));
        if (timer.Interval != interval) timer.Interval = interval;
    }

    public void Pause() => timer.Stop();
    public void Resume() => timer.Start();

    public void SetSpeed(double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        speed = multiplier;
        SetLevel(level);
    }
}
