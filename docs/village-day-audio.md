# 村庄白天 BGM 后期与接入记录

本次仅处理用户提供的 `Village_Day_V2.1.wav`，只读参考同名 MuseScore 工程。未重新作曲、未使用生成式音乐或音源分离、未修改原 WAV 或谱面。保持 96 BPM、2/4 拍、原音高与六个声部。

## 测量与实际处理

| 项目 | 原 WAV | 最终 Unity WAV |
| --- | ---: | ---: |
| Integrated loudness | -15.41 LUFS | -20.07 LUFS |
| True Peak | -1.40 dBTP | -6.20 dBTP |
| Short-term 最大值 | -11.6 LUFS | -16.9 LUFS |
| Short-term 中位数 | -16.6 LUFS | -20.3 LUFS |
| Loudness Range | 6.9 LU | 4.2 LU |
| 时长 | 117.8 秒 | 98.75 秒 |
| 格式 | 44.1 kHz / 双声道 / PCM16 | 48 kHz / 双声道 / PCM24 |

原 WAV 有 **1.25 秒导出前置静音**。实际谱面第 62 小节、排练号 1 位于 **77.5 秒**，第 77 小节、排练号 2 位于 **96.25 秒**。音色另有约 0.0625 秒自然起音，没有移动或量化这些起音。MuseScore 4 已安装，但 CLI 只读探测超时，未将其作为可靠分轨导出工具；采用现有立体声 WAV 进行后期。

- SoXR VHQ 从 44.1 kHz 转为 48 kHz；不变速、不变调。
- High-pass：35 Hz、二阶，只清理超低频，不额外增强低音。
- 动态 bell：检测及目标中心 2.5 kHz，Q 0.9，检测阈值线性 0.025118864（-32 dBFS），attack 25 ms、release 180 ms，cut-above、ratio 参数 0.2；FFmpeg SVF 的 `range=1` 经测试音校准，中心最大衰减约 **2.00 dB**。只在强音触发，保持其他音区。
- 原素材 6–10 kHz 能量极低，未套用全曲高架削减；保留原立体声与尾响，不叠加混响。
- Compressor：阈值 -21 dBFS、ratio **1.4:1**、attack **35 ms**、release **200 ms**、软拐点、RMS 检测、双声道取最大值联动，无 makeup。100 ms 活跃窗口实测衰减中位数 **1.09 dB**、P95 **2.37 dB**，短暂最大值 **3.52 dB**。
- 最后固定增益 **-0.93 dB**，没有用动态响度归一化或强限幅追峰值。

音量自动化使用采样级 smoothstep 插值，以下时间均指**原始 WAV**：

| 时间（秒） | 增益（dB） |
| ---: | ---: |
| 0–3.75 | +1.5 |
| 8.75–73.75 | 0 |
| 77.5 | -2.5 |
| 82.5 | -3.5 |
| 87.5 | -4.0 |
| 96.25 | -3.8 |
| 108.75–112.5 | -3.5 |
| 116.25–117.8 | -5.0 |

保留排练号 1 后的局部渐强，通过较宽缓的自动化压低配器增厚带来的整体台阶。完整 100 ms Short-term/Momentary LUFS、1 秒 RMS、250 ms RMS 步长、分段频谱和首尾波形数据保存在仓库外。

## 循环结构

比较了 1–4 小节交叠。一小节版本虽无波形爆点，但保留了约 3–4 秒明显偏弱的开头；最终采用 **4 小节／5 秒**：

1. 去掉导出前置静音 `0–1.25 秒`。
2. 将源文件末四小节 `112.5–117.5 秒` 与首四小节铺垫 `1.25–6.25 秒` 交叠。首两小节的 incoming E 很弱，以延后的等功率相位控制其在尾部 E♭/A♭ 下的暴露；后两小节主要由 G 交向 E。
3. 等功率权重为 `cos(phase)`／`sin(phase)`，其中 `phase = smoothstep(u^1.3) × π/2`。交叠后半的两小节加入最高 **+1.5 dB** 的宽缓 Hann 增益支持，两端增益和导数自然回归。
4. 文件从原 `6.25 秒` 的完整单簧管主题开始，主体按原顺序播放至 `112.5 秒`，再播放上述交叠。弱铺垫保留在交叠中，无额外整体淡入淡出。
5. 初版将 93 小节以 4 小节重叠形成 **89 小节／111.25 秒**循环；后续按用户要求删除 10 小节，当前成品为 **79 小节／98.75 秒**。末尾额外 `0.3 秒`弱释放发生在尾部声部已于交叠内淡出之后，不单独追加静音尾巴。

当前 PCM 双循环试听为 **197.5 秒**。边界采样差 **0.00597024**，与初版循环接缝相同；低于当前正常音乐一阶差分 P99.9 的 **0.02967680**。初版循环接缝与原相邻样本的跳变量仅相差约 `4×10^-8`，且未发现 10 ms 数字静音块。这能检查爆点和断流，**不能代替对和声、自然呼吸及主观音量变化的人工试听**。

## 不协和段落缩短

用户确认时间基准为游戏内 `BGM_Village_Day.wav`。谱第 27–38 小节对应旧成品 **27.5–42.5 秒**，低弦半音拨弦与上方 E 声部构成较长的不协和段。本次保留第 **27–28 小节（27.5–30.0 秒）**，删除第 **29–38 小节（30.0–42.5 秒）**，直接接第 39 小节的 A 低音段。

保留部分恰为 **2 小节／2.5 秒**，删除 **10 小节／12.5 秒**，全曲变为 **98.75 秒**。接口没有跨越剪切点的延音线，低弦自然落向 A；木管在接口处休止。采用围绕第 30 秒的 **20 ms** 短交叉衔接，保持后续重拍在原有 96 BPM 网格上。未追加音符、变速、变调或重新混音，衔接窗口外的 PCM 样本与原成品逐样本相同，原首尾循环接缝保持。后续其他同类段落没有纳入本次删改。

新接缝最大相邻样本变化 **0.00380731**，小于全曲差分 P99.9 的 **0.02967680**。无需整体增益补偿，新成品为 **-20.07 LUFS / -6.20 dBTP**。旧版成品完整备份在本次制作目录的 `originals/`，可回退。

## 文件与复现

- Unity 成品：`Game/Assets/Resources/Audio/Audio/BGM/BGM_Village_Day.wav`
- Unity GUID：`fb95c73d29910204283d382e0314db69`，由 Unity MCP 导入生成 `.meta`，后续替换保留它。
- 当前制作目录：`G:\workstation\2026Autumn_game_audio_work\20261227-village-day-v2-short-transition`
- 无损母版：制作目录下 `ready/BGM_Village_Day.wav`
- 双循环试听：`validation/BGM_Village_Day_two_loops.wav`
- 当前删改记录、输入／输出哈希及测量：`report.json`、`master-analysis/`；局部试听：`validation/BGM_Village_Day_shortened_section.wav`。原始 WAV／谱面引用、初版混音及源分析仍保留在上一版 `20261227-village-day-v1`。
- 可重复运行脚本：[process_village_day_audio.py](../tools/process_village_day_audio.py)，制作目录中也保留副本及运行说明。

最终 WAV 为 **28,440,044 字节（28.44 MB）**。用户明确要求无损 WAV 导入源，避免 OGG 源再次被 Unity Vorbis 有损编码，所以为这个路径单独登记 **36,000,000 字节**预算及理由；其他音频仍使用默认 10 MB 预算。未添加 Git LFS、未迁移历史，原件、中间音频、试听和分析均不进入仓库。素材清单记录源／成品 SHA-256；原始 WAV 与谱面保持只读。

## Unity 接入

| 文件 | 作用 |
| --- | --- |
| `Game/Assets/Scripts/GameFlow/SceneBgmController.cs` | 扩展为昼、夜、工坊三个固定音源；叠加游戏时钟的昼夜音量包络，保留单例、同状态不重播、加载事务保护、暂停及原混音路由 |
| `Game/Assets/Scripts/GameFlow/SceneBgmSettings.cs` | 增加白天资源、初始音量 0.18、淡入 2 秒 |
| `Game/Assets/Scripts/GameFlow/VillageNightMusic.cs` | 共享有效村庄状态、昼夜时段判断和时段包络配置，避免开场／结算及傍晚留白时误播白天 |
| `Game/Assets/Scripts/Editor/WorkshopMusicSetup.cs` | 增加白天 WAV 导入及配置菜单，复用原 Mixer／Settings，保留既有音量值 |
| `Game/Assets/Resources/Audio/Audio/BGM/SceneBgmSettings.asset` | 绑定最终白天 AudioClip；原工坊、夜间及 Mixer GUID 保持 |
| `Game/Assets/Scripts/Editor/Tests/SceneBgmControllerTests.cs` | 白天资源、同路径重载、循环 seek、昼夜、工坊和小游戏连续性检查 |
| `tools/audio-manifest.json`、`tools/audio_pipeline.py`、`tools/tests/test_audio_pipeline.py` | 登记成品及单路径预算；校验 PCM、GUID、依赖和预算例外 |

采用 2D Audio、Spatial Blend 0、pitch 1、循环开启，路由至原 `SceneBgm.mixer/SceneMusic`。导入参数为 **Streaming / Vorbis 0.85**、保留采样率与立体声、后台加载、关闭 preload。白天初始音量为 **0.18**，此默认值下约 -34.96 LUFS；实际音量以 Inspector 中用户现有设置为准。本次缩短音频不改写音量设置，包括 Editor 中尚未保存的调整。

白天有效条件为正式 `WorldScene`、有订单状态、未结算、非开场，默认选曲时段为游戏时间 `06:00–19:00`。普通对话与阶段更新不触发重播；同路径场景重载保持选曲。白天淡入及返回白天为 2 秒，进入工坊延续其 1.5 秒交叉淡化。工坊内编帘、上漆仍保留原 DSP 谱面时钟和独立操作音效，白天不会参与其音乐播放。

傍晚过渡按游戏时钟控制：`18:00–19:00` 白天 BGM 使用 `SmoothStep` 从设定音量减弱至 0；`19:00–19:05` 村庄昼夜 BGM 均保持静音；`19:05–19:20` 夜间 BGM 使用 `SmoothStep` 从 0 增强至设定音量，随后持续至次日 `06:00`。默认每游戏分钟对应 2 现实秒，以上三段约为 120 秒、10 秒、30 秒。暂停游戏时钟会冻结时段包络，倍速会相应加快进度；场景加载或会话切换期间保持原时段包络，避免候选会话的时钟影响旧曲。

时段默认值位于 `VillageNightMusic.cs` 的 `dayFadeOutStartHour`、`dayFadeOutEndHour`、`nightStartHour`、`nightFadeInEndHour` 和 `nightEndHour`。其 `fadeInSeconds`（2）和 `fadeOutSeconds`（3）继续用于实时场景过渡，白天及工坊也保留现有场景渐变配置；这些秒数不控制傍晚的游戏时钟渐变。同一村庄内到点启动夜间音乐时由时段包络控制渐强，避免额外叠加实时淡入。工坊 BGM、共享 Mixer、玩家 BGM 音量设置及用户未保存的白天音量调整均保持。

调音量：选择 `Assets/Resources/Audio/Audio/BGM/SceneBgmSettings.asset`，修改 `Village Day Volume`。统一 BGM 音量仍走 `SceneBgmController.SetMusicVolume` 及原 `AutumnGame.Audio.BGMVolume`，不改玩家存档格式。配置菜单：`宣纸帘 → 音频 → 配置村庄白天音乐`。

## 初版验证记录

- Unity MCP 已核对当前 `Game` 工程与 MainMenu，执行正式导入并读回 AudioClip、导入参数、Mixer、Settings 引用和 GUID。
- 导入后的游戏音频代码 C# 编译通过；Console 存在此前已出现的 `Unity.AI.Assistant` 性能日志 Sharing violation，与此次音频无关。
- Python 交付检查 fixture **27/27 通过**；本次新增 WAV 的实际格式、哈希、体积例外、`.meta` 和配置依赖已核对，Git diff 无空白错误。
- 音频资产 EditMode 测试通过。首次 Play Mode 测试确认三个固定音源及白天播放、2D／pitch／loop／Mixer 后，在“从新游戏加载结束计时 0.8 秒”这一淡入断言失败，观察时音乐已完成淡入。测试已改为受控音频组件生命周期，并计入首帧及实际等待时长；这份最后的测试计时修订尚未重编译／重测。
- 完整项目 EditMode 回归未启动：本次编译期间可用提交内存最低约 1.1 GB，首次定向测试结束后约 1.6 GB；同机之前完整回归已有内存耗尽记录。没有关闭用户 Editor 或其他应用。
- 本次测试前后两份现有字体资产和 EditorBuildSettings 的哈希保持一致，未覆盖组员修改；未保存或改动场景、Prefab，未 commit／push。

仍需人工试听双循环接缝，特别是弱木管与尾部声部交叠的和声自然程度、后半段表现力以及实际对话／音效下的遮蔽。本次未实际完成：同路径场景重载、Unity 跨循环 seek、昼夜切换、工坊进出、小游戏阶段切换、暂停及音量设置回归。这些已编写检查，但不能把配置或离线波形检查视为游戏流程通过。日志和首轮 XML 位于 `Game/Logs/BambooHarvest/VillageDayAudio/`。

## 两小节缩短版验证

- Unity MCP 已重新导入并读回 **98.75 秒／4,740,000 帧／48 kHz／立体声** AudioClip；GUID、Streaming/Vorbis 0.85、共享 Mixer 引用保持。
- C# 重编译完成，音频资产 EditMode 测试 **1/1 通过**。本轮未运行 Play Mode 或完整项目回归，游戏切换流程仍按前述未验证项目记录。
- 20 ms 新剪切处的一阶差分检查通过，窗口外音频与旧版逐样本相同；原循环首尾保持。最终音频 **28,440,044 字节**，SHA-256 为 `0ffb219fb849355312ca380cdd4ed9a7cef3c13a398668dfa09567da253575bd`。
- 现有 `.meta` 与磁盘 `SceneBgmSettings.asset` 保持，Editor 中用户尚未保存的音量调整也保留；未调用全局保存资产或改写场景。
- 本轮 XML、Unity 读回值和文件校验保存于 `Game/Logs/BambooHarvest/VillageDayAudioShortTransition/`。旧版备份、处理脚本、局部试听及 197.5 秒双循环试听均位于当前仓库外制作目录。

## 傍晚时段更新验证（2026-12-27）

- 音频专项 EditMode 测试 **18/18 通过**：包括 16 组时段边界、音频资产配置，以及实际进入 Play Mode 的场景播放测试。已验证 18:30 白天半音量、19:00 与 19:04 两首村庄音乐均停止、19:05 夜间音源以零音量启动、19:20 达到设定音量，暂停游戏时钟不推进时段包络。
- 同一播放测试也通过普通剧情阶段变化、同路径场景重载、循环末尾 seek、工坊进出、篾竹与编帘阶段、AudioListener 暂停恢复、共享音量控制及固定三个音源复用检查。
- 用户随后要求本对话跳过完整回归；已取消正在运行的完整项目测试，不将取消的回归记为通过，也未重新启动。此结论与上述已经完成的音频专项结果分别记录。
- Unity MCP 确认测试已停止、退出 Play Mode，恢复到原 MainMenu，场景未脏。用户白天音量 **0.647** 及配置资产的未保存状态均保留；两份字体资产与 EditorBuildSettings 与测试前快照一致。本轮未更改音频文件、场景、Prefab 或 `.meta`，未提交或推送。
- 专项 XML、取消记录和清理状态位于 `Game/Logs/BambooHarvest/TwilightBgm/`。长渐弱、留白及渐强的实际听感仍需人工试听。
