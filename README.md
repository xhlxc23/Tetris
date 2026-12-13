# 俄罗斯方块课程设计

基于 C#、.NET 10 和 WPF 的桌面俄罗斯方块，支持单人、本地双人对战、最高分保存和对局回放。

## 环境要求

- Windows 10/11（WPF 桌面应用仅面向 Windows）
- .NET 10 SDK
- 可选：Visual Studio 2022 或其他支持 .NET 10/WPF 的 IDE

## 构建、测试与运行

在仓库根目录执行：

```powershell
dotnet restore TetrisSolution.sln
dotnet build TetrisSolution.sln
dotnet test TetrisSolution.sln
dotnet run --project src/Tetris.Wpf/Tetris.Wpf.csproj
```

WPF 窗口也可在 Visual Studio 中将 `Tetris.Wpf` 设为启动项目后运行。自动化测试位于 `tests/Tetris.Tests`，主要覆盖 Core 游戏规则。

## 游戏操作

### 单人

| 操作 | 按键 |
|---|---|
| 左移 / 右移 | ← / → |
| 顺时针旋转 | ↑ |
| 逆时针旋转 | Z |
| 软降 | ↓ |
| 硬降 | Space |
| 暂停 / 继续 | P 或窗口中的按钮 |

### 双人本地对战

玩家一使用单人按键；玩家二使用以下按键：

| 操作 | 按键 |
|---|---|
| 左移 / 右移 | A / D |
| 顺时针旋转 / 逆时针旋转 | W / Q |
| 软降 / 硬降 | S / F |

在右侧选择单人或双人模式，再点击“开始游戏”。双人模式下，消除多行会向对方发送垃圾行。

## 规则与存档

- 棋盘为 12 列 × 16 行；每次消除 `k` 行得 `100 × k` 分。
- 累计每消除 10 行升一级；等级越高，下落间隔越短。
- 方块采用 7-bag 生成；给定相同种子和命令序列可重现同一局。
- 最高分保存为 XML，位于 `%APPDATA%\Tetris\highscore.xml`。
- 回放保存为 JSON；可在界面中保存当前对局或打开已有回放。

## 项目结构

```text
src/
  Tetris.Core/   游戏模型、规则、引擎、对战与回放
  Tetris.Wpf/    界面、键盘输入、游戏循环与文件存取
tests/
  Tetris.Tests/  Core 单元测试与测试替身
```
