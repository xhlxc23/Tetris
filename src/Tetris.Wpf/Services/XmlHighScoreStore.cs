// =====================================================================
// 文件定位：XmlHighScoreStore.cs —— 最高分 XML 持久化
// 功能定义：
//   - 将历史最高分读写到本地 XML；程序重启时自动读取并显示
// 依赖接口用法：无 Core 依赖（仅本地文件 IO）
// 对外接口：
//   - int Load()
//       返回：历史最高分；文件不存在或损坏时返回 0，不抛异常
//   - void Save(int score)
//       参数：score 要保存的最高分；写入 %APPDATA% 下应用目录的 XML
// 关键约定：
//   - 存储路径使用 %APPDATA% 下的应用目录（避免安装目录不可写）
//   - 文件损坏/不存在时返回默认值 0，不抛异常
// 怎么用（用法示例）：
//   var store = new XmlHighScoreStore();
//   int high = store.Load();      // 启动时读取历史最高分
//   store.Save(newScore);         // 破纪录时保存
// =====================================================================

using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace Tetris.Wpf.Services;

public sealed class XmlHighScoreStore
{
    private readonly string path = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.ApplicationData), "Tetris", "highscore.xml");

    public int Load()
    {
        try
        {
            var score = XElement.Load(path);
            return score.Name == "HighScore" && int.TryParse(score.Value, out int value) ? Math.Max(0, value) : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            return 0;
        }
    }

    public void Save(int score)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            new XElement("HighScore", Math.Max(score, Load())).Save(temp);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
