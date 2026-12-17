# Melody — 本地音乐播放器

当前代码在 V4 基础上加入歌单多选、素材持久保存、大歌词页和播放会话恢复。详见 [增强版使用说明](README_REFINED.md)；[V4 说明](README_V4.md) 与下文保留历史功能记录。

## 环境与启动
- Visual Studio 2019，.NET 桌面开发工作负载，.NET Framework 4.7.2 开发包。
- C# 7.3，WPF，MaterialDesignThemes 4.9.0，TagLibSharp 2.3.0（与 V2 相同）。
- 在当前 Git 仓库目录打开 `Melody.sln`，还原 NuGet 包，Ctrl+Shift+B 编译，F5 运行。后续版本继续在这个目录更新。
- 更新前关闭正在运行的 Melody，并备份 `%LOCALAPPDATA%\Melody\library.xml` 和 `theme.txt`。增强版读取旧版 XML，首次保存时会备份 v2 文件并升级到 v3；升级后避免与旧版程序交替使用。

## 版本管理

日常开发固定使用同一个名为 `Melody` 的项目目录。修改前运行 `git pull --ff-only`；完成修改和验证后运行 `git add -A`、`git commit -m "说明本次修改"`、`git push`。`main` 分支保留最新版本，历史标签可查看 V1.0、V2.0、V3.0 和 V4.0。Visual Studio 缓存和编译产物由 `.gitignore` 排除。

## V3 新功能
1. LRC：自动匹配当前音频旁同名 `.lrc`，也可点击「载入 LRC」手动读取；支持 UTF-8/BOM、常见 GB18030、UTF-16 BOM，多时间标签、时间偏移、同时间歌词合并。根据现有 250ms 定时器更新、跳转立即更新。手动选择仅当前加载有效，若希望下次自动匹配请将 LRC 改为同名并放在歌曲旁。
2. 唱片：Storyboard + RotateTransform，播放且媒体加载完成才旋转，暂停/停止/失败时暂停；切换歌曲时复位角度，恢复播放时继续旋转。
3. 封面：使用 TagLibSharp 读取当前歌曲的内嵌图片，优先正面封面。无封面或读取失败时显示默认唱片，不修改原歌曲。
4. 主题：左侧底部按钮切换深浅主题，PaletteHelper 与 DynamicResource 更新颜色，设置独立写入 `%LOCALAPPDATA%\Melody\theme.txt`。音乐库 XML 格式不变。

## 测试音频（原有合成测试音频，不含商业音乐）
| 文件 | 测试内容 |
|---|---|
| Demo_Tagged.mp3 | 约8秒，原有标题/歌手/专辑信息，新增原创 JPEG 内嵌封面，配套同名 LRC |
| Demo_A_8s.wav | 8秒，无封面，同名 LRC 包含 +200ms 偏移、多时间标签及同时间双语歌词 |
| Demo_B_12s.wav | 12秒，无封面，无同名歌词，测试降级显示 |
| Invalid_Lyrics.lrc | 无有效时间标签，手动载入测试错误处理，不应覆盖已载入的正常歌词 |

测试顺序：导入 V3 的三首音频 → 双击 Demo_Tagged，检查封面及歌词 → 暂停/恢复、拖动到 4.5s 及向前拖动 → 切换 Demo_A，检查默认唱片及歌词 → 切换 Demo_B，检查旧歌词清空 → 手动载入有效 LRC、再载入 Invalid_Lyrics → 深浅切换和重启验证 → 对 V2 13 项功能做回归测试。短音频可以开启单曲循环反复测试。

## 文件结构与答辩重点
- MainWindow.xaml：导航、列表、播放控件、右侧唱片和歌词。
- MainWindow.xaml.cs：V1/V2 播放逻辑，新增调用展示功能的入口。
- MainWindow.Library.cs：V2 音乐库管理与 XML 持久化；只调整了弹窗文字颜色。
- MainWindow.Presentation.cs：V3 动画、封面、歌词加载/高亮、主题设置。
- Models/LrcLyrics.cs：解析 LRC 时间标签、合并/排序、二分查找当前行。
- App.xaml：Material Design 基础主题与可动态替换的颜色资源。

## V3 验证记录与限制
已做 XML 解析、26 处事件引用、29 个命名控件唯一性、项目文件引用、动态资源键、V2 音乐库代码及 NuGet 版本差异核查，已用 ffprobe 验证 MP3 音频及嵌入 JPEG 流。已在 Windows 使用 Visual Studio 2022 MSBuild 完成 NuGet 还原和 Release 编译；尚未启动程序或手工验收播放、歌词、封面与主题功能，请以本机验收结果为准。当前以本地 MP3/WAV、行级歌词为目标，不支持在线下载歌词、逐字卡拉 OK、联网同步或实时频谱；手动歌词路径不持久化。
