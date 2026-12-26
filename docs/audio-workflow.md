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
- 依照 `Game/AGENTS.md` 完成相关及完整 EditMode 回归，之后运行试听。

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
