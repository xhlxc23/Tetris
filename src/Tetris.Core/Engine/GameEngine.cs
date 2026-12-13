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

/**
 * 这个类负责"一局游戏怎么转起来"：玩家做一个动作，它就按规则把局面往前推一步。
 *
 * 两个最关键的词，先讲清楚：
 * - 命令（command）：就是玩家做的一个动作，比如"左移""右移""旋转""硬降""暂停"。
 *   注意，GameEngine 不直接读键盘，它只接收已经翻译好的命令；
 *   键盘上的按键是怎么变成命令的，那是界面层（WPF）的事。
 * - 状态 / 快照（state）：就是"某个瞬间整局游戏长什么样"的一张照片，
 *   里面记着棋盘、当前方块、下一个方块、分数、等级、玩到哪一步等等。
 *
 * 所以这个类像一个"计算器"：你给它"一张旧照片 + 一个动作"，
 * 它算出一张"新照片"还给你。它自己不画界面、不读键盘、也不等真实时间。
 *
 * 最重要的一条规矩：传进来的旧照片，它绝不会在上面乱涂乱改，
 * 而是重新画一张新的再返回。这样旧照片还能留着做比较、测试和回放。
 *
 * 看这个文件先看三处：
 * NewGame() 负责开一局；Step() 是核心，根据命令分岔；
 * LockAndSpawn() 是"方块到底了就固定、消行、加分、出新方块"的公共流程。
 */
public sealed class GameEngine
{
    /*
     * IPieceProvider 是一个"接口"。接口可以理解成一份"约定/合同"：
     * 规定"任何方块来源都必须提供一个 Next() 方法，每次调用返回下一个方块的类型"。
     * 定义在 Tetris.Core.Interfaces 里（文件顶部的 using Tetris.Core.Interfaces; 就是把它引进来）。
     */
    private readonly IPieceProvider _pieceProvider;

    /**
     * 把外面传进来的"方块来源"收好，顺便做个空值检查。
     * pieceProvider 就是"能吐出下一个方块"的东西，任何一个实现了 IPieceProvider 接口的对象都行。
     */
    public GameEngine(IPieceProvider pieceProvider)
    {
        _pieceProvider = pieceProvider ?? throw new ArgumentNullException(nameof(pieceProvider));
    }

    // 依据实际点阵边界计算出生锚点，保证不同宽度的方块水平居中、顶部对齐。
    private static Tetromino CreateSpawnedPiece(TetrominoType type)
    {
        /*
         * - TetrominoType：方块的类型，是一个枚举，只有 I、O、T、S、Z、J、L 七个名字。
         * - TetrominoFactory：一个"方块工厂"。给方块类型和一个位置
         * - Tetromino：就是"一个方块"本身，形状和位置，能 Move（移动）、Rotate（旋转）。
         * - Position：一个"坐标"，X 是第几列，Y 是第几行。
         */
        var piece = TetrominoFactory.Create(type, new Position(0, 0));
        int minX = piece.Shape.Min(cell => cell.X);
        int maxX = piece.Shape.Max(cell => cell.X);
        int minY = piece.Shape.Min(cell => cell.Y);
        int x = (GameRules.BoardWidth - (maxX - minX + 1)) / 2 - minX;
        int y = -minY;

        /* Move() 不会改原方块，而是返回一个移动后的新方块 */
        return piece.Move(x, y);
    }

    /**
     * 开一局全新的单人游戏。
     *
     * 步骤：
     * 1. new Board(...) 造一个空棋盘（尺寸从 GameRules 拿，不写死数字）；
     * 2. 从来源里先取"当前方块"，再取"下一个方块"的类型；
     * 3. 按类型造出当前方块，放到出生点；
     * 4. 把这些装进 GameState，状态设为 Ready（就等玩家按第一个键）。
     *
     */
    public GameState NewGame()
    {
        /*
         * 这里也第一次用到几个底层类型：
         * - Board：棋盘，就是一张"格子表"，记着每个格子里有没有方块。
         * - CollisionDetector：碰撞检测，回答"这个方块放这个位置会不会越界或撞上别的方块"。
         * - GameState：一局游戏的"完整快照"，把棋盘、当前方块、下一个方块、分数、等级打包在一起。
         * - GameStatus：游戏状态，比如 Ready（待开始）、Running（进行中）、Paused（暂停）、GameOver（结束）。
         */
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        /*
         * 顺序确定：先取 Current 再取 Next，保证同 seed + 同命令序列 → 同结果。
         */
        var currentType = _pieceProvider.Next();
        var nextType = _pieceProvider.Next();
        var current = CreateSpawnedPiece(currentType);

        /*
         * 这行 ? : 叫"三元条件表达式"，就是"如果……就……否则……"的简写。
         * 意思是：出生点能放下就用 Ready；万一放不下（正常不会），就直接 GameOver，
         * 免得把一个已经越界或重叠的方块交给后面去处理。
         */
        var status = CollisionDetector.CanPlace(board, current.Cells)
            ? GameStatus.Ready
            : GameStatus.GameOver;
        /*
         * GameState 是单局快照的构造函数，参数依次是：空棋盘、当前方块、预告方块、
         * 分数 0、等级（GameRules.LevelForLines(0)：0 行对应的起始等级，即 1 级）、消行数 0、状态。
         */
        return new GameState(
            board,
            current,
            nextType,
            score: 0,
            level: GameRules.LevelForLines(0),
            linesCleared: 0,
            status: status);
    }

    /**

     * 处理的先后顺序
     * 1. Restart：不管现在啥状态，都直接重开一局；
     * 2. Pause：只在"进行中"和"暂停"之间切换；
     * 3. 已经 GameOver 或 Paused：其他动作一律不理会；
     * 4. Ready：玩家按的第一个动作，先把状态切成"进行中"，然后照常执行；
     * 5. 再按动作类型，分别处理移动、旋转、下落。
     *
     * 为什么无效动作要 return state.Clone()？
     * 因为既不能改传入的 state，又不想把同一个可变对象原样丢回去，
     * 所以返回一份"长得一样但互不干扰"的拷贝。
     */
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

                /* dx 是横向挪几格：左移 -1，右移 +1；dy 固定 0，表示这一下不上下动。 */
                int dx = command == GameCommand.MoveLeft ? -1 : 1;
                var moved = current.Move(dx, 0);

                /* 只有新位置放得下才返回新局面；撞墙了就丢掉这个候选，返回原局面副本。 */
                if (CollisionDetector.CanPlace(board, moved.Cells))
                    return new GameState(board, moved, state.Next, state.Score, state.Level, state.LinesCleared, status);
                return state.Clone(); // 非法：完整保留原状态，不推进 RNG
            }

            case GameCommand.RotateClockwise:
            case GameCommand.RotateCounterClockwise:
            {
                if (current is null) return state.Clone();

                /* 旋转方向：+1 表示顺时针，-1 表示逆时针；具体形状交给 Tetromino.Rotate 去算。 */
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

                /*
                 * 软降（玩家按的）和 Tick（定时器自动发的）在这里都一样：试着往下挪一格，
                 * 规则没区别，只是谁发的不同。
                 * 放得下就返回下移后的新局面；放不下就说明到底了，进入锁定流程。
                 */
                var down = current.Move(0, 1);
                if (CollisionDetector.CanPlace(board, down.Cells))
                    return new GameState(board, down, state.Next, state.Score, state.Level, state.LinesCleared, status);
                return LockAndSpawn(state, current, status); // 触底：锁定 → 消行 → 出新方块
            }

            case GameCommand.HardDrop:
            {
                if (current is null) return state.Clone();
                var piece = current;

                /*
                 * 硬降：一路往下掉，掉到下一格放不下为止。
                 * while (true) 是"无限循环"，靠里面的 break 跳出来；
                 * 每一步都用碰撞检测试一下，能放就继续，不能放就停。
                 * 结束时 piece 就是能落到的最低位置，然后交给锁定流程。
                 */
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

        /* 累计消行数 = 以前的累计 + 这一次消掉的。 */
        int linesCleared = state.LinesCleared + cleared;

        /*
         * 分数和等级都交给 GameRules 去算，引擎里不重复写公式和常数，
         * 以后想改规则，只要改 GameRules 一个地方。
         * - GameRules.ScoreForLines(cleared)：消 cleared 行能得多少分（规则是每行 100 分，即 100×k）；
         * - GameRules.LevelForLines(linesCleared)：按累计消行数算等级（每累计消 10 行升 1 级）。
         */
        int score = state.Score + GameRules.ScoreForLines(cleared);
        int level = GameRules.LevelForLines(linesCleared);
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
