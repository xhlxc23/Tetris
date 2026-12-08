// =====================================================================
// 文件定位：MatchEngine.cs —— 双人对战编排层
// 功能定义：
//   - 编排两名玩家的独立对局，处理“一方消多行→对方垃圾行”与胜负判定
// 依赖接口用法（本文件实际调用的外部接口）：
//   - IPieceProvider —— 注入给两名玩家各自的 GameEngine；不直接调用其方法
//   - GameEngine(IPieceProvider) / NewGame() : GameState / Step(GameState, GameCommand) : GameState
//       —— 每名玩家的对局由独立 GameEngine 驱动
//   - GameRules.GarbageLinesFor(int clearedLines) : int —— 消多行时算要送对方几行垃圾
//   - Board.AddGarbageLine(int holeColumn) : void —— 把垃圾行写入对方棋盘
//   - GameState.Status : GameStatus —— 检测某玩家是否 GameOver
//   - MatchState(GameState player1, GameState player2, int? winner) —— 构造对战快照
//   - 枚举：GameCommand（按玩家路由）、GameStatus（判胜负）
// 对外接口：
//   - MatchEngine(IPieceProvider player1Provider, IPieceProvider player2Provider)
//       参数：两名玩家各自的方块来源
//   - NewMatch() : MatchState —— 创建双人初始状态（各一局 Ready），Winner=null
//   - Step(MatchState state, int playerIndex, GameCommand command) : MatchState
//       参数：state 当前对战快照；playerIndex 0=Player1 / 1=Player2（非法视为无效）；command 命令
//       返回：演进后的对战快照；一方 GameOver 时 Winner 置为另一方
// 关键约定：
//   - playerIndex 取值 0/1（对应 Player1/Player2），非法值视为无效命令
//   - 垃圾行：某玩家一次消 k 行，按 GameRules.GarbageLinesFor(k) 向对方 AddGarbageLine
//   - 垃圾行空洞列由对局状态确定性推导，不消耗方块来源
//   - 胜负：任一玩家 Status 变为 GameOver 时，另一方胜（记录到 MatchState.Winner）
// 怎么用（用法示例）：
//   var engine = new MatchEngine(new SeededPieceProvider(1), new SeededPieceProvider(2));
//   MatchState match = engine.NewMatch();
//   match = engine.Step(match, 0, GameCommand.SoftDrop); // 玩家 1（索引 0）
//   match = engine.Step(match, 1, GameCommand.Tick);     // 玩家 2（索引 1）
// =====================================================================

using Tetris.Core.Enums;
using Tetris.Core.Interfaces;
using Tetris.Core.Models;

namespace Tetris.Core.Engine;

public sealed class MatchEngine
{
    private readonly GameEngine _player1Engine;
    private readonly GameEngine _player2Engine;

    public MatchEngine(IPieceProvider player1Provider, IPieceProvider player2Provider)
    {
        // 每名玩家由独立 GameEngine 驱动，各自使用注入的方块来源。
        _player1Engine = new GameEngine(player1Provider);
        _player2Engine = new GameEngine(player2Provider);
    }

    public MatchState NewMatch() =>
        new(_player1Engine.NewGame(), _player2Engine.NewGame(), winner: null);

    public MatchState Step(MatchState state, int playerIndex, GameCommand command)
    {
        // Restart 重开整场，即使当前已经有胜者也允许重新开始。
        if (command == GameCommand.Restart)
        {
            return NewMatch();
        }

        // 非法玩家索引视为无效命令：返回原状态等价副本
        if (playerIndex != 0 && playerIndex != 1)
        {
            return state.Clone();
        }

        // 对局已结束：忽略后续命令
        if (state.Winner is not null)
        {
            return state.Clone();
        }

        bool isPlayer1 = playerIndex == 0;
        var engine = isPlayer1 ? _player1Engine : _player2Engine;

        var actorBefore = isPlayer1 ? state.Player1 : state.Player2;
        var opponentBefore = isPlayer1 ? state.Player2 : state.Player1;

        // 1. 路由命令到行动方
        var actorAfter = engine.Step(actorBefore, command);

        // 2. 本次消行数 = 新老状态累计消行之差
        int clearedDelta = actorAfter.LinesCleared - actorBefore.LinesCleared;
        int garbage = actorAfter.Status == GameStatus.GameOver
            ? 0
            : GameRules.GarbageLinesFor(clearedDelta);

        var opponentAfter = opponentBefore;
        if (garbage > 0 && opponentBefore.Status != GameStatus.GameOver)
        {
            // 改对方棋盘前先深拷贝，绝不修改入参
            var board = opponentBefore.Board.Clone();
            bool overflowed = false;
            for (int i = 0; i < garbage; i++)
            {
                // 空洞列从确定性的对局状态推导，不消耗方块 Provider 序列；
                // 因此对战回放可复现，且垃圾行不会改变攻击方后续方块。
                int holeColumn = (actorAfter.LinesCleared + playerIndex + i) % board.Width;
                for (int x = 0; x < board.Width; x++)
                {
                    if (!board.IsEmpty(x, 0))
                    {
                        overflowed = true;
                        break;
                    }
                }

                board.AddGarbageLine(holeColumn);
            }

            // 垃圾行挤出顶部固定方块，或顶到当前活动方块时，对方 GameOver。
            var opponentStatus = opponentBefore.Status;
            if (overflowed ||
                (opponentBefore.Current is { } cur && !CollisionDetector.CanPlace(board, cur.Cells)))
            {
                opponentStatus = GameStatus.GameOver;
            }

            opponentAfter = new GameState(
                board,
                opponentBefore.Current,
                opponentBefore.Next,
                opponentBefore.Score,
                opponentBefore.Level,
                opponentBefore.LinesCleared,
                opponentStatus);
        }

        // 3. 胜负判定：任一方 GameOver → 另一方胜
        int? winner = null;
        if (actorAfter.Status == GameStatus.GameOver)
        {
            winner = isPlayer1 ? 2 : 1;
        }
        else if (opponentAfter.Status == GameStatus.GameOver)
        {
            winner = isPlayer1 ? 1 : 2;
        }

        return isPlayer1
            ? new MatchState(actorAfter, opponentAfter, winner)
            : new MatchState(opponentAfter, actorAfter, winner);
    }
}
