# 音频改造交付规范

## 基线与提交边界

- 评审基线：`8783dfe`；工作分支：`feat/audio-overhaul`。
- 开发环境采用 VS Code Codex；场景检查、资产导入及其他 Unity 操作通过 Unity MCP。
- 按音频基础设施、既有事件接入、素材替换、新事件、混音分别提交；工具与流程准备可单独提交。未实施的阶段不创建占位提交。
- 本轮沿用现有 Git；不引入 Git LFS，不修改现有 LFS 配置，不迁移历史。
- 本文件和 Python 工具只准备转换交付包，不代表已完成 Unity 音频系统或游戏内验证。

## 格式与体积

| 类型 | 首选格式 | 处理规则 |
| --- | --- | --- |
| BGM、长环境音 | OGG Vorbis | 在仓库外用 FFmpeg 转换，保留已确认的采样率、声道和时序 |
| 短音效 | WAV | 优先保留清晰起音；确有体积需要时评估 OGG |
| 原始录音、无损源文件、中间处理文件 | 按制作需要 | 保存在独立于整个 Git 工作区的目录，不放入 Unity 工程或仓库 |

单个交付音频默认预算为 **10,000,000 字节（10 MB）**。提交前统计新增音频总字节数、全部变更音频总字节数及逐文件大小。超出预算时检查编码、声道和长度，不应为压缩体积擅自裁剪或改变节拍。

`tools/audio-manifest.json` 登记现有 6 首音乐的资源路径、目标 OGG 路径、原 GUID、11 份关联谱面及 5 个根目录源文件。新增音乐、环境音或音效应扩展清单及对应检查规则；目前的 `prepare` 命令仅处理这 6 首已有音乐。

## 仓库外准备

Python 3.11 标准库即可运行清单和提交检查。转换另需支持 `libvorbis` 的 FFmpeg；通过 `--ffmpeg` 指定已有可执行文件，不依赖全局安装。

```powershell
python -X utf8 -B tools/audio_pipeline.py inventory
python -X utf8 -B tools/audio_pipeline.py prepare --ffmpeg 'FFmpeg可执行文件的绝对路径' --work-dir 'G:\workstation\2026Autumn_game_audio_work\新的批次目录'
```

`--work-dir` 必须在整个仓库之外，也不能是仓库的父目录。每次选择尚不存在的新批次目录；工具拒绝复用已有目录，避免覆盖旧批次或沿其中的链接写回仓库。

工具会：

1. 在写入前检查 6 首音乐的 GUID、谱面单调性、长按区间和尾部判定余量。
2. 将原始 WAV、原 `.meta`、谱面及其 `.meta` 复制到 `originals/`，校验 SHA-256。
3. 使用 FFmpeg 批量编码 OGG Vorbis，默认质量 `5`；不裁剪、不改变音量、不重采样、不改变声道。
4. 将待导入 OGG、原 `.meta` 和谱面放入 `ready/`。该目录在仓库外，不会被 Unity 导入。
5. 解码验证样本帧数，检查单文件预算，并输出包含体积和校验值的 `report.json`。

格式转换是对已有材料的编码优化。它不会生成新音乐，也不更新节奏谱面。时长相同不能独立证明节拍对齐，仍须在 Unity 中验证起音、最后一拍、短局和教学。

## Unity 导入与 GUID 保护

Unity MCP 无法连接时，不执行正式导入，也不手工改写场景 YAML 或 `.meta`。

连接恢复后，对每首音乐通过 Unity `AssetDatabase` 移动/替换既有资源，保留原 GUID 和不含扩展名的 `Resources` 路径，再导入对应 OGG。不得同时把相同 GUID 的 WAV 和 OGG 放入 `Assets`。

导入前检查交付包的源文件、谱面和 `.meta` 校验值仍与当前项目一致；若并行工作已经改变这些文件，重新准备交付包。

导入后通过 Unity MCP 验证：

- 原 GUID 仍解析到正确的 OGG，加载路径不变，没有丢失或重复引用。
- 导入后的时长、声道、采样率正确，选择合适的加载方式；小游戏音乐避免未经验证改成 Streaming。
- 完整局、短局、教学暂停/继续、校准、最后一拍和结算正常。
- 场景切换、反复开关工位、新游戏、读档和失败回滚没有残留循环或重复发声。
- 依照 `Game/AGENTS.md` 执行相关检查；本对话按用户明确要求跳过完整回归测试，专项验证和人工试听分别记录，不能把未运行的检查写成通过。

根目录 5 个历史 WAV 副本只有在仓库外归档核验完成后才纳入独立的素材清理提交。本工具不删除任何项目源文件。

## 提交前检查

显式暂存本批次文件后运行：

```powershell
python -X utf8 -B tools/audio_pipeline.py check-staged
git diff --cached --stat
git diff --cached --check
```

`check-staged` 检查 Git 暂存区中的内容，避免把未暂存文件的体积误报为本次提交体积。音乐转换按删除旧文件、加入新文件统计，即使 Git 显示为重命名也会报告新 OGG 的总字节数。

检查会拒绝超预算音频、仓库内新增的原始录音、缺失 `.meta`、登记音乐 GUID 变化、同时保留 WAV/OGG、音乐缺少替代资源、缺失谱面依赖等情况。

每个素材提交的 Git 快照必须同时拥有音频、对应 `.meta`、谱面和配置。**没有变化的 `.meta` 和谱面本来就在提交快照中，不为了制造差异修改它们。** 新增或真正变化的依赖应与素材同批提交。

工具不自动安装 Git Hook、不执行 `git add` 或 `git commit`。提交范围由当前任务显式指定；不夹带其他工作的变更。

## 已接入的角色与世界交互音效

“拾取物品”和两段“砍竹子”音效的触发位置、转换参数、资源路径及验证入口见 [角色与世界交互音效](world-interaction-audio.md)。三份成品及其 Unity 生成的 `.meta` 与 `tools/audio-manifest.json` 配套保留；原始素材与处理记录保存在仓库外。

## 竹林鸟鸣环境音

- 来源：`E:\courses\大三上\game\音乐包\环境音效\bird.m4a`。
- 成品：`Game/Assets/Resources/Audio/Audio/Ambience/BambooForestBirds.ogg`，48 kHz、立体声，约 20.12 秒，302,871 字节。
- FFmpeg 将素材降低 6 dB，首尾各加入 0.25 秒渐变以柔化循环衔接；运行时最大音量为 0.6，合计约为原始幅度的 30%。
- `BambooHarvest.Awake` 初始化一个共享的 `BambooForestAmbience`。范围沿用 `BambooForestLandscape.Outline` 的不规则竹林边界；进入时 2 秒淡入，离开时 2 秒淡出。音源跨场景完成淡出后销毁，不销毁共享 AudioClip。
- 菜单 `宣纸帘 → 音频 → 配置竹林鸟鸣` 仅应用 Streaming、Vorbis 和预加载导入设置，不打开场景或运行测试。
- 原始文件、处理成品及参数记录保存在仓库外 `G:\workstation\2026Autumn_game_audio_work\20261226-bamboo-birds-v1`；Unity 只接收成品及其自动生成的 `.meta`。
- 按本对话约定暂不执行试听、场景运行验证或回归测试，后续等用户明确要求再执行。

## 通用界面点击音效

- 来源：`E:\courses\大三上\game\音乐包\UI 与系统\按钮点击.wav`。
- 成品：`Game/Assets/Resources/Audio/Audio/UI/UIClick.wav`，44.1 kHz、单声道、16-bit PCM WAV，约 0.173 秒，15,344 字节。素材原声较轻，经 FFmpeg 增益约 14.91 dB、目标峰值 -6 dBFS，并对末尾加入 5 ms 淡出；播放音量为 0.9。
- `UIClickAudio` 在游戏启动时建立一个跨场景共享音源，运行时自动给活动的 Unity Button 绑定 `UIButtonClickSound`。鼠标、触摸和键盘提交沿用 Button.onClick 的原有判定；动态创建的按钮也会自动接入。扫描复用 Selectable 缓冲数组，不每帧创建音源或音频素材。
- 使用单个音源播放点击声，同一帧去重；暂停菜单仍可发声，界面关闭或切换场景不会提前销毁音源。`VillageActivityView` 重新设置按钮回调时同步重新绑定音效。
- 工位结算“完成 / 再处理一根”、剐青提示继续、艾琳教学点评继续等手动处理的界面操作调用 `UIClickAudio.PlayClick()`。
- `UIClickAudioSetup` 在导入该音效及打开工程时自动应用 PCM、DecompressOnLoad 和预加载设置；也可使用菜单 `宣纸帘 → 音频 → 配置通用界面点击音效`。原始文件和处理记录保存在仓库外 `G:\workstation\2026Autumn_game_audio_work\20261226-ui-click-v1`。
- 音频及新脚本的 `.meta` 已由 Unity 生成并随素材保留；当前音频导入设置为 PCM、DecompressOnLoad 和预加载。
- 本次按用户要求跳过试听、运行验证和测试；提交与推送仅在用户明确要求时执行。

## 主场景夜间 BGM

- 来源：用户提供的 `背景音乐/夜间_Claude_Debussy,_Images_-_05_Et_la_lune_descend_sur_le_temple_qui_fut_(Marcelle_Meyer,_1957).flac`。仅使用该本地录音，不下载其他版本。
- 成品：`Game/Assets/Resources/Audio/Audio/BGM/VillageNight.ogg`。截取 `[0, 147)` 秒，保留原录音的 44.1 kHz、立体声，以 FFmpeg `libvorbis -q:a 5` 转换；文件为 1,907,005 字节，约 1.91 MB，无需节奏谱面。
- 文件首部 2 秒淡入、末部 3 秒淡出，循环回到开头时保留柔和的音量衔接。未进行响度归一化或更改音高。
- `VillageNightMusic` 提供昼夜时段及夜间音量配置，由 `SceneBgmController` 使用共享音源播放。只有正式 `WorldScene`、游戏内时间处于 `19:05–次日 06:00`、每日尚未结算且不处于开场时选择夜间音乐。村庄白天音乐在 `18:00–19:00` 平滑减弱至静音，`19:00–19:05` 留白，夜间音乐在 `19:05–19:20` 平滑增强至设定音量。场景加载时保持旧曲，切换完成后交叉淡化；回到白天或每日结算时淡出，不改游戏时间或存档格式。
- 默认夜间播放音量为 **0.35**。昼夜时段包络使用游戏时钟和 `SmoothStep`，暂停游戏时钟会冻结包络，倍速会相应加快进度；默认每游戏分钟对应 2 现实秒，故上述渐弱、留白、渐强分别约为 **120 秒、10 秒、30 秒**。原 **2 秒淡入、3 秒淡出**仅用于实时场景过渡，使用未缩放时间，与时段渐变分别控制。再次进入夜间主场景时从片头开始；短暂离开后在淡出完成前回来则恢复当前播放。
- 调整时段：修改 `Game/Assets/Scripts/GameFlow/VillageNightMusic.cs` 的 `dayFadeOutStartHour`（18）、`dayFadeOutEndHour`（19）、`nightStartHour`（19 + 5/60）、`nightFadeInEndHour`（19 + 20/60）及 `nightEndHour`（6）。夜间音量仍由 `volume` 调整，实时场景过渡由 `fadeInSeconds`、`fadeOutSeconds` 调整。共享配置引用同一个导入 AudioClip，使用 Streaming 与后台加载，不在每帧创建素材或音源；工坊之间的场景切换时长以 `SceneBgmSettings` 为准。
- `VillageNightMusicSetup` 在导入及打开工程时应用 Streaming、Vorbis、保留采样率、后台加载和关闭预加载；菜单入口为 `宣纸帘 → 音频 → 配置主场景夜间音乐`。无需改写场景或 Prefab。
- 无损原件、转换成品及处理参数保存在仓库外 `G:\workstation\2026Autumn_game_audio_work\20261227-village-night-v1`。本曲单独登记于 `tools/audio-manifest.json` 的 `background_music`，不参与原有六首小游戏音乐的批量转换。
- 已通过 Unity MCP 执行 `宣纸帘 → 音频 → 配置主场景夜间音乐`，应用正式导入设置。音频及两个新脚本的 `.meta` 已由 Unity 生成；音频 GUID `dc64e7f1b0c48fb4d89800ac01ac5c9f` 已登记至清单，后续替换时应保留该 GUID 和对应 `.meta`。
- 本次按用户要求跳过试听、运行验证和测试，未提交或推送 Git。

## 工坊 BGM 与场景音乐混音

`Workshop_V1.wav` 的实际后期参数、WAV 母版位置、Unity OGG、混音结构及本次验证结果见 [工坊 BGM 后期与接入记录](workshop-audio.md)。原始录音与中间文件仍在仓库外；本曲无需节奏谱面。

场景 BGM 由 `SceneBgmController` 统一管理，工坊与村庄白天各保留原曲及 Ambient 变体，加上夜间曲共使用五个固定音源。夜间的时段与音量配置仍保留在 `VillageNightMusic`；常规进入工坊使用 1.5 秒交叉淡化，村庄 Ambient 转入工坊 Ambient 时改为旧曲完全淡出、留白 2 个现实秒、再正常淡入；返回村庄白天使用 2 秒。编帘、上漆原乐曲保留谱面时钟，在工坊中仅静音其乐曲混音分组，曲间留白也持续静音该分组，不影响操作音效。

调节工坊初始音量和场景切换时长：在 Unity 中选择 `Assets/Resources/Audio/Audio/BGM/SceneBgmSettings.asset`，修改 `Workshop Volume`（代码默认 0.20，以 Inspector 当前设置为准）及 `Crossfade Seconds`（默认 1.5）。统一 BGM 音量接口为 `SceneBgmController.SetMusicVolume`，使用 `SceneBgm.mixer` 的 `BGMVolume` 参数。工坊离开后恢复对应的村庄白天或夜间音乐。

本次工坊任务按新的明确要求执行音频分析、三次循环检查和 Unity 验证；此前“暂时跳过验证”的记录对应之前的任务。

## 村庄白天 BGM

`Village_Day_V2.1.wav` 的实测响度、后半段平衡、四小节循环、无损母版及双循环试听位置见 [村庄白天 BGM 后期与接入记录](village-day-audio.md)。当前 `BGM_Village_Day.wav` 已将旧成品 27.5–42.5 秒的不协和段缩至两个小节，时长 98.75 秒，48 kHz、PCM24、28.44 MB；这是用户明确要求的单路径无损源例外，Unity 内使用 Streaming/Vorbis 0.85，其余交付继续遵循默认格式和体积预算。

白天音量与淡入时长在共享 `SceneBgmSettings.asset` 的 `Village Day Volume`（初始0.18）、`Village Day Fade Seconds`（2）调节，当前以用户 Inspector 设置为准；配置菜单为 `宣纸帘 → 音频 → 配置村庄白天音乐`。原始 WAV、MuseScore 工程、分析、中间音频及197.5秒双循环试听均保留在仓库外。

白天默认选曲时段为游戏时间 `06:00–19:00`，其中 `18:00–19:00` 按游戏时钟长减弱；`19:00–19:05` 不播放村庄昼夜 BGM。夜间随后在 `19:05–19:20` 按游戏时钟渐强。此时段包络与原场景交叉淡化相乘，不改写玩家音量、Mixer 参数或工坊音乐；进入、离开工坊仍保留原过渡逻辑。时段配置见上述 `VillageNightMusic` 字段。

## 村庄与工坊 Ambient 变体

两首用户提供 MIDI 的本地渲染、分轨 EQ、轻混响、实测响度、音源许可及复现路径见 [Ambient MIDI 制作与接入记录](ambient-midi-audio.md)。成品为 48 kHz、24-bit、立体声 WAV，保留原 MIDI 的音高、速度、节奏、配器节目号与力度；原 MIDI 和既有白天、工坊 BGM 均保留。

村庄平时优先 Ambient；工坊依据当前资金选曲：主角 `Funds < XiaoPiFunds || Funds < XiaoBaiFunds` 时播放原工坊曲，主角不低于两名竞争者（包括打平）时播放工坊 Ambient。原“每日接任务后首次进入工坊”的选曲规则停止使用，存档中的 `WorkshopOriginalMusicDay` 仅为兼容旧数据保留。白天触发主线或支线仍播放原白天曲一次，原曲播放中重复事件不重新开始。

从村庄 Ambient 进入工坊且目标也是 Ambient 时，先将旧曲淡出至完全静音，再留白 **2 个现实秒**，之后按现有时长淡入工坊 Ambient；等待中离开工坊、资金转为落后或切换会话时取消等待。四首白天、工坊音乐仍使用 `loop=false`，自然结束后随机保留 **8–20 个现实秒**的环境声：村庄随后进入 Ambient，工坊按当时资金状态选择原曲或 Ambient。曲终留白内的白天任务事件仍排队等候。夜间保持 `loop=true` 及现有时段渐变。

工坊跨日另有离场等待保护：24:00 的 `SettleDay` 会结算并增加竞争者资金，但结算等待与仍在同一工坊的跨日都不算再次入场。`workshopDeparturePending` 锁住新起曲：正在播放的曲目继续，不因该次结算的资金变化切曲；音源已停或处于曲终留白时不启动下一曲，并取消尚未完成的入场 2 秒静音等待。真正离开工坊、切换会话或控制器 `OnDisable` 后清锁，次日实际返回工坊才重新按当时资金选曲。保护期间仍保留 `sequenceArea = Workshop`，避免提前解除 `RhythmMusic` 静音；旧每日标记 API 仅为存档兼容，不参与选曲。本轮不改结算、日历或场景流程，不重新渲染音频；新规则的测试结果单独记录，历史通过数不代表本轮验证。

`SceneBgmSettings.asset` 的 `Village Day Ambient Gain`（默认 0.887）、`Workshop Ambient Gain`（默认 0.845）分别乘现有场景音量，以协调新旧曲响度；`Silence Min Seconds`、`Silence Max Seconds` 设置曲间现实秒数，限制在 8–20 秒。`Workshop Ambient Entry Silence Seconds`（代码字段 `workshopAmbientEntrySilenceSeconds`，默认 2）设置村庄 Ambient 转工坊 Ambient 的额外静音时间，从旧曲完全淡出后开始计时。接入保留玩家总音量和 Inspector 未保存的场景音量，本次规则更新不保存或覆盖 `SceneBgmSettings.asset`。

两首最终 WAV 合计 **75,890,194 字节**，逐文件为 **41,364,398** 与 **34,525,796 字节**。按本轮明确指定的无损 PCM 输出，仅这两个路径在清单登记 **48,000,000 字节**预算及原因；既有白天 WAV 的 36,000,000 字节预算、其他音频的默认 10,000,000 字节预算均保留。Unity 使用 Streaming、Vorbis 0.85、保留立体声/采样率、后台加载、关闭预加载，避免先有损编码再解码为 WAV。未引入 Git LFS。
