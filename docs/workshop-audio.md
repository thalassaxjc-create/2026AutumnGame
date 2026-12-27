# 工坊 BGM 后期与接入记录

## 实际交付

原件保持在 `E:\courses\大三上\game\音乐包\背景音乐\Workshop_V1.wav`，另外归档到仓库外批次目录的 `originals/`。母版、处理中间文件和三次循环检查文件均未放入 Unity 仓库。

批次目录：`G:\workstation\2026Autumn_game_audio_work\20261227-workshop-v2-v2`。

| 文件 | 格式 | 时长 | 综合响度 | True peak | 体积 |
| --- | --- | --- | --- | --- | --- |
| `Workshop_V1.wav` | 44.1 kHz，立体声，PCM 16-bit | 68.700 秒 | -20.99 LUFS | -3.35 dBTP | 12,118,724 字节 |
| `ready/Workshop_V2.wav` | 48 kHz，立体声，PCM 24-bit | 76.8681875 秒 | -21.01 LUFS | -5.81 dBTP | 22,138,082 字节 |
| Unity `Workshop_V2.ogg` | 48 kHz，立体声，Vorbis quality 6 | 76.8681875 秒 | -20.98 LUFS | -5.98 dBTP | 1,225,478 字节 |

Unity 路径：`Game/Assets/Resources/Audio/Audio/BGM/Workshop_V2.ogg`；GUID：`728368eda8641294e838f223ffc6154b`。WAV 母版超过 10 MB，因此保存在上述仓库外目录，Unity 使用同版 OGG。

## 后期参数

- SoXR VHQ 重采样到 48 kHz，Rubber Band 4.0 R3 离线处理，`--tempo 0.88 --pitch 0 --centre-focus`。音高不变，不量化节奏，不添加乐器、旋律或混响，保留原录音空间感。
- 速度处理后的时长为 78.0681875 秒，符合 `68.7 / 0.88`。循环交叉衔接重叠 1.2 秒，因此最终循环长度为 76.8681875 秒；没有进一步改变演奏速度。
- High-pass：40 Hz，2-pole。220 Hz、Q 0.8、-0.6 dB，轻减低中频堆积；2.8 kHz、Q 0.8、-0.7 dB，柔化存在感；4.5 kHz 以上 High shelf -2 dB。
- 原曲 37 秒前后分别为 -23.27 / -19.51 LUFS。后段在对应拉伸时间附近以 2 秒过渡渐降 1.2 dB，保留前后演奏起伏。这是局部段落平衡，没有在文件首尾添加整体淡入淡出。
- Compressor：阈值 -24 dBFS，ratio 1.6:1，attack 32 ms，release 200 ms，soft knee，双声道联动、RMS 检测、无自动 makeup。100 ms 窗口测得中位衰减 0.37 dB、95 分位 3.07 dB、最大 4.27 dB。
- 循环使用 1.2 秒 equal-power 交叉衔接，将开头的重叠段转到结尾，接缝之后直接续接相邻采样。没有添加静音段，没有整体 fade-in / fade-out。接缝处理后使用固定增益约 +3.45 dB，最终 LRA 为 8.5 LU。
- 原曲与拉伸成品的音级能量分布余弦相似度为 0.99926；该指标辅助检查音高分布，不能替代人工听审。

处理脚本为 `tools/process_workshop_audio.py`；完整参数、SHA-256、响度及接缝测量位于批次目录的 `report.json`。官方 Rubber Band 工具及 NumPy、SoundFile、SoXR 安装在项目外临时目录，没有更改全局 Python 环境。工具来源：[Rubber Band 官方下载](https://www.breakfastquay.com/rubberband/)。

## Unity 音频结构

检查时项目没有统一 AudioManager、AudioMixer、BGM 音量设置或村庄白天 BGM。工坊保存场景包含篾竹、编帘、上漆各一个控制器，没有保存的 AudioSource；音乐和操作音效此前由各系统运行时创建。场景检查通过 Unity MCP 调用编辑器预览场景 API 完成，未保存场景。

| 文件 | 作用 |
| --- | --- |
| `Game/Assets/Scripts/GameFlow/SceneBgmController.cs` | 统一管理两个跨场景 2D 循环音源。场景切换为 1.5 秒交叉淡化，工序切换不改变播放位置。 |
| `Game/Assets/Scripts/GameFlow/SceneBgmSettings.cs` | 保存资源引用、工坊音量与交叉淡化时长。 |
| `Game/Assets/Resources/Audio/Audio/BGM/SceneBgmSettings.asset` | 实际配置；工坊初始音量 0.20、切换 1.5 秒。可在 Inspector 调整。 |
| `Game/Assets/Resources/Audio/Audio/Mixers/SceneBgm.mixer` | Master 下分为 SceneMusic 与 RhythmMusic。`BGMVolume` 统一调整音乐；`RhythmVolume` 防止工坊原小游戏乐曲与背景音乐叠加。 |
| `Game/Assets/Scripts/GameFlow/VillageNightMusic.cs` | 保留既有夜间时段、音量、日夜渐变配置，改为由共享控制器播放；已有夜间音频及 GUID 保留。 |
| `Game/Assets/Scripts/Minigames/Weaving/WeavingTablePreview.cs` | 仅将原乐曲音源路由至 RhythmMusic，保留谱面、DSP 时钟、教学暂停和落梭音效。 |
| `Game/Assets/Scripts/Minigames/Lacquer/LacquerMinigameController.Music.cs` | 同样只接入乐曲混音分组，不改谱面和操作音效。 |
| `Game/Assets/Scripts/Editor/WorkshopMusicSetup.cs` | 菜单 `宣纸帘/音频/配置工坊与场景音乐`，通过编辑器 API 创建混音和配置资产；后续调用保留已调整的音量、时长和现有 GUID。 |

工坊音源 `Spatial Blend = 0`、`loop = true`、`pitch = 1`。OGG 导入为 Streaming / Vorbis quality 0.85，保留采样率与立体声、后台加载、关闭预加载。WAV 与 OGG 的速度变化都已经烘焙到文件中。

已有夜间音乐为 -25.74 LUFS、音量 0.35，运行平均响度约 -34.86 LUFS；工坊 OGG 为 -20.98 LUFS、音量 0.20，约 -34.96 LUFS。项目没有白天音乐可供直接比较，离开工坊时恢复已有夜间音乐或原有白天静音状态。

统一音量接口为 `SceneBgmController.SetMusicVolume(0..1)`，保存在独立的 `PlayerPrefs` 键 `AutumnGame.Audio.BGMVolume`。不改变全局 AudioListener 音量、存档界面暂停逻辑或操作音效音量；全局 AudioListener 暂停会同时冻结音乐播放和切换渐变。

## 验证记录

- WAV 和 Unity OGG 均实际解码为连续三次循环，检查两处接缝。OGG 接缝采样跳变量为 0.00220，低于整段相邻采样差的 99.9 分位 0.03387；接缝两侧 100 ms RMS 仅相差约 0.52 dB。没有发现接缝采样尖峰或新增静音。三次循环音频位于批次目录 `validation/Workshop_V2_three_loops.wav`。
- Unity MCP 配置后已读取 AudioClip 的时长、48 kHz、立体声、混音分组与 GUID；初始编译检查无错误。
- 收尾时 Unity 已在 MainMenu 编辑模式，未处于编译或播放状态；再次读取到工坊音量 0.20、切换 1.5 秒、Streaming / Vorbis quality 0.85、后台加载与关闭预加载。Console 未发现新增音频编译错误，仍有已有 Unity AI Assistant 插件的 `assistant-perf.jsonl` 日志文件占用错误，未修改该插件。
- 自动化用例 `SceneBgmControllerTests` 检查实际场景进出、交叉淡化、篾竹与编帘阶段连续性、两个固定音源、原谱面时钟与音效分组、全局暂停恢复和音乐音量。
- 最终音频定向验证 **2/2 通过，0 失败、0 跳过**，包含实际场景播放与上述工位、暂停、混音检查；结果位于 `Game/Logs/BambooHarvest/WorkshopAudio/targeted-final-results.xml`。音频交付工具的 Python 测试 **15/15 通过**，包括缺少混音配置 `.meta` 和替换时 GUID 变化的提交检查。
- 已启动完整项目 EditMode 回归。运行期间系统可用提交内存降至约 **1.72 GB**，通过 Unity MCP 主动取消；取消清理时 Unity Test Framework 的 `RestoreSceneSetupTask` 报错，未生成完整回归 XML。已退出测试 Play Mode 并恢复 MainMenu 编辑状态。全套回归记为**未完成**，没有将其记为通过；取消说明保存在同目录 `full-cancellation.json`、`full-summary.json`。
- `git diff --check` 通过，新增 Unity 资源与脚本都有 `.meta`，音乐 GUID 和成品 SHA-256 与清单一致。本次工坊新增音频为 1,225,478 字节；包括此前夜间 BGM 在内，工作区未提交音频合计 3,132,483 字节，单个均低于 10 MB。回归引起的字体生成缓存已按静态配置核对后还原，保留原有字体与构建设置本地修改。
- 三次循环检查为客观解码与波形检测，未进行人工听审。没有切换分支、提交或推送 Git。
