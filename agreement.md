# 俄罗斯方块项目 —— 文件定位与依赖约定

---

## 0. 概述

**项目分工**：`Tetris.Core` 承担纯游戏逻辑，`Tetris.Wpf` 承担界面渲染、输入与持久化，`Tetris.Tests` 承担单元测试。

**一帧流程**：

1. `GameLoop`（Wpf）按当前等级的下落间隔发送 `Tick` 命令；
2. `GameEngine.Step(state, command)` 计算并返回新状态（不修改原状态）；
3. `GameBoardControl` / `HudControl` / `PiecePreviewControl` 依据新状态刷新界面；
4. 键盘输入经 `InputManager` 转换为 `GameCommand`，同样交由 `GameEngine.Step` 处理。

**硬性约束**（详见第 2 节）：

- 依赖方向自上而下，禁止反向引用；
- 随机数仅允许出现在 `PieceProvider` 实现中；
- 真实时间仅由 `Wpf.GameLoop` 管理，Core 通过 `Tick` 命令感知时间推进；
- 文件读写仅允许出现在 `Wpf` 层，Core 不进行任何磁盘操作。

**目录**：[1 项目结构](#1-项目结构) · [2 依赖方向](#2-依赖方向) · [3 类型说明](#3-类型说明) · [4 术语说明](#4-术语说明) · [5 规则参数](#5-规则参数) · [6 文件清单](#6-文件清单) · [7 实现顺序](#7-建议实现顺序) · [8 注意事项](#8-注意事项)

---

## 1. 项目结构

解决方案包含三个项目，职责相互独立：

| 项目 | 目标框架 | 职责 | 不包含 | 命名空间 |
|---|---|---|---|---|
| `Tetris.Core` | `net10.0` | 游戏逻辑：方块、棋盘、计分、回放 | 界面渲染、真实时间、文件读写 | `Tetris.Core` |
| `Tetris.Wpf` | `net10.0-windows` | 界面渲染、键盘输入、最高分与回放文件持久化 | 游戏规则 | `Tetris.Wpf` |
| `Tetris.Tests` | `net10.0` | 基于 xUnit 的 Core 单元测试 | — | `Tetris.Tests` |

---

## 2. 依赖方向

项目间依赖为单向，禁止反向引用（避免依赖环，保证可测试性与可维护性）：

```
Tetris.Wpf   ──依赖──▶   Tetris.Core   ◀──依赖──   Tetris.Tests
```

`Tetris.Core` 内部自底向上分为四层：

```
Enums       （无依赖）
   ▲
Models      （依赖 Enums）
   ▲
Interfaces  （依赖 Enums）
   ▲
Engine      （依赖 Enums + Models + Interfaces）
```

**硬性约束**：

1. **禁止反向依赖**：`Core` 不得引用 `Wpf` 或 `Tests`；`Enums` 不得引用 `Models` / `Engine`。
2. **随机数收敛**：随机数只允许出现在 `IPieceProvider` 的实现中；引擎、规则、碰撞、棋盘均不得产生随机数。更换方块序列通过更换 Provider 实现。
3. **时间收敛**：真实时间只允许出现在 `Wpf.GameLoop`；Core 不读取系统时钟，仅通过外部定时发送的 `Tick` 命令推进下落。这是回放可复现的前提。
4. **文件 IO 收敛**：文件读写只允许出现在 `Wpf`（`XmlHighScoreStore`、`ReplayFileStore`）；Core 仅在内存中记录与回放。

---

## 3. 类型说明

> 每个类型按以下结构说明：**职责**、**声明位置**、**对外接口**、**用法示例**、**约定**。

### 3.1 枚举（Enums）

#### `TetrominoType` —— 七种方块类型

- **职责**：标识方块种类（I / O / T / S / Z / J / L），用于方块创建、棋盘存储与渲染着色。
- **声明位置**：`src/Tetris.Core/Enums/TetrominoType.cs`
- **对外接口**：

  ```csharp
  public enum TetrominoType { I, O, T, S, Z, J, L }
  ```

- **用法示例**：

  ```csharp
  TetrominoType t = TetrominoType.T;
  TetrominoType? cell = board[x, y];   // 棋盘格可为空，使用可空类型
  ```

- **约定**：棋盘格以 `TetrominoType?` 存储（`null` 表示空格）；类型到颜色的映射在 Wpf 层 `Colors.xaml` 中定义，Core 不涉及颜色。

| I | O | T | S | Z | J | L |
|---|---|---|---|---|---|---|
| 长条（4 格） | 2×2 方块 | T 形 | S 形 | Z 形 | J 形（左钩） | L 形（右钩） |

#### `GameStatus` —— 游戏生命周期状态

- **职责**：表示一局游戏所处阶段（Ready / Running / Paused / GameOver），驱动界面显示与引擎行为判定。
- **声明位置**：`src/Tetris.Core/Enums/GameStatus.cs`
- **对外接口**：

  ```csharp
  public enum GameStatus { Ready, Running, Paused, GameOver }
  ```

- **用法示例**：`if (state.Status == GameStatus.Running) { /* 仅此状态允许操作 */ }`
- **约定**：仅 `Running` 状态接受移动 / 旋转 / 下落等命令；状态切换由命令驱动（`Pause`、触顶判定），Core 不依赖真实时间。

#### `GameCommand` —— 统一输入命令

- **职责**：将玩家操作抽象为命令。键盘输入与回放共用同一套命令，引擎仅处理命令、不感知具体按键。
- **声明位置**：`src/Tetris.Core/Enums/GameCommand.cs`
- **对外接口**：

  ```csharp
  public enum GameCommand
  {
      MoveLeft, MoveRight,                       // 左右移动
      RotateClockwise, RotateCounterClockwise,   // 顺 / 逆时针旋转
      SoftDrop, HardDrop,                        // 软降 / 硬降
      Tick, Pause, Restart                       // 重力步进 / 暂停 / 重开
  }
  ```

- **用法示例**：`state = engine.Step(state, GameCommand.MoveLeft);`
- **约定**：`Tick` 表示一次重力下落步进，由 Wpf 层定时发送；键盘到命令的映射在 `InputManager` 完成；回放记录"种子 + 命令序列"即可复现整局。

### 3.2 模型（Models）

#### `Position` —— 坐标（值类型）

- **职责**：表示棋盘上一个格子的坐标 `(X, Y)`。
- **声明位置**：`src/Tetris.Core/Models/Position.cs`
- **对外接口**：

  ```csharp
  public readonly record struct Position(int X, int Y);
  ```

- **用法示例**：

  ```csharp
  var p = new Position(3, 5);
  var q = p with { Y = p.Y + 1 };   // 下移一行，原对象不变
  bool same = p == q;               // 按值比较：坐标相同即相等
  ```

- **约定**：原点 `(0,0)` 位于左上角，X 向右、Y 向下；合法范围 `0 ≤ X < 宽`、`0 ≤ Y < 高`（尺寸由 `GameRules` 定义）。

#### `Tetromino` —— 活动方块

- **职责**：描述正在下落、尚未固定的方块，包含类型、位置、旋转态及其占用的格子。
- **声明位置**：`src/Tetris.Core/Models/Tetromino.cs`
- **对外接口**：

  ```csharp
  public sealed class Tetromino
  {
      // 构造：单一形状（形状铺满 4 个旋转态，Rotate 不改变点阵，仅用于形状恒定的场景）
      Tetromino(TetrominoType type, Position position, int rotation,
                IReadOnlyList<Position> shape);
      // 构造：携带完整 4 个旋转态点阵（TetrominoFactory 使用；Models 层不依赖 Engine 层，
      //       点阵由工厂传入，本类只负责在旋转态之间切换）
      Tetromino(TetrominoType type, Position position, int rotation,
                IReadOnlyList<IReadOnlyList<Position>> rotationShapes);

      TetrominoType Type { get; }                       // 方块类型
      Position Position { get; }                        // 当前位置
      int Rotation { get; }                             // 旋转态 0~3（构造时自动归一）
      IReadOnlyList<Position> Shape { get; }            // 当前旋转态的相对坐标点阵
      IEnumerable<Position> Cells { get; }              // 当前旋转态的绝对坐标
      Tetromino Move(int dx, int dy);                   // 平移，返回新实例
      Tetromino Rotate(int direction);                  // +1 顺时针 / -1 逆时针，返回新实例
      Tetromino Clone();
  }
  ```

- **用法示例**：

  ```csharp
  var piece = TetrominoFactory.Create(TetrominoType.T, new Position(5, 0));
  var moved   = piece.Move(-1, 0);   // 左移，原实例不变
  var rotated = piece.Rotate(+1);
  foreach (var cell in piece.Cells) { /* 绝对坐标，用于碰撞判断 */ }
  ```

- **约定**：
  - **不可变**：`Move` / `Rotate` 不修改原实例，返回新实例；若新位置非法，引擎丢弃该新实例、保持原状态。
  - `Shape` 为相对 `Position` 的坐标；`Cells` 为绝对坐标（供碰撞检测使用）。
  - 七种形状及 4 个旋转态的点阵数据由 `TetrominoFactory` 提供，本类不关心具体形状。
  - **旋转态的传递方式**（成员 A/B 的约定）：`Models` 层不能引用 `Engine` 层的 `TetrominoFactory`，因此由工厂在 `Create` 时把该方块的全部 4 个旋转态点阵一次性传入 `Tetromino`；`Rotate` 仅在已持有的点阵之间切换索引，不做矩阵运算，也不产生新的形状数据。
  - 原有 4 参数构造签名保持不变，语义为"只提供单一形状"，供形状恒定或测试构造任意点阵使用；标准七种方块一律走 `TetrominoFactory.Create`。

#### `Board` —— 棋盘

- **职责**：12×16 网格，存储已固定的方块；锁定、消行、垃圾行均在此发生。
- **声明位置**：`src/Tetris.Core/Models/Board.cs`
- **对外接口**：

  ```csharp
  public sealed class Board
  {
      int Width { get; }
      int Height { get; }
      TetrominoType? this[int x, int y] { get; }   // 只读索引器
      bool InBounds(int x, int y);
      bool IsEmpty(int x, int y);
      void Lock(Tetromino piece);                   // 将方块写入网格
      int ClearFullLines();                         // 消除满行，返回消除行数
      void AddGarbageLine(int holeColumn);          // 底部插入一行垃圾行（holeColumn 列留空）
      Board Clone();
  }
  ```

- **用法示例**：

  ```csharp
  var board = new Board(GameRules.BoardWidth, GameRules.BoardHeight);
  board.Lock(piece);
  int cleared = board.ClearFullLines();
  ```

- **约定**：内部网格存 `TetrominoType?`（`null` 为空），不含颜色信息；尺寸取自 `GameRules`，本类不定义常量；垃圾行的空洞列由上层（`MatchEngine`）决定。
  补充细节：`Lock` 对越界格子不做写入（忽略，不抛异常）；`ClearFullLines` 只下移非满行、保持其相对顺序，并在返回前把顶部空出的行置空；`AddGarbageLine` 把原有内容整体上移一行（顶部一行的内容移出棋盘即丢弃），新行用 `TetrominoType.O` 作为"已占用"占位类型（棋盘没有独立的垃圾枚举值，颜色由 Wpf 层决定），`holeColumn` 越界时该行整行填满。

#### `GameState` —— 单局快照

- **职责**：聚合单局在某一时刻的完整状态：棋盘、当前方块、下一个方块、分数、等级、累计消行数、生命周期状态。回放与测试断言均以此为载体。
- **声明位置**：`src/Tetris.Core/Models/GameState.cs`
- **对外接口**：

  ```csharp
  public sealed class GameState
  {
      Board Board { get; }
      Tetromino? Current { get; }      // 当前活动方块（可为空）
      TetrominoType Next { get; }      // 下一个方块类型
      int Score { get; }
      int Level { get; }
      int LinesCleared { get; }        // 累计消除行数
      GameStatus Status { get; }
      GameState Clone();
  }
  ```

- **用法示例**：

  ```csharp
  GameState state = engine.NewGame();
  state = engine.Step(state, GameCommand.MoveLeft);  // 原状态不变
  var snapshot = state.Clone();                       // 深拷贝快照
  ```

- **约定**：纯数据快照，不含随机源（种子由 `IPieceProvider` 与 `ReplayData` 管理）；所有字段只读；状态演进由 `GameEngine.Step` 返回新实例实现，禁止原地修改。

#### `MatchState` —— 双人对战快照

- **职责**：聚合两名玩家的 `GameState` 与胜负结果。
- **声明位置**：`src/Tetris.Core/Models/MatchState.cs`
- **对外接口**：

  ```csharp
  public sealed class MatchState
  {
      GameState Player1 { get; }
      GameState Player2 { get; }
      int? Winner { get; }   // null = 进行中；1 / 2 = 对应玩家获胜
      MatchState Clone();
  }
  ```

- **用法示例**：`match = engine.Step(match, 0, GameCommand.MoveLeft);`（索引 0 对应玩家 1）
- **约定**：两名玩家状态相互独立；垃圾行由 `MatchEngine` 在结算时写入对方 `Board`。

### 3.3 接口（Interfaces）

#### `IPieceProvider` —— 方块来源抽象

- **职责**：定义"获取下一个方块类型"的抽象，隔离随机性，支持生产实现与测试替身互换。
- **声明位置**：`src/Tetris.Core/Interfaces/IPieceProvider.cs`
- **对外接口**：

  ```csharp
  public interface IPieceProvider { TetrominoType Next(); }
  ```

- **实现者**：
  - 生产：`SeededPieceProvider`（7-bag，同种子同序列）；
  - 测试：`SequencePieceProvider`（固定序列，见测试项目）。
- **用法示例**：`var engine = new GameEngine(new SeededPieceProvider(42));`
- **约定**：随机数只允许出现在本接口的实现中，引擎、规则、碰撞均不得产生随机数。

### 3.4 引擎（Engine）

#### `GameRules` —— 规则参数集中定义

- **职责**：集中定义棋盘尺寸、计分、升级、下落速度、垃圾行等全部数值规则与公式。
- **声明位置**：`src/Tetris.Core/Engine/GameRules.cs`
- **对外接口**：

  ```csharp
  public static class GameRules
  {
      const int BoardWidth = 12, BoardHeight = 16;
      const int ScorePerLine = 100, LinesPerLevel = 10;
      const int InitialDropIntervalMs = 800;
      const double DropSpeedFactor = 0.85;
      static int ScoreForLines(int lines);        // 100 × k
      static int LevelForLines(int totalLines);   // 累计行数 / 10 + 1
      static int DropIntervalMs(int level);       // 800 × 0.85^(level-1)
      static int GarbageLinesFor(int cleared);    // 消 2→送 1，3→2，4→4
  }
  ```

- **用法示例**：`int ms = GameRules.DropIntervalMs(state.Level);`
- **约定**：所有数值规则仅在此定义，其他模块引用常量与方法，不得自行定义魔法数字。

#### `CollisionDetector` —— 碰撞检测（无状态）

- **职责**：判断一组绝对坐标能否放入棋盘（不越界且不与已固定方块重叠）。
- **声明位置**：`src/Tetris.Core/Engine/CollisionDetector.cs`
- **对外接口**：

  ```csharp
  public static class CollisionDetector
  {
      static bool CanPlace(Board board, IEnumerable<Position> cells);
  }
  ```

- **用法示例**：`bool ok = CollisionDetector.CanPlace(board, piece.Cells);`
- **约定**：无状态纯函数，不修改棋盘；输入为绝对坐标（可由 `Tetromino.Cells` 获得）；供 `GameEngine` 做移动 / 旋转 / 落块的合法性判断。

#### `TetrominoFactory` —— 方块工厂

- **职责**：集中定义七种方块的形状数据（含 4 个旋转态点阵），在指定出生位置创建方块。
- **声明位置**：`src/Tetris.Core/Engine/TetrominoFactory.cs`
- **对外接口**：

  ```csharp
  public static class TetrominoFactory
  {
      static Tetromino Create(TetrominoType type, Position spawn);
  }
  ```

- **用法示例**：`var p = TetrominoFactory.Create(TetrominoType.I, new Position(5, 0));`
- **约定**：旋转采用预定义点阵（4 个旋转态），不做矩阵运算；不实现 wall kick——贴墙或重叠时旋转直接失败，由引擎回退原状态。

#### `SeededPieceProvider` —— 带种子的 7-bag 提供器

- **职责**：按 7-bag 算法产出方块序列；同一种子产出同一序列，是回放可复现的基础。
- **声明位置**：`src/Tetris.Core/Engine/PieceProvider.cs`
- **对外接口**：

  ```csharp
  public sealed class SeededPieceProvider : IPieceProvider
  {
      int Seed { get; }
      SeededPieceProvider(int seed);
      TetrominoType Next();
  }
  ```

- **用法示例**：`var p = new SeededPieceProvider(1234); var t = p.Next();`
- **约定**：7-bag 指每 7 个方块为一组，组内七种各出现一次。

#### `GameEngine` —— 单局引擎

- **职责**：接收命令并计算新状态，处理移动 / 旋转 / 下落 / 锁定 / 消行 / 计分 / 升级 / 结束判定。
- **声明位置**：`src/Tetris.Core/Engine/GameEngine.cs`
- **对外接口**：

  ```csharp
  public sealed class GameEngine
  {
      GameEngine(IPieceProvider pieceProvider);
      GameState NewGame();                          // 创建初始状态（含首个方块与 Next）
      GameState Step(GameState state, GameCommand command);  // 应用一条命令
  }
  ```

- **用法示例**：

  ```csharp
  var engine = new GameEngine(new SeededPieceProvider(42));
  GameState s = engine.NewGame();
  s = engine.Step(s, GameCommand.MoveLeft);
  s = engine.Step(s, GameCommand.Tick);
  ```

- **约定**：
  - **确定性**：相同种子 + 相同命令序列 → 相同状态序列（回放的基础）。
  - **不修改入参**：始终返回新状态，原 `state` 保持不变。
  - **非法命令原样返回**：贴墙、越界或状态不允许时，返回与输入相同的状态，不消耗方块、不推进随机序列。

#### `MatchEngine` —— 双人对战编排

- **职责**：协调两名玩家的对局，处理"消多行向对方发送垃圾行"与胜负判定。
- **声明位置**：`src/Tetris.Core/Engine/MatchEngine.cs`
- **对外接口**：

  ```csharp
  public sealed class MatchEngine
  {
      MatchEngine(IPieceProvider player1Provider, IPieceProvider player2Provider);
      MatchState NewMatch();
      MatchState Step(MatchState state, int playerIndex, GameCommand command);
  }
  ```

- **用法示例**：

  ```csharp
  var e = new MatchEngine(new SeededPieceProvider(1), new SeededPieceProvider(2));
  MatchState m = e.NewMatch();
  m = e.Step(m, 0, GameCommand.SoftDrop);  // 玩家 1（索引 0）
  m = e.Step(m, 1, GameCommand.Tick);      // 玩家 2（索引 1）
  ```

- **约定**：`playerIndex` 仅接受 0 / 1，其他值视为无效命令；一方一次消 k 行，按 `GameRules.GarbageLinesFor(k)` 向对方 `AddGarbageLine`；任一方 `Status` 变为 `GameOver` 时，另一方获胜，写入 `MatchState.Winner`。

#### 回放（`Replay.cs`，含四个类型）

- **职责**：记录"种子 + 命令序列"，支持整局的确定性重放。
- **声明位置**：`src/Tetris.Core/Engine/Replay.cs`
- **对外接口**：

  ```csharp
  // 一条命令记录：第几个 tick、哪个玩家、什么命令
  public sealed record ReplayCommand(int Tick, int PlayerIndex, GameCommand Command);

  // 一整局回放数据：种子列表 + 命令列表
  public sealed record ReplayData(IReadOnlyList<int> Seeds, IReadOnlyList<ReplayCommand> Commands);

  // 录制器：在内存中收集命令
  public sealed class ReplayRecorder
  {
      void Start(IReadOnlyList<int> seeds);
      void Record(int tick, int playerIndex, GameCommand command);
      ReplayData ToData();
  }

  // 回放器：用种子 + 命令确定性重建
  public sealed class ReplayPlayer
  {
      GameState ReplaySingle(ReplayData data);   // 单人
      MatchState ReplayMatch(ReplayData data);   // 双人
  }
  ```

- **用法示例**：

  ```csharp
  var rec = new ReplayRecorder();
  rec.Start(new[] { 42 });                 // 单人 1 个种子；双人 2 个
  rec.Record(0, 0, GameCommand.MoveLeft);  // 第 0 个 tick，玩家 0 左移
  ReplayData data = rec.ToData();
  GameState end = new ReplayPlayer().ReplaySingle(data);  // 重建终态
  ```

- **约定**：`Tick` 为重力步进序号，命令按 tick 排序；文件读写由 Wpf 层 `ReplayFileStore` 负责，Core 不进行磁盘操作；回放的暂停与倍速由调用方控制推进节奏，本层只做确定性重放。

### 3.5 界面层（Wpf，骨架已建、成员待实现）

> 以下类的具体公开成员在实现阶段确定，文件头注释中已标注"待定"。

| 类 | 职责 | 声明位置 |
|---|---|---|
| `GameBoardControl` | 将 `Board` 绘制为 12×16 棋盘并叠加活动方块（`OnRender` 自绘，避免每帧重建控件） | `src/Tetris.Wpf/Controls/GameBoardControl.cs` |
| `PiecePreviewControl` | 绘制下一个方块预览 | `src/Tetris.Wpf/Controls/PiecePreviewControl.cs` |
| `HudControl` | 显示分数（十六进制）、等级、已消行数 | `src/Tetris.Wpf/Controls/HudControl.cs` |
| `XmlHighScoreStore` | 最高分的 XML 读写（存储于 `%APPDATA%`） | `src/Tetris.Wpf/Services/XmlHighScoreStore.cs` |
| `InputManager` | 键盘到 `GameCommand` 的映射（双人各自按键） | `src/Tetris.Wpf/Services/InputManager.cs` |
| `GameLoop` | 以 `DispatcherTimer` 定时发送 `Tick`，管理暂停与回放倍速 | `src/Tetris.Wpf/Services/GameLoop.cs` |
| `ReplayFileStore` | `ReplayData` 的文件序列化与反序列化 | `src/Tetris.Wpf/Services/ReplayFileStore.cs` |

### 3.6 测试替身（Tests）

#### `SequencePieceProvider` —— 固定序列提供器

- **职责**：按给定序列依次返回方块类型，使测试不依赖随机、结果可预期。
- **声明位置**：`tests/Tetris.Tests/TestDoubles/SequencePieceProvider.cs`
- **对外接口**：

  ```csharp
  public sealed class SequencePieceProvider : IPieceProvider
  {
      SequencePieceProvider(params TetrominoType[] sequence);
      TetrominoType Next();
  }
  ```

- **用法示例**：`var p = new SequencePieceProvider(TetrominoType.T, TetrominoType.I); var t = p.Next();`
- **约定**：序列耗尽时的行为（循环或抛出异常）在实现时确定其一。

---

## 4. 术语说明

- **不可变 / 不修改入参**：`Tetromino.Move`、`GameEngine.Step` 等方法不修改传入的对象，而是返回新对象。原对象可保留用于快照、回放与状态对比。
- **深拷贝（Clone）**：复制对象及其内部嵌套数据（如 `Board` 的二维数组），修改副本不影响原对象。`GameState.Clone()`、`Board.Clone()` 均为深拷贝。
- **墙钟时间**：系统真实流逝的时间。Core 不读取墙钟时间，仅通过 `Tick` 命令推进，下落节奏由 Wpf 层控制，从而保证回放可精确复现。
- **7-bag**：方块生成算法。每 7 个方块为一组，组内七种各出现一次，兼顾公平性与可测试性。
- **wall kick（踢墙）**：部分俄罗斯方块版本中，方块贴墙旋转时自动位移以完成旋转的机制。本项目不实现该机制，旋转失败即保持原状态。
- **确定性**：相同种子与相同命令序列必然产生相同的状态序列，是回放功能的基础。

---

## 5. 规则参数

| 项 | 规定的内容 | 定义处 |
|---|---|---|
| 棋盘尺寸 | 12 列 × 16 行 | `GameRules.BoardWidth / BoardHeight` |
| 计分 | 一次消 k 行得 `100 × k` 分（与等级无关） | `GameRules.ScoreForLines` |
| 升级 | 每累计消 10 行升 1 级 | `GameRules.LevelForLines` |
| 下落速度 | 初始 800ms，每级 ×0.85 | `GameRules.DropIntervalMs` |
| 垃圾行 | 消 2→送 1、消 3→送 2、消 4→送 4 | `GameRules.GarbageLinesFor` |
| 方块生成 | 7-bag（每 7 个一组，组内七种各一次） | `SeededPieceProvider` |
| 旋转 | 预定义 4 个旋转态点阵，无 wall kick | `TetrominoFactory` |

其他全局约定：

- 分数在 Core 中始终为 `int`；十六进制格式化仅在 `HudControl` 完成。
- 坐标 `Position(X, Y)`：原点位于左上角，X 向右、Y 向下。
- 棋盘存储 `TetrominoType?[,]`（`null` 表示空格），不含颜色信息。
- 颜色映射集中于 `Tetris.Wpf/Resources/Colors.xaml`。
- 最高分以 XML 存储于 `%APPDATA%` 下的应用目录；文件损坏或缺失时返回 0，不抛出异常。

---

## 6. 文件清单

### Core（`src/Tetris.Core`）

| 文件 | 定位 | 依赖 | 被依赖 |
|---|---|---|---|
| `Enums/TetrominoType.cs` | 七种方块类型 | 无 | 几乎所有 |
| `Enums/GameStatus.cs` | 生命周期状态 | 无 | GameState、GameEngine |
| `Enums/GameCommand.cs` | 统一输入命令 | 无 | GameEngine、MatchEngine、Replay、InputManager |
| `Models/Position.cs` | 坐标值类型 | 无 | Tetromino、Board、CollisionDetector |
| `Models/Tetromino.cs` | 方块（形状+位置+旋转） | TetrominoType、Position | GameState、Board、TetrominoFactory |
| `Models/Board.cs` | 棋盘（固定方块网格） | TetrominoType | GameState、CollisionDetector |
| `Models/GameState.cs` | 单局快照 | Board、Tetromino、枚举 | GameEngine、MatchState、ReplayPlayer |
| `Models/MatchState.cs` | 双人对战快照 | GameState | MatchEngine、ReplayPlayer |
| `Interfaces/IPieceProvider.cs` | 方块来源抽象 | TetrominoType | PieceProvider、GameEngine、MatchEngine |
| `Engine/GameRules.cs` | 规则参数集中定义 | 无 | Board、GameEngine、MatchEngine、GameLoop、测试 |
| `Engine/CollisionDetector.cs` | 碰撞检测（无状态） | Board、Position | GameEngine |
| `Engine/TetrominoFactory.cs` | 方块工厂 | TetrominoType、Tetromino、Position | GameEngine、测试 |
| `Engine/PieceProvider.cs` | 7-bag 提供器 | IPieceProvider、TetrominoType | 注入 GameEngine / MatchEngine |
| `Engine/GameEngine.cs` | 单局引擎 | provider、模型、规则、碰撞、工厂 | Wpf.GameLoop、ReplayPlayer、测试 |
| `Engine/MatchEngine.cs` | 双人编排 | provider、模型、规则 | Wpf.GameLoop、ReplayPlayer、测试 |
| `Engine/Replay.cs` | 录制与回放 | GameCommand、模型、引擎 | Wpf.ReplayFileStore、测试 |

### Wpf（`src/Tetris.Wpf`）

| 文件 | 定位 | 依赖 |
|---|---|---|
| `App.xaml(.cs)` | 入口、合并资源 | `Resources/*.xaml` |
| `Resources/Colors.xaml` | 暗色主题与方块颜色 | 无 |
| `Resources/Styles.xaml` | 按钮/文字/卡片样式 | Colors.xaml |
| `MainWindow.xaml(.cs)` | 布局、模式选择、装配 | 各控件与服务 |
| `Controls/GameBoardControl.cs` | 棋盘渲染 | Core.Board / Tetromino |
| `Controls/PiecePreviewControl.cs` | Next 预览 | Core.TetrominoType |
| `Controls/HudControl.cs` | 信息面板（分数/等级/行数） | Core.GameState |
| `Services/InputManager.cs` | 键盘→命令映射 | Core.GameCommand |
| `Services/GameLoop.cs` | 主循环（计时/Tick/暂停/倍速） | Core.GameEngine / GameRules |
| `Services/XmlHighScoreStore.cs` | 最高分 XML 持久化 | 无 |
| `Services/ReplayFileStore.cs` | 回放文件 IO | Core.Replay |

### Tests（`tests/Tetris.Tests`）

| 文件 | 覆盖内容 |
|---|---|
| `BoardTests.cs` | 棋盘尺寸、固定方块、越界、深拷贝 |
| `CollisionTests.cs` | 左右边界、底部、与固定方块重叠 |
| `RotationTests.cs` | 正常旋转、旋转失败不改变原方块 |
| `LineClearTests.cs` | 单行、双行、多行消除 |
| `ScoreTests.cs` | 消行计分（100×k） |
| `LevelTests.cs` | 累计消行升级、下落速度变化 |
| `GameEngineTests.cs` | 暂停/继续、游戏结束、操作限制 |
| `PieceProviderTests.cs` | 同 seed 同序列、7-bag 每轮七种 |
| `TetrominoFactoryTests.cs` | 七种形状点阵、旋转态数量 |
| `MatchTests.cs` | 垃圾行注入、胜负判定 |
| `ReplayTests.cs` | 同 seed + 命令 → 同终态 |
| `TestDoubles/SequencePieceProvider.cs` | 固定序列提供器（测试替身） |

---


## 7. 注意

- 所有数值规则只定义于 `GameRules`，其他模块引用常量与方法。
- 引擎方法不修改入参；骨架阶段依赖注入的 provider 字段以 `_ =` 占位，实现时替换为真实调用。
- 新增文件须按第 2 节的依赖方向放置，并在文件头注明「功能 / 依赖 / 对外接口 / 约定 / 用法示例」。
- 新增类型须先更新本文档第 3 节，保持注释、文档与代码三者一致。
