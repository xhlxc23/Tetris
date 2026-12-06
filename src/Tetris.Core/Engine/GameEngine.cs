// =====================================================================
// 文件定位：GameEngine.cs —— 单局引擎（命令驱动）
// 功能定义：
//   - 把命令应用到状态，处理移动/旋转/下落/锁定/消行/计分/升级/结束的完整流转
// 依赖接口用法（本文件实际调用的外部接口）：
//   - IPieceProvider.Next() : TetrominoType —— 取方块（开局生成当前方块/Next、锁定后取新方块）
//   - CollisionDetector.CanPlace(Board board, IEnumerable<Position> cells) : bool
//       —— 移动/旋转/下落前判断是否合法
//   - TetrominoFactory.Create(TetrominoType type, Position spawn) : Tetromino —— 生成新方块
//   - GameRules.ScoreForLines(int lines) : int —— 消行加分
//   - GameRules.LevelForLines(int totalLines) : int —— 累计消行推等级
//   - Tetromino.Move(int dx, int dy) / Rotate(int direction) : Tetromino —— 尝试变换（返回新实例）
//   - Tetromino.Cells : IEnumerable<Position> —— 取方块绝对坐标喂给碰撞检测
//   - Board.Lock(Tetromino) / ClearFullLines() : int / AddGarbageLine(int) —— 写入与消行
//   - GameState(Board, Tetromino?, TetrominoType, int, int, int, GameStatus) —— 构造新状态
//   - 枚举：GameCommand（命令分发）、GameStatus（Running 才接受操作、触顶→GameOver）、TetrominoType
// 对外接口：
//   - GameEngine(IPieceProvider pieceProvider)
//       参数：pieceProvider 方块来源（生产用 SeededPieceProvider，测试用固定序列替身）
//   - NewGame() : GameState —— 创建初始状态：空棋盘 + 首个方块 + Next，Status=Ready
//   - Step(GameState state, GameCommand command) : GameState
//       参数：state 当前状态（不被修改）；command 要应用的命令
//       返回：演进后的新状态；非法命令返回原状态的等价副本
// 关键约定：
//   - 确定性：同 provider(seed) + 同命令序列 → 同状态序列（回放基础）
//   - 不修改入参 state，始终返回新实例
//   - 失败的命令（贴墙/越界/状态不允许）返回原状态，不推进 RNG、不消耗方块
//   - 计分/升级/速度委托 GameRules，碰撞委托 CollisionDetector，创建委托 TetrominoFactory
// 怎么用（用法示例）：
//   var engine = new GameEngine(new SeededPieceProvider(42));
//   GameState state = engine.NewGame();           // 初始 Ready 状态（含首个方块与 Next）
//   state = engine.Step(state, GameCommand.MoveLeft); // 应用命令，返回新状态
//   state = engine.Step(state, GameCommand.Tick);     // 一次重力步进
// =====================================================================

using Tetris.Core.Enums;
using Tetris.Core.Interfaces;
using Tetris.Core.Models;

namespace Tetris.Core.Engine;

public sealed class GameEngine
{
    private readonly IPieceProvider _pieceProvider;

    public GameEngine(IPieceProvider pieceProvider)
    {
        _pieceProvider = pieceProvider ?? throw new ArgumentNullException(nameof(pieceProvider));
    }

    // 依据实际点阵边界计算出生锚点，保证不同宽度的方块水平居中、顶部对齐。
    private static Tetromino CreateSpawnedPiece(TetrominoType type)
    {
        var piece = TetrominoFactory.Create(type, new Position(0, 0));
        int minX = piece.Shape.Min(cell => cell.X);
        int maxX = piece.Shape.Max(cell => cell.X);
        int minY = piece.Shape.Min(cell => cell.Y);

        int x = (GameRules.BoardWidth - (maxX - minX + 1)) / 2 - minX;
        int y = -minY;
        return piece.Move(x, y);
    }

    public GameState NewGame()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        // 顺序确定：先取 Current 再取 Next，保证同 seed + 同命令序列 → 同结果
        var currentType = _pieceProvider.Next();
        var nextType = _pieceProvider.Next();
        var current = CreateSpawnedPiece(currentType);
        var status = CollisionDetector.CanPlace(board, current.Cells)
            ? GameStatus.Ready
            : GameStatus.GameOver;
        return new GameState(
            board,
            current,
            nextType,
            score: 0,
            level: GameRules.LevelForLines(0),
            linesCleared: 0,
            status: status);
    }

    public GameState Step(GameState state, GameCommand command)
    {
        // Restart：任何状态下都重开为一局新游戏
        if (command == GameCommand.Restart)
        {
            return NewGame();
        }

        // Pause：仅在 Running <-> Paused 间切换；Ready / GameOver 下忽略
        if (command == GameCommand.Pause)
        {
            return state.Status switch
            {
                GameStatus.Running => WithStatus(state, GameStatus.Paused),
                GameStatus.Paused => WithStatus(state, GameStatus.Running),
                _ => state.Clone()
            };
        }

        // GameOver：除 Restart 外不再接受任何命令
        if (state.Status == GameStatus.GameOver)
        {
            return state.Clone();
        }

        // Paused：忽略操作命令，原样返回
        if (state.Status == GameStatus.Paused)
        {
            return state.Clone();
        }

        // Ready：首条操作命令启动游戏（转为 Running）并应用该命令
        var status = state.Status == GameStatus.Ready ? GameStatus.Running : state.Status;

        var current = state.Current;
        var board = state.Board;

        switch (command)
        {
            case GameCommand.MoveLeft:
            case GameCommand.MoveRight:
            {
                if (current is null) return state.Clone();
                int dx = command == GameCommand.MoveLeft ? -1 : 1;
                var moved = current.Move(dx, 0);
                if (CollisionDetector.CanPlace(board, moved.Cells))
                    return new GameState(board, moved, state.Next, state.Score, state.Level, state.LinesCleared, status);
                return state.Clone(); // 非法：完整保留原状态，不推进 RNG
            }

            case GameCommand.RotateClockwise:
            case GameCommand.RotateCounterClockwise:
            {
                if (current is null) return state.Clone();
                int dir = command == GameCommand.RotateClockwise ? +1 : -1;
                var rotated = current.Rotate(dir);
                if (CollisionDetector.CanPlace(board, rotated.Cells))
                    return new GameState(board, rotated, state.Next, state.Score, state.Level, state.LinesCleared, status);
                return state.Clone(); // 旋转失败回退，无 wall kick
            }

            case GameCommand.SoftDrop:
            case GameCommand.Tick:
            {
                if (current is null) return state.Clone();
                var down = current.Move(0, 1);
                if (CollisionDetector.CanPlace(board, down.Cells))
                    return new GameState(board, down, state.Next, state.Score, state.Level, state.LinesCleared, status);
                return LockAndSpawn(state, current, status); // 触底：锁定 → 消行 → 出新方块
            }

            case GameCommand.HardDrop:
            {
                if (current is null) return state.Clone();
                var piece = current;
                // 一直下移到不能再下
                while (true)
                {
                    var next = piece.Move(0, 1);
                    if (!CollisionDetector.CanPlace(board, next.Cells)) break;
                    piece = next;
                }
                return LockAndSpawn(state, piece, status);
            }

            default:
                return state.Clone();
        }
    }

    // 触底锁定流程：锁当前方块 → 消行 → 计分/升级 → 生成新方块 → 触顶判 GameOver
    // 注意：仅在确定要锁定时调用 _pieceProvider.Next()，非法命令不会走到这里
    private GameState LockAndSpawn(GameState state, Tetromino piece, GameStatus status)
    {
        var board = state.Board.Clone(); // 绝不修改入参棋盘
        board.Lock(piece);
        int cleared = board.ClearFullLines();

        int linesCleared = state.LinesCleared + cleared;
        int score = state.Score + GameRules.ScoreForLines(cleared);
        int level = GameRules.LevelForLines(linesCleared);

        // 当前方块升级为原 Next，再从 provider 取新的 Next
        var currentType = state.Next;
        var nextType = _pieceProvider.Next();
        var current = CreateSpawnedPiece(currentType);

        // 新方块出生即重叠 → 触顶 GameOver
        var newStatus = CollisionDetector.CanPlace(board, current.Cells)
            ? status
            : GameStatus.GameOver;

        return new GameState(board, current, nextType, score, level, linesCleared, newStatus);
    }

    // 仅改变状态，其余数据深拷贝，避免返回对象与旧快照共享可变棋盘。
    private static GameState WithStatus(GameState state, GameStatus status) =>
        new(state.Board.Clone(), state.Current?.Clone(), state.Next, state.Score, state.Level, state.LinesCleared, status);
}
