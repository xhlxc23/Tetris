// =====================================================================
// 文件定位：Board.cs —— 棋盘（固定方块网格）
// 功能定义：
//   - 维护网格并保存已固定方块；支持锁定、消行、插入垃圾行、深拷贝
// 依赖接口用法（本文件实际调用的外部接口）：
//   - TetrominoType（Enums）—— 方块种类枚举
//       用法：作为网格元素类型 TetrominoType?（null 表示空格）
//   - Tetromino（Models）—— 活动方块
//       用法：Lock(Tetromino piece) 中读取 piece.Cells（IEnumerable<Position>，绝对坐标）
//   - Position（Models）—— 坐标，带 int X / int Y
//       用法：遍历 piece.Cells 时取 cell.X / cell.Y 定位网格
//   - 说明：尺寸由构造参数传入（调用方通常取自 GameRules），本类不直接引用 GameRules
// 对外接口：
//   - Board(int width, int height)
//       参数：width 列数；height 行数（一般传 GameRules.BoardWidth / BoardHeight）
//   - Width : int —— 只读，列数
//   - Height : int —— 只读，行数
//   - this[int x, int y] : TetrominoType? —— 只读索引器，返回该格方块类型或 null
//   - InBounds(int x, int y) : bool —— 坐标 (x,y) 是否在棋盘范围内
//   - IsEmpty(int x, int y) : bool —— 该格是否为空（null）
//   - Lock(Tetromino piece) : void —— 把方块各格写入网格；越界由调用方先做碰撞检测
//   - ClearFullLines() : int —— 消除所有满行、上方下移；返回消除行数（0~4）
//   - AddGarbageLine(int holeColumn) : void —— 底部插入一行垃圾（仅 holeColumn 为空），原内容上移
//   - Clone() : Board —— 深拷贝，改副本不影响原棋盘
// 关键约定：
//   - 尺寸来自 GameRules.BoardWidth/BoardHeight，本类不写死常量
//   - 网格存储 TetrominoType?（null=空），不含颜色信息
//   - 垃圾行空洞列由上层决定（对战时从状态确定性推导，见 MatchEngine）
//   - 垃圾行用 TetrominoType.O 作为“已占用”占位类型（枚举没有独立的垃圾值，
//     颜色区分由 Wpf 层决定）；Lock 对越界格子忽略而不抛异常
// 怎么用（用法示例）：
//   var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
//   board.Lock(piece);                    // 固定当前方块到网格
//   int cleared = board.ClearFullLines(); // 消满行，返回消除行数
//   board.AddGarbageLine(3);              // 底部插入一行垃圾行（第 3 列留空）
//   if (board.IsEmpty(x, y)) { /* 该格为空 */ }
// =====================================================================

using Tetris.Core.Enums;

namespace Tetris.Core.Models;

public sealed class Board
{
    /// <summary>
    /// 垃圾行的占位类型。棋盘只保存 TetrominoType，没有独立的“垃圾”枚举值，
    /// 因此统一用 O 表示已占用；颜色区分由 Wpf 层根据渲染需要决定。
    /// </summary>
    private const TetrominoType GarbageCellType = TetrominoType.O;

    private readonly TetrominoType?[,] _cells;

    public int Width { get; }
    public int Height { get; }

    public Board(int width, int height)
    {
        Width = width;
        Height = height;
        _cells = new TetrominoType?[width, height];
    }

    public TetrominoType? this[int x, int y] => _cells[x, y];

    public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    public bool IsEmpty(int x, int y) => _cells[x, y] is null;

    public Board Clone()
    {
        var copy = new Board(Width, Height);
        Array.Copy(_cells, copy._cells, _cells.Length);
        return copy;
    }

    /// <summary>把方块的各个格子写入网格；越界的格子直接忽略。</summary>
    public void Lock(Tetromino piece)
    {
        ArgumentNullException.ThrowIfNull(piece);

        foreach (Position cell in piece.Cells)
        {
            if (InBounds(cell.X, cell.Y))
            {
                _cells[cell.X, cell.Y] = piece.Type;
            }
        }
    }

    /// <summary>
    /// 消除所有满行：其上方内容整体下移填补，顶部空出的行置空，返回消除的行数。
    /// 未被消除的行保持原有相对顺序。
    /// </summary>
    public int ClearFullLines()
    {
        // 自底向上扫描：writeRow 指向下一个非满行要落到的位置
        int writeRow = Height - 1;
        int clearedLines = 0;

        for (int readRow = Height - 1; readRow >= 0; readRow--)
        {
            if (IsFullLine(readRow))
            {
                clearedLines++; // 满行被丢弃，writeRow 不动，后续上方行会落到这里
                continue;
            }

            if (writeRow != readRow)
            {
                CopyLine(fromRow: readRow, toRow: writeRow);
            }

            writeRow--;
        }

        // writeRow 之上（含 writeRow）的行都是空出来的行
        for (int y = writeRow; y >= 0; y--)
        {
            ClearLine(y);
        }

        return clearedLines;
    }

    /// <summary>
    /// 在底部插入一行垃圾行：原有内容整体上移一行（顶部内容移出棋盘被丢弃），
    /// 新行除 <paramref name="holeColumn"/> 外全部填满。空洞列越界时整行填满。
    /// </summary>
    public void AddGarbageLine(int holeColumn)
    {
        for (int y = 0; y < Height - 1; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                _cells[x, y] = _cells[x, y + 1];
            }
        }

        bool hasHole = InBounds(holeColumn, Height - 1);
        for (int x = 0; x < Width; x++)
        {
            _cells[x, Height - 1] = hasHole && x == holeColumn ? null : GarbageCellType;
        }
    }

    /// <summary>该行是否所有列都已被占满。</summary>
    private bool IsFullLine(int y)
    {
        for (int x = 0; x < Width; x++)
        {
            if (_cells[x, y] is null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>整行复制（用于消行后把上方行下移）。fromRow 应大于 toRow。</summary>
    private void CopyLine(int fromRow, int toRow)
    {
        for (int x = 0; x < Width; x++)
        {
            _cells[x, toRow] = _cells[x, fromRow];
        }
    }

    /// <summary>整行置空。</summary>
    private void ClearLine(int y)
    {
        for (int x = 0; x < Width; x++)
        {
            _cells[x, y] = null;
        }
    }
}
