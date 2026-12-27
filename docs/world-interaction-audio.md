# 角色与世界交互音效

素材来源：`E:\courses\大三上\game\音乐包\角色与世界交互`。三个源文件保持原样，归档、转换结果和 FFmpeg 处理参数记录保存在仓库外 `G:\workstation\2026Autumn_game_audio_work\20261226-world-interaction-v1`。

| 原文件 | Unity 资产（相对 Game/Assets/Resources） | 触发方式 | 时长 | 字节数 |
| --- | --- | --- | --- | --- |
| 拾取物品.wav | Audio/Audio/SFX/World/ItemPickup.wav | 成功拾取青竹、成功取得斑竹、从晾晒架收取阴干帘，各播放一次 | 0.160 秒 | 14,190 |
| 砍竹子_1.m4a | Audio/Audio/SFX/Bamboo/BambooChop1.wav | 同一根青竹第 1、3、5、7 次有效砍击 | 0.293 秒 | 25,886 |
| 砍竹子_2.m4a | Audio/Audio/SFX/Bamboo/BambooChop2.wav | 同一根青竹第 2、4、6、8 次有效砍击；斑竹砍击 | 0.333 秒 | 29,434 |

本批新增音频共 **69,510 字节**，均小于 10 MB。格式统一为 44.1 kHz、单声道、16-bit PCM WAV。两段砍击分别去除开头 0.187396 秒、1.334125 秒的空白，保留约 10 ms 起音余量；拾取声保留前 0.160 秒，去除后方静音。加入 1 ms 首部、5 ms 尾部淡化，输出峰值约 -7.01 dBFS。源文件及成品 SHA-256、增益和裁剪参数见 `tools/audio-manifest.json` 与仓库外 `report.json`。

Unity 使用 PCM、DecompressOnLoad、预加载音频数据，关闭后台加载；通过菜单 `宣纸帘 → 音频 → 配置角色与世界交互音效` 可重新应用导入设置并检查 GUID、格式和体积。导入报告写入 `Game/Logs/BambooHarvest/world-interaction-audio-import.txt`。音效资产由 Unity 生成 `.meta`，重新配置时保留 GUID。

`WorldInteractionAudio` 缓存三份导入资产，每次新 Play Mode 会话重置缓存；引用导入资产的代码不销毁共享 AudioClip。青竹复用自身 AudioSource，连续砍击时停止上一刀、播放下一刀，避免声音无上限叠加；原有手动指定的砍击或断裂音效仍优先使用。缺少导入的砍击素材时保留原合成音效作为回退。

拾取声在物品成功入包后触发，远距离、重复拾取及失败操作不会发声。交易、读档恢复和背包数量刷新不触发拾取声。

青竹与斑竹的每次有效砍击，从“宫、商、角、徵、羽”五个音级随机选择音高。以素材原音高为宫音基准，半音偏移为 `0、2、4、7、9`，对应 AudioSource.pitch 约 `1.000、1.122、1.260、1.498、1.682`；相邻砍击避免重复同一音级。音效使用独立随机源，斑竹使用独立砍击音源；拾取、掩声和警报保持各自音高。

验证入口：完整项目 EditMode 测试 `宣纸帘 → 运行完整项目测试`。`BambooHarvestTests` 检查导入参数，并在真实空格输入的采竹流程中检查两次砍击切换及拾取素材；既有测试继续覆盖六根竹子、越界、长按、掉落、重复拾取和场景切换。测试结果保存在 `Game/Logs/BambooHarvest/`。

2026-12-26：本批音效已完成导入配置；完整 EditMode 回归在用户要求暂停验证后停止，不记为完整通过。本对话后续仅在用户明确要求时恢复验证。
