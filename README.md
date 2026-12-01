# Melody V1.0 — WPF 本地音乐播放器

## 运行方法（Windows）
1. 克隆本仓库，或下载 ZIP 并解压到本地文件夹。
2. 使用 Visual Studio 2019 打开 Melody.sln。需要安装“.NET 桌面开发”工作负载和 .NET Framework 4.7.2 Targeting Pack/Developer Pack。
3. 右键解决方案 → 还原 NuGet 程序包。项目已固定 MaterialDesignThemes 4.9.0，无需再次手动安装。首次还原需要网络。
4. Ctrl+Shift+B 生成解决方案；F5 启动。若提示缺少目标框架，先在 VS Installer 中安装 4.7.2 目标包。
5. 点击“导入音乐”，选择 TestAudio 文件夹内两段 WAV，或你自己的 MP3/WAV。双击歌曲播放。

## 当前范围
- 多选导入、重复路径检查、列表搜索、从列表移除（不删除原始文件）。
- 播放、暂停、停止、上一首、下一首；顺序、随机、单曲循环。
- 进度显示与跳转、音量与静音、文件失效/播放失败提示。
- 深色 Material Design 界面、静态唱片图案。
- 不含歌单、收藏、历史记录、持久化、歌词、动态唱片、ID3 信息及在线功能。关闭程序后音乐库清空。歌曲名称取自文件名。
- 播放依赖 Windows 媒体组件；损坏文件或系统缺少解码器时可能无法播放。

## 代码结构
- Melody/App.xaml：Material Design 主题资源。
- Melody/MainWindow.xaml：四区域界面与事件绑定。
- Melody/MainWindow.xaml.cs：导入、搜索、播放、计时和音量事件。
- Melody/Models/Song.cs：歌曲模型。
- Melody/Melody.csproj：框架版本和 NuGet 依赖。
- TestAudio：两段自行合成的 PCM WAV 测试音频，不含商业音乐。

## 手工验收清单（须在 Windows 执行）
| 编号 | 操作 | 预期 |
|---|---|---|
| T01 | 启动后点击播放 | 提示无可播放歌曲，不崩溃 |
| T02 | 导入两段测试音频，再重复导入 | 列表仍为两首 |
| T03 | 双击 Demo_A | 播放约8秒；显示时长和进度 |
| T04 | 暂停再恢复 | 从原进度继续 |
| T05 | 拖动播放进度 | 跳到相应位置 |
| T06 | 调节音量、静音、解除静音 | 声音变化；恢复滑块原设定 |
| T07 | 切换上一首、下一首 | 曲名与音频对应 |
| T08 | 选顺序播放，等待两首播放结束 | 第一首结束切第二首，最后一首结束停止 |
| T09 | 选单曲循环或随机 | 单曲循环重复当前曲；随机模式两首间切换 |
| T10 | 搜索 Demo_B，清空搜索 | 筛选正确，清空后恢复 |
| T11 | 移除正在播放歌曲 | 停止并重置界面；原文件仍存在 |
| T12 | 导入后移动文件再尝试播放 | 提示文件不存在 |

## 验证状态
源码已经过 XML 格式、XAML 事件处理函数对应关系、项目文件引用及 WAV 文件结构的静态检查。已在 Windows 使用 Visual Studio 2022 MSBuild 对 Release 配置执行还原和编译，编译成功。尚未执行启动和实际播放测试，不能把本清单视为已经通过。请以本机手工验收结果为准。

## 参考
- Material Design 4.9.0 配置：https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit/wiki/Getting-Started
- WPF MediaElement：https://learn.microsoft.com/zh-cn/dotnet/desktop/wpf/graphics-multimedia/how-to-control-a-mediaelement-play-pause-stop-volume-and-speed
