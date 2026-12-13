// =====================================================================
// 文件定位：MainWindow.xaml.cs —— 主窗口（装配层）
// 功能定义：
//   - 组装引擎、输入、主循环、控件与存档；驱动单局/双人对战的完整运行流程
// 依赖接口用法（本文件装配并调用的外部接口）：
//   - GameEngine.NewGame() / Step(GameState, GameCommand) : GameState —— 单局驱动
//   - MatchEngine.NewMatch() / Step(MatchState, int, GameCommand) : MatchState —— 双人驱动
//   - GameLoop.Start(Pause/Resume/SetSpeed) —— 定时 Tick；其回调刷新界面
//   - InputManager.CommandReceived 事件 —— 收按键命令并路由给引擎
//   - GameBoardControl.SetState(Board, Tetromino?) —— 刷新棋盘（双人各一个实例）
//   - PiecePreviewControl.SetPiece(TetrominoType) —— 刷新 Next 预览
//   - HudControl.Update(GameState) —— 刷新分数/等级/行数
//   - XmlHighScoreStore.Load() : int / Save(int) : void —— 最高分持久化
//   - ReplayFileStore.Save / Load —— 回放存档（可选功能）
// 对外接口：
//   - MainWindow() —— 构造函数（调用 InitializeComponent 加载 XAML 并完成装配）
// 关键约定：
//   - 装配逻辑集中于此；各控件/服务保持单一职责，不在此之外串联
// 怎么用：从 App.xaml 启动主窗口，选择模式后开始游戏。
// =====================================================================

using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;
using Tetris.Wpf.Controls;
using Tetris.Wpf.Services;

namespace Tetris.Wpf;

public partial class MainWindow : Window
{
    private readonly XmlHighScoreStore scores = new();
    private readonly ReplayFileStore files = new();
    private readonly ReplayRecorder recorder = new();
    private readonly InputManager input;
    private readonly GameLoop[] clocks;
    private readonly GameLoop replayClock;
    private GameEngine? singleEngine;
    private MatchEngine? matchEngine;
    private GameState? single;
    private MatchState? match;
    private ReplayData? replay;
    private int cursor, tick, highScore;
    private int nextSeed = Environment.ProcessId;
    private bool active, paused;
    private double speed = 1;
    private GameState First => match?.Player1 ?? single!;

    public MainWindow()
    {
        InitializeComponent();
        input = new InputManager(this);
        input.CommandReceived += HandleKey;
        clocks = [new(() => Gravity(0)), new(() => Gravity(1))];
        replayClock = new GameLoop(PlaybackFrame);
        highScore = scores.Load();
        Best.Text = HudControl.FormatScore(highScore);
        ShowLayout();
        Closed += (_, _) => StopClocks();
    }

    private void ModeChanged(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !active) ShowLayout();
    }

    private void SetLayout(bool duel)
    {
        Boards.Columns = duel ? 2 : 1;
        Panel2.Visibility = Keys2.Visibility = duel ? Visibility.Visible : Visibility.Collapsed;
        input.TwoPlayers = duel;
    }

    private void ShowLayout()
    {
        SetLayout(Duel.IsChecked == true);
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        // 用显式数组指定点阵类型，避免与接收 4 个旋转态的重载产生二义性
        var sample = new Tetromino(TetrominoType.T, new Position(4, 5), 0,
            new Position[] { new(0, 1), new(1, 1), new(2, 1), new(1, 0) });
        Board1.SetState(board, sample);
        Board2.SetState(board, sample.Move(1, 2));
        var preview = new Tetromino(TetrominoType.O, new Position(0, 0), 0,
            new Position[] { new(0, 0), new(1, 0), new(0, 1), new(1, 1) });
        Next1.SetPreview(preview);
        Next2.SetPreview(sample);
        Hud1.Display(0, 1, 0);
        Hud2.Display(0, 1, 0);
        Status.Text = "布局预览 · 选择模式后点击开始游戏。";
    }

    private void StartClicked(object sender, RoutedEventArgs e)
    {
        int seed = nextSeed++;
        Begin(Duel.IsChecked == true ? [seed, nextSeed++] : [seed], null);
    }

    private void Begin(IReadOnlyList<int> seeds, ReplayData? recording)
    {
        StopClocks();
        active = false;
        paused = false;
        single = null;
        match = null;
        replay = recording;
        tick = cursor = 0;
        speed = 1;
        bool duel = seeds.Count == 2;
        if (duel) Duel.IsChecked = true;
        else Solo.IsChecked = true;
        SetLayout(duel);

        try
        {
            var provider = new SeededPieceProvider(seeds[0]);
            if (duel)
            {
                matchEngine = new MatchEngine(provider, new SeededPieceProvider(seeds[1]));
                match = matchEngine.NewMatch();
            }
            else
            {
                singleEngine = new GameEngine(provider);
                single = singleEngine.NewGame();
            }

            active = true;
            if (recording is null) recorder.Start(seeds);
            SaveButton.IsEnabled = recording is null;
            Solo.IsEnabled = Duel.IsEnabled = false;
            PauseButton.IsEnabled = true;
            EndButton.IsEnabled = true;
            PauseButton.Content = "暂停";
            SpeedButton.Content = "播放速度 ×1";
            SpeedButton.IsEnabled = recording is not null;
            input.Enabled = recording is null;
            StartButton.Content = "重新开始";
            RefreshViews();
            Status.Text = recording is null ? "游戏进行中" : "正在播放回放";
            replayClock.SetSpeed(1);
            if (recording is not null) PlaybackFrame();
            ResumeClocks();
        }
        catch (NotImplementedException) { CoreUnavailable(); }
    }

    private void HandleKey(int player, GameCommand command)
    {
        if (!active || replay is not null) return;
        if (command == GameCommand.Pause) TogglePause();
        else if (!paused) LiveStep(player, command);
    }

    private void Gravity(int player)
    {
        if (!active || paused || replay is not null) return;
        if (player == 0) tick++;
        LiveStep(player, GameCommand.Tick);
    }

    private void LiveStep(int player, GameCommand command)
    {
        try
        {
            Step(player, command);
            recorder.Record(tick, player, command);
            RefreshViews();
            if (match?.Winner is not null || First.Status == GameStatus.GameOver ||
                match?.Player2.Status == GameStatus.GameOver) FinishLiveGame();
        }
        catch (NotImplementedException) { CoreUnavailable(); }
    }

    private void Step(int player, GameCommand command)
    {
        if (match is not null) match = matchEngine!.Step(match, player, command);
        else single = singleEngine!.Step(single!, command);
    }

    private void RefreshViews()
    {
        Board1.SetState(First.Board, First.Current);
        Next1.SetPiece(First.Next);
        Hud1.Update(First);
        clocks[0].SetLevel(First.Level);
        replayClock.SetLevel(First.Level);
        if (match is null) return;
        var second = match.Player2;
        Board2.SetState(second.Board, second.Current);
        Next2.SetPiece(second.Next);
        Hud2.Update(second);
        clocks[1].SetLevel(second.Level);
    }

    private void FinishLiveGame()
    {
        EndSession(match?.Winner is int winner ? $"玩家{winner}获胜" : "游戏结束");
        int best = Math.Max(First.Score, match?.Player2.Score ?? 0);
        if (best <= highScore) return;
        try
        {
            scores.Save(best);
            highScore = best;
            Best.Text = HudControl.FormatScore(best);
        }
        catch (Exception ex) when (FileProblem(ex)) { Status.Text += " · 最高分保存失败：" + ex.Message; }
    }

    private void EndSession(string message)
    {
        StopClocks();
        active = paused = input.Enabled = false;
        Solo.IsEnabled = Duel.IsEnabled = true;
        PauseButton.IsEnabled = SpeedButton.IsEnabled = false;
        EndButton.IsEnabled = false;
        PauseButton.Content = "暂停";
        StartButton.Content = "开始游戏";
        Status.Text = message;
    }

    private void CoreUnavailable()
    {
        EndSession("当前 Core 尚未实现开局或方块逻辑。合入队友的实现后即可运行对局。");
        SaveButton.IsEnabled = false;
    }

    private void StopClocks()
    {
        foreach (var clock in clocks) clock.Pause();
        replayClock.Pause();
    }

    private void ResumeClocks()
    {
        if (!active || paused) return;
        if (replay is not null) replayClock.Resume();
        else
        {
            clocks[0].Resume();
            if (match is not null) clocks[1].Resume();
        }
    }

    private void PauseClicked(object sender, RoutedEventArgs e) => TogglePause();

    private void EndClicked(object sender, RoutedEventArgs e)
    {
        if (active) EndSession("对局已结束");
    }

    private void TogglePause()
    {
        if (!active) return;
        StopClocks();
        if (replay is null)
        {
            LiveStep(0, GameCommand.Pause);
            if (active && match is not null) LiveStep(1, GameCommand.Pause);
            if (!active) return;
        }
        paused = !paused;
        PauseButton.Content = paused ? "继续" : "暂停";
        Status.Text = paused ? "已暂停" : replay is null ? "游戏进行中" : "正在播放回放";
        ResumeClocks();
    }

    private void PlaybackFrame()
    {
        if (!active || paused || replay is null) return;
        try
        {
            while (cursor < replay.Commands.Count && replay.Commands[cursor].Tick <= tick)
            {
                var command = replay.Commands[cursor++];
                Step(command.PlayerIndex, command.Command);
            }
            RefreshViews();
            if (cursor == replay.Commands.Count) EndSession("回放结束");
            else tick++;
        }
        catch (NotImplementedException) { CoreUnavailable(); }
    }

    private void SpeedClicked(object sender, RoutedEventArgs e)
    {
        speed = speed == 1 ? 2 : speed == 2 ? 4 : 1;
        replayClock.SetSpeed(speed);
        SpeedButton.Content = $"播放速度 ×{speed}";
    }

    private static bool FileProblem(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;

    private void SaveClicked(object sender, RoutedEventArgs e)
    {
        StopClocks();
        try
        {
            var dialog = new SaveFileDialog { Filter = "对局回放 (*.json)|*.json", FileName = "对局回放.json" };
            if (dialog.ShowDialog(this) == true)
            {
                files.Save(recorder.ToData(), dialog.FileName);
                Status.Text = "已保存回放";
            }
        }
        catch (Exception ex) when (FileProblem(ex)) { Status.Text = "保存失败：" + ex.Message; }
        finally { ResumeClocks(); }
    }

    private void LoadClicked(object sender, RoutedEventArgs e)
    {
        StopClocks();
        try
        {
            var dialog = new OpenFileDialog { Filter = "对局回放 (*.json)|*.json" };
            if (dialog.ShowDialog(this) == true)
            {
                var data = files.Load(dialog.FileName);
                Begin(data.Seeds, data);
            }
        }
        catch (Exception ex) when (FileProblem(ex)) { Status.Text = "读取失败：" + ex.Message; }
        finally { ResumeClocks(); }
    }
}
