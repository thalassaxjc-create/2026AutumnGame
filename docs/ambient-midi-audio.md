# Ambient MIDI 制作与接入记录

## 原始材料与离线音源

本轮仅渲染用户提供的两首 MIDI，保留原文件，不调用生成式音乐服务，不重新作曲或量化节奏。

| MIDI | 原速度与拍号 | 音符数 | 原事件时长 | 保留配器 |
| --- | --- | ---: | ---: | --- |
| `Game/Assets/Resources/Audio/Audio/BGM/Village_Day_Ambient.mid` | 66 BPM，3/4 | 130（钢琴 52、竖琴 78） | 142.727287 秒 | 钢琴低音与竖琴分解和弦 |
| `Game/Assets/Resources/Audio/Audio/BGM/Workshop_Ambient.mid` | 70 BPM，3/4 | 135（钢琴 46、尼龙弦吉他 89） | 119.142877 秒 | 柔和钢琴与尼龙弦吉他 |

使用本机 `C:/Program Files/MuseScore 4/sound/MS Basic.sf3`；bank 0 的 Grand Piano、Nylon String Guitar、Harp 分别为零起始 program 0、24、46。音源 SHA-256：`5ea2375e8bd7d8e71def1036978c1621e85b66934169b6a2744b27b9b3c2d99c`。音源留在原安装目录，不复制进项目；本机附带许可全文原样保存在 [MS Basic 许可](audio-sources/MS-Basic-License.md)，交付时保留其署名和版权通知。

离线工具为 [FluidSynth 2.6.4 官方 Windows x64 便携版](https://github.com/FluidSynth/fluidsynth/releases/tag/v2.6.4)、Python 3.11、NumPy 2.4.6、SciPy 1.17.1、SoundFile 0.14.0 及本机 FFmpeg 9.0.2。FluidSynth 使用 48 kHz、7 阶插值、256 复音，关闭内建 chorus 和 reverb。逐原始事件渲染两个声部，不经 MIDI 导入器重新解释节奏；音高、note_on/off tick、速度、原力度及节目号保持不变。仅将两个声部的 CC10 声像微调为 57 和 71。

## 分轨处理与混音

| 声部 | EQ | 声部增益 |
| --- | --- | --- |
| 村庄钢琴 | 40 Hz 二阶高通；210 Hz、Q 0.8、-0.7 dB；3.2 kHz high shelf、Q 0.707、-1.2 dB | -1.2 dB |
| 村庄竖琴 | 90 Hz 二阶高通；2.8 kHz、Q 0.9、-1.2 dB；6.5 kHz high shelf、Q 0.707、-1.0 dB | 0 dB |
| 工坊钢琴 | 40 Hz 二阶高通；210 Hz、Q 0.8、-0.7 dB；3.2 kHz high shelf、Q 0.707、-1.2 dB | -1.0 dB |
| 工坊尼龙弦吉他 | 90 Hz 二阶高通；3 kHz、Q 0.85、-1.6 dB；5.5 kHz high shelf、Q 0.707、-1.4 dB | -0.3 dB |

两曲使用轻度 RMS 压缩，ratio 1.35:1，attack 35 ms、release 220 ms。阈值作用于未做最终响度增益的低电平渲染混音，不能直接套到最终 WAV：村庄 -44.7781 dBFS RMS，活跃段增益衰减中位数约 0.106 dB、95 分位 1.643 dB、最大 2.880 dB；工坊 -44.2030 dBFS RMS，中位数 0.116 dB、95 分位 1.486 dB、最大 2.395 dB。

空间处理使用确定性扩散小空间脉冲响应，交叉声道比例 0.15，湿声经 160 Hz 高通及 5.5 kHz 低通。村庄 RT60 约 0.9 秒、湿声振幅比例 0.065，保留轻微开放空间感；工坊约 0.55 秒、0.035，更近、更干。

最终使用线性总增益逼近 -19 LUFS-I，村庄 +25.34 dB、工坊 +24.65 dB。工坊受预留 -2.1 dBTP 峰值上限约束，保留为 -19.52 LUFS-I，没有为追响度加硬限制器。保留自然释放与混响尾音，仅删除事件之后的无声渲染冗余，并在已经低于 -80 dBFS 的不可闻末端加 5 ms 防点击包络，没有音乐性整体淡入淡出。

## 最终音频与测量

两曲均为 **48 kHz、24-bit PCM、立体声 WAV**，Unity 项目内路径如下。

| 最终资产 | 时长 | 字节数 | LUFS-I | True Peak | LRA |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Game/Assets/Resources/Audio/Audio/BGM/Village_Day_Ambient.wav` | 143.626229 秒 | 41,364,398 | -19.03 | -2.51 dBTP | 6.1 LU |
| `Game/Assets/Resources/Audio/Audio/BGM/Workshop_Ambient.wav` | 119.881083 秒 | 34,525,796 | -19.52 | -2.10 dBTP | 5.7 LU |

既有成品参考实测：`BGM_Village_Day.wav` 为 -20.07 LUFS-I / -6.20 dBTP；`Workshop_V2.ogg` 为 -20.98 LUFS-I / -5.98 dBTP。新曲在 Unity 中分别乘相对增益 **0.887** 和 **0.845**，再乘既有村庄/工坊场景音量及共享 Mixer 总音量；不覆盖用户现有或未保存的音量设置。

两首新增音频合计 **75,890,194 字节**。用户本轮明确要求 PCM WAV 导入源，因此两个最终路径各登记 `delivery_format: wav_pcm`、48,000,000 字节的单路径预算及原因；不先编码 OGG 再解码成 WAV。既有白天 WAV 的 36,000,000 字节预算及其他资产默认 10,000,000 字节预算保持不变。没有引入 Git LFS、修改 LFS 配置或迁移历史。

SHA-256：

| 文件 | 校验值 |
| --- | --- |
| `Village_Day_Ambient.mid` | `593d74cfe205a0193335da5a640f8eea1c70e6563c73095dc0c78d1cb171141e` |
| `Workshop_Ambient.mid` | `03e1355bb6b796fe0c69d88ca550b01dc0c8051acdb739df0cb1df60c16d2e65` |
| `Village_Day_Ambient.wav` | `e22965045604a39689fc16bb4387799d69111ae90f72ad8d0af67ec2f7894785` |
| `Workshop_Ambient.wav` | `f9b468e09988bd653389f4764123db8c4325047a06e2f92d607a017b7cdc1162` |

## Unity 播放规则

继续使用 `SceneBgmController`、`SceneBgmSettings.asset` 和 `SceneBgm.mixer`，共五个固定 2D AudioSource，pitch 保持 1。原三个槽位保留，新增工坊和白天 Ambient 两个槽位；不在切曲、每帧更新或工序转换时重复创建音源。

- 白天村庄通常优先 Ambient。工坊根据当前资金选择曲目：`Funds < XiaoPiFunds || Funds < XiaoBaiFunds` 时用原工坊曲；`Funds >= XiaoPiFunds && Funds >= XiaoBaiFunds` 时用工坊 Ambient，打平视为不落后。资金状态变化时按新的条件选曲，不再以“每日接单后首次进入工坊”决定原曲。Snapshot 中 `WorkshopOriginalMusicDay` 及缺省值 0 仅为旧存档兼容保留，不再驱动播放。
- 白天触发真实主线或支线时，切入原白天曲一次。主线对话、北街三条支线、教学/返修、茶摊接受、府上消息/验纸和斑竹潜行有明确入口；普通闲聊、商店查看与视图刷新不触发。按订单引用、日期及 cue 去重，原曲播放中不会因重复事件重头开始；夜间事件不排到次日。
- 白天和工坊四首曲目为 `loop=false`。每首自然结束后，随机保留 **8–20 个未缩放现实秒**的环境音时间；村庄随后播放 Ambient，工坊按当时资金状态选择原曲或 Ambient。留白内的新白天任务请求仍排队，不缩短已经开始的间歇。
- 工坊阶段切换保持连续；同路径普通重载保持当前曲及等待状态。加载或会话事务期间保留旧状态，提交新订单引用后重置该场景的序列与临时任务队列。
- 工坊内 24:00 调用 `SettleDay` 时竞争者资金会增加，结算等待与仍在同一工坊的跨日不视为新入场。控制器使用 `workshopDeparturePending` 保护该段离场等待：已经播放的曲目继续，不因结算排名变化切换或重新起曲；音源已停或曲终留白时保持不启动下一曲，并取消未完成的入场静音等待。真正离开工坊、换会话或 `OnDisable` 清除保护，次日实际返回才按当前资金重新选曲。保护期间保留 `sequenceArea = Workshop`，继续静音 `RhythmMusic`，操作音效不变。
- 村庄 Ambient 转入工坊 Ambient 时，先把旧曲淡出至完全静音，随后等待 **2 个未缩放现实秒**，再按正常工坊淡入时长播放 Ambient；不是从开始淡出时计时。等待中离开工坊、资金转为落后或切换会话会取消等待。其他工坊切换沿用约 1.5 秒交叉淡化，回到村庄白天使用约 2 秒淡入。两首白天变体都受现有 18:00–19:00 渐弱包络控制；19:00–19:05 留白，夜晚 19:05–19:20 渐强，夜间曲仍 `loop=true`。
- `BGMVolume` 及 `AutumnGame.Audio.BGMVolume` 玩家设置保留；工坊内连同曲间休息持续静音 `RhythmMusic`，保留谱面 DSP 时钟、暂停和恢复，操作音效仍使用独立音源。

`WorkshopMusicSetup` 对最终 WAV 应用 Streaming、Vorbis 0.85、PreserveSampleRate、Stereo、后台加载、关闭预加载。音源与混音参数继续放在共享配置中，场景及 Prefab 无需另建并行音乐系统。

工坊入口的额外静音由 `SceneBgmSettings.workshopAmbientEntrySilenceSeconds` 设置，代码默认 2 秒，与曲终随机 8–20 秒独立。规则更新不保存 `SceneBgmSettings.asset`，保留用户未保存的白天、工坊音量及原有设置。

本轮修改的脚本与配置如下；路径中的脚本均位于 `Game/Assets/Scripts/`。

| 文件 | 改动 |
| --- | --- |
| `GameFlow/SceneBgmController.cs` | 五个固定音源、白天任务变体、按资金选择工坊变体、Ambient 跨场景先淡出再留白、曲间留白、跨日离场等待时禁止新起曲、流式曲目重播游标重置及工坊节奏分组持续静音 |
| `GameFlow/SceneBgmSequence.cs` | 新增原曲请求、等待排队及 Ambient 恢复状态 |
| `GameFlow/SceneBgmSettings.cs` | 两个 Ambient AudioClip、相对增益、曲终留白及工坊 Ambient 入口额外静音秒数 |
| `GameFlow/WorkshopOrder.Music.cs`、`GameFlow/WorkshopOrder.Persistence.cs` | 原每日工坊音乐标记及保存、恢复保留为旧存档兼容，不再决定选曲 |
| `Save/SaveFileCodec.cs` | 将新音乐标记列为旧存档可缺省字段，缺失时按 0 恢复 |
| `GameFlow/TemporaryDialogueEntryPoint.cs`、`GameFlow/NorthStreetDialogue.cs`、`GameFlow/WorkshopCustomerDialogue.cs`、`GameFlow/WorkshopOrderMarket.cs` | 在实际任务和支线入口通知现有音乐控制器 |
| `Editor/WorkshopMusicSetup.cs` | 两首 Ambient WAV 的 Streaming/Vorbis 导入设置 |
| `Editor/Tests/SceneBgmControllerTests.cs`、`Editor/Tests/SceneBgmSequenceTests.cs`、`Editor/Tests/WorkshopOrderMusicTests.cs` | 本轮定向资源、播放和存档兼容测试 |
| `Game/Assets/Resources/Audio/Audio/BGM/SceneBgmSettings.asset` | 绑定两个新 GUID，保存相对增益 0.845/0.887 与留白 8/20 秒；原资源引用和既有音量字段保留 |
| `tools/audio-manifest.json`、`tools/audio_pipeline.py`、`tools/tests/test_audio_pipeline.py` | 登记素材、许可与体积例外，显式 PCM 预算上限支持 48 MB |

新音频和新脚本的 `.meta` 已由 Unity 生成。原 AudioMixer 与场景、Prefab 未改动；测试前后的字体资产、EditorBuildSettings 也保持一致。

## 仓库外复现材料

稳定归档目录：`G:/workstation/2026Autumn_game_audio_work/20261227-ambient-midi-v1/`，共 25 个文件、610,601,585 字节。该目录在 Unity 工程及整个 Git 仓库之外，保存 `render_ambient_midi.py`、`render-arguments.json`、`reports.json`、`README.md`、许可、逐曲分轨、处理 WAV、最终母版与检测日志。最初制作位于 `%TEMP%/codex-ambient-midi-production-20261227-v1/`，交付以稳定归档为准。完整记录及中间文件不复制进 Assets；用户已放入 Assets 的原 MIDI 不覆盖或删除。

复现命令：

```powershell
$env:PYTHONPATH = Join-Path $env:TEMP 'codex-workshop-audio-tools/python'
$env:OMP_NUM_THREADS = '1'
$env:OPENBLAS_NUM_THREADS = '1'
$env:MKL_NUM_THREADS = '1'
python -X utf8 -B 'G:/workstation/2026Autumn_game_audio_work/20261227-ambient-midi-v1/render_ambient_midi.py' `
  --repo 'G:/workstation/2026Autumn_game' `
  --work 'G:/workstation/2026Autumn_game_audio_work/20261227-ambient-midi-v1' `
  --ffmpeg "$env:TEMP/codex-audio-tools/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe" `
  --fluidsynth-dll "$env:TEMP/codex-ambient-midi-tools/fluidsynth-v2.6.4-win10-x64-cpp11/bin/libfluidsynth-3.dll" `
  --soundfont 'C:/Program Files/MuseScore 4/sound/MS Basic.sf3'
```

可用 `--only Workshop_Ambient` 或 `--only Village_Day_Ambient` 单独处理。同目录重跑校验 MIDI hash 并复用同长度分轨；完整重渲染应改用新的仓库外 `--work` 目录。脚本只制作文件，不执行 Git、复制进 Assets 或修改 Unity 配置。制作材料已稳定归档，但 FFmpeg、FluidSynth 和 Python 扩展依赖目录仍在 TEMP；若被系统清理，可按上述版本恢复依赖，并重新指定 `--ffmpeg`、`--fluidsynth-dll`、`PYTHONPATH`。SoundFont 使用本机 MuseScore 安装位置，没有下载新音源。

## 验证记录

以下 **47/47** 等结果来自 Ambient 最初接入时的历史验证，涵盖当时的每日首次工坊规则；不能作为本轮资金选曲和入口 2 秒静音规则的验证结论。本轮新规则的实际检查结果由完成验证的协作者另行补充。

- 离线检测：两首无 NaN/Inf 或削波；每个 MIDI 起音均在对应声部分轨的 120 ms 窗中检出有声，钢琴/竖琴为 52/78、钢琴/吉他为 46/89，无丢失声部迹象；原始文件 hash 与制作前一致。
- 静音检测：两首均无低于 -65 dBFS 且持续超过 1.5 秒的异常静音；自然尾音保留到约 143.276229 秒与 119.531083 秒，最后样本归零。
- Unity MCP 已读回两首 AudioClip 的 48 kHz、立体声、时长、Streaming/Vorbis 0.85，以及 SceneMusic 分组、共享 Mixer 与新引用。工坊预览场景检查通过既有只读检查入口完成，未保存场景。
- 定向 EditMode 测试最终 **47/47 通过**（20 项顺序状态、9 项每日标记和存档、18 项时段/资产/播放检查），其中实际进入 Play Mode 验证五源复用、普通阶段及同路径重载续播、任务切原曲且不频繁重启、自然曲终留白、Ambient 再次播放、每日首次与后续工坊进入、篾竹/编帘、RhythmMusic 留白静音、暂停、音量及黄昏过渡。曲尾检查使用 seek，留白恢复部分由测试推进序列时间，未声称完整播放整曲或人工聆听。
- 初轮 45/47 后修复两处真实边界：自然完成的流式音源重播前重置游标；严格 JSON 解码将新音乐日标记视为旧档可缺省。原始失败 XML 与最终通过 XML 均保留，最终结果不替代原始记录。
- Python 音频资产检查工具 fixture **27/27 通过**；实际 inventory 无错误，新增音频合计 75,890,194 字节，两个最终文件均在各自 48 MB 显式预算内。
- Console 保留此前已出现的 `Unity.AI.Assistant` 性能日志文件 Sharing violation，以及两条被 MCP 标为 Exception 的测试结果保存消息；最终测试无失败，未出现新增游戏脚本编译错误。未清空用户 Console 或修补无关插件。
- 最终 Unity 已退出 Play Mode、没有测试运行、恢复到原 MainMenu，场景未脏。用户未保存的白天音量 **0.647**、工坊音量 **0.386** 及配置资产脏状态保留，玩家 BGM 总音量仍为 **1.0**。两份字体与 EditorBuildSettings 的文件哈希与本轮前快照一致。
- 配置读回、最终状态、Console、inventory、初轮和最终测试 XML 保存在 `Game/Logs/BambooHarvest/AmbientMidi/`。
- 完整回归：按用户在本对话的明确要求跳过。
- 人工试听尚未完成：需检查高音柔和度、竖琴/吉他颗粒、与对话/竹加工音效的余量，以及场景实际过渡听感。

本轮不自动提交或推送 Git。提交前仍须统计新音频合计体积，并将实际音频、Unity 生成的 `.meta`、配置与本轮脚本一并纳入审阅范围。

### 资金选曲与工坊入场静音更新（2026-12-27）

- Unity 编译通过；仅过滤执行三个音频相关测试类，**69/69 通过**：`SceneBgmSequenceTests` 28 项、`WorkshopOrderMusicTests` 23 项、`SceneBgmControllerTests` 18 项。结果保存在 `Game/Logs/BambooHarvest/AmbientTransitions/targeted-results.xml`，未执行完整项目回归。
- Play Mode 实测村庄 Ambient 完全停止后，入场静音的剩余时间为 **2 秒**；等待中五个 BGM 音源均未播放，暂停冻结计时，之后正常淡入工坊 Ambient。资金在等待中转为落后时取消等待并淡入原工坊曲。
- 实测分别低于任一竞争者均播放原曲；仍符合原曲条件时不重启。原曲自然结束后的留白不因资金变为打平而缩短，留白结束后按最新资金选择 Ambient。额外纯模型用例覆盖严格比较、边界资金和实际交易收支。
- 曲终检查使用 seek，部分 8–20 秒等待由测试定向推进；工坊入口的 2 秒等待使用实际时间。未重新渲染音频，未进行人工试听；Console 中已有的 Unity AI 插件消息单独记录，不清空用户日志。
- 最终经 Unity MCP 读回：恢复 MainMenu、退出 Play Mode、无测试运行、场景未脏；白天音量 **0.647**、工坊音量 **0.386**、配置未保存状态及玩家总音量 **1.0** 均保留，入场静音为 **2 秒**。磁盘配置与 `BambooWorkbenchView.cs` 的 SHA-256 与修改前一致。
- Console 保留原有 Unity AI 性能日志文件占用错误及测试结果保存消息，未发现新增游戏脚本编译错误。最终读回、Console、保护文件核对与测试 XML 均在 `Game/Logs/BambooHarvest/AmbientTransitions/`；未提交或推送。

### 工坊跨日离场等待保护更新（2026-12-27）

本次只调整音乐控制器在结算等待和同工坊跨日时的起曲资格，不修改 `SettleDay` 结算、竞争者收入、日历或场景流转，不重新渲染音频。资金选曲与曲终随机 8–20 秒规则保留，但 `workshopDeparturePending` 生效时禁止新起曲，直到真正离开工坊、换会话或控制器停用后清除。`WorkshopOriginalMusicDay` 及旧每日 API 仅为存档兼容保留，不驱动播放。

Unity 编译通过；仅执行新增的 `SceneBgmControllerTests.WorkshopSettlementDoesNotRestartMusicBeforeNextDayDeparture`，**1/1 通过**，实际进入 Play Mode 验证：

- 工坊 Ambient 播放中到达 24:00，结算增加竞争者资金后继续原 Ambient，不启动原工坊曲；当前曲自然结束后保持无 BGM，`RhythmMusic` 仍静音。
- 调用结算界面真实的下一天入口并逐帧检查跨场景过程，无原曲短暂启动；到达村庄后恢复白天 Ambient，次日真正重进工坊再正常按资金选择原曲。
- 同一 Play Mode 会话第二天的曲终留白中，模型同帧结算并推进到下一天，即使没有渲染帧观察到 `DayEnded=true`，仍保持工坊待离场保护，无任何 BGM 重启；五个 AudioSource 继续复用。

结果保存在 `Game/Logs/BambooHarvest/WorkshopMidnight/targeted-results.xml`。曲尾使用 seek，曲终留白部分由测试定向推进，未进行整曲人工试听。上面的 **69/69** 与更早的 **47/47** 保留为历史记录；完整项目回归继续按用户要求跳过。未提交或推送。
