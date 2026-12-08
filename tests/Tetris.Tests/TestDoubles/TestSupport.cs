// =====================================================================
// 文件定位：TestSupport.cs —— 测试公共辅助（非测试用例本身）
// 功能定义：
//   - 提供各测试文件共用的构造、填格、快照与断言工具，避免重复代码
// 依赖接口用法（本文件实际调用的外部接口）：
//   - Board(int, int) / Clone() / Lock(Tetromino) / this[int,int] / IsEmpty / Width / Height
//   - Tetromino(TetrominoType, Position, int, IReadOnlyList<Position>) —— 构造任意点阵
//   - GameState / MatchState —— 深比较用的只读属性
//   - TetrominoFactory.Create(TetrominoType, Position) / Rotate(int) —— 造标准方块
//   - GameRules.BoardWidth / BoardHeight —— 棋盘尺寸
// 对外接口：
//   - Piece(type, position, params Position[] shape) —— 用相对点阵造方块
//   - SingleCell(type, position) —— 造只占一格的方块（便于精确控制落点）
//   - FillRow(board, y, type, holeColumn?) —— 把一行填满（可留一个空洞）
//   - FillRect(board, x0, y0, x1, y1, type) —— 填充矩形区域
//   - BoardWithRowsExceptColumn(rows, holeColumn) —— 造“若干行只缺一列”的棋盘
//   - Snapshot(board) —— 棋盘文本快照，用于断言“棋盘完全没变”
//   - CountCells(board) —— 已占用格子数
//   - AssertAllEmpty(board) —— 断言棋盘全空
//   - AssertSameBoard / AssertSamePiece / AssertSameState —— 内容级深比较
//   - TopOutReadyState() —— 构造“硬降后必然触顶”的合法对局状态
// 关键约定：
//   - 只做确定性构造，不引入随机；所有坐标显式给出
//   - 快照编码：每行 Width 个字符，'I'/'O'/'T'/'S'/'Z'/'J'/'L' 表示占用，
//     '.' 表示空格；行之间用 '|' 分隔，便于失败信息定位
// 怎么用（用法示例）：
//   var board = TestSupport.BoardWithRowsExceptColumn(new[] { 14, 15 }, holeColumn: 2);
//   TestSupport.AssertSameBoard(board.Clone(), board);
// =====================================================================

using System.Text;
using Tetris.Core.Engine;
using Tetris.Core.Enums;
using Tetris.Core.Models;

namespace Tetris.Tests.TestDoubles;

internal static class TestSupport
{
    /// <summary>用相对点阵造一个旋转态 0 的方块（点阵相对 <paramref name="position"/>）。</summary>
    public static Tetromino Piece(TetrominoType type, Position position, params Position[] shape) =>
        new(type, position, rotation: 0, shape);

    /// <summary>造一个只占 (position) 一格的方块，便于精确控制落点。</summary>
    public static Tetromino SingleCell(TetrominoType type, Position position) =>
        Piece(type, position, new Position(0, 0));

    /// <summary>把第 <paramref name="y"/> 行整行填满；给出 holeColumn 时该列留空。</summary>
    public static void FillRow(Board board, int y, TetrominoType type, int? holeColumn = null)
    {
        var cells = new List<Position>();
        for (int x = 0; x < board.Width; x++)
        {
            if (holeColumn is null || x != holeColumn.Value)
            {
                cells.Add(new Position(x, y));
            }
        }

        // 锚点取 (0,0)，点阵直接写绝对坐标
        board.Lock(new Tetromino(type, new Position(0, 0), 0, cells));
    }

    /// <summary>填充闭区间矩形 [x0..x1] × [y0..y1]。</summary>
    public static void FillRect(Board board, int x0, int y0, int x1, int y1, TetrominoType type)
    {
        var cells = new List<Position>();
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                cells.Add(new Position(x - x0, y - y0));
            }
        }

        board.Lock(new Tetromino(type, new Position(x0, y0), 0, cells));
    }

    /// <summary>造一个 12×16 棋盘，指定各行整行填满、仅 <paramref name="holeColumn"/> 列留空。</summary>
    public static Board BoardWithRowsExceptColumn(IEnumerable<int> rows, int holeColumn)
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        foreach (int row in rows)
        {
            FillRow(board, row, TetrominoType.O, holeColumn);
        }

        return board;
    }

    /// <summary>棋盘文本快照：'|' 分行的占用情况，用于“棋盘完全没变”的断言。</summary>
    public static string Snapshot(Board board)
    {
        var builder = new StringBuilder(board.Width * board.Height + board.Height);
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                TetrominoType? cell = board[x, y];
                builder.Append(cell is null ? '.' : cell.Value.ToString()[0]);
            }

            builder.Append('|');
        }

        return builder.ToString();
    }

    /// <summary>棋盘上已占用的格子数。</summary>
    public static int CountCells(Board board)
    {
        int count = 0;
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                if (!board.IsEmpty(x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }

    public static void AssertAllEmpty(Board board) =>
        Assert.All(
            Enumerable.Range(0, board.Height),
            y => Assert.All(
                Enumerable.Range(0, board.Width),
                x => Assert.True(board.IsEmpty(x, y), $"({x},{y}) 应为空格")));

    public static void AssertSameBoard(Board expected, Board actual)
    {
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        Assert.Equal(Snapshot(expected), Snapshot(actual));
    }

    public static void AssertSamePiece(Tetromino? expected, Tetromino? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Type, actual!.Type);
        Assert.Equal(expected.Position, actual.Position);
        Assert.Equal(expected.Rotation, actual.Rotation);
        Assert.Equal(expected.Cells, actual.Cells);
    }

    /// <summary>逐字段比较两个快照，失败时能看出是哪一项不同。</summary>
    public static void AssertSameState(GameState expected, GameState actual)
    {
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.Score, actual.Score);
        Assert.Equal(expected.Level, actual.Level);
        Assert.Equal(expected.LinesCleared, actual.LinesCleared);
        Assert.Equal(expected.Next, actual.Next);
        AssertSamePiece(expected.Current, actual.Current);
        AssertSameBoard(expected.Board, actual.Board);
    }

    /// <summary>
    /// 构造一个“再硬降一次就会触顶”的合法状态：
    /// 第 0~1 行、第 3~8 列被填住（不满行，不会被消除），当前 O 方块贴在底部。
    /// 硬降锁定后，任何类型的新方块出生点都会与填住区域重叠 → GameOver。
    /// </summary>
    public static GameState TopOutReadyState()
    {
        var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
        FillRect(board, 3, 0, 8, 1, TetrominoType.J);

        var current = TetrominoFactory.Create(TetrominoType.O, new Position(0, 14));
        return new GameState(
            board,
            current,
            TetrominoType.T,
            score: 0,
            level: 1,
            linesCleared: 0,
            status: GameStatus.Running);
    }
}
