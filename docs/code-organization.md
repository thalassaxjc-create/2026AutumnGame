# 代码与场景工具现状

本文记录当前代码的归属和整理约束。它是重构的起点；目录结构及工具行为以代码和已保存场景为准。

## 运行时代码

| 位置 | 当前主要内容 |
| --- | --- |
| `Game/Assets/Scripts/GameFlow` | 订单、库存、剧情、集市互动、流程视图及部分存档快照。`WorkshopOrder` 的多个 `partial` 文件仍组成同一个类。 |
| `Game/Assets/Scripts/Interaction` | 采竹、竹工进度、工位和门的交互。 |
| `Game/Assets/Scripts/Minigames` | 编帘、刷漆和纹样等小游戏的控制、视图和工位。其他工序目前也分布在 `GameFlow` 和 `UI`。 |
| `Game/Assets/Scripts/UI` | HUD、交互提示和多个工序界面。`SharedGameUI` 和 `HudArtwork` 提供共享布局与图片；`InteractionPromptUI` 持有共享中文字体缓存，使用规则见 `Game/AGENTS.md`。 |
| `Game/Assets/Scripts/Save` | 存档读写、会话切换和存档界面。`GameSessionBootstrap` 协调新游戏、读档与失败回滚。 |
| `Game/Assets/ComputerUI/Scripts`、`Game/Assets/MainMenu/Scripts` | 工坊电脑与主菜单脚本，均与上述代码协作。 |

正常从主菜单进入游戏时，会话入口使用 `GameSessionBootstrap`；直接播放 WorldScene 时，`WorkshopStoryBootstrap` 负责初始化并由 `WorkshopOrderGuide` 接入场景。编辑器试玩有自己的状态和入口。调整启动流程时需要分别验证这些路径。

## 编辑器场景工具

这些工具是手动执行的编辑器菜单，不是进入 Play 时必须执行的步骤。部分工具会保存场景或资源，应先阅读实现和目标路径。

| 菜单或工具 | 当前作用及注意事项 |
| --- | --- |
| `历史白盒（已停用）/初始化第一阶段场景` | `WhiteboxSceneSetup` 原本会写入正式的 WorldScene 和 WorkshopScene，重置世界玩家、移除工坊玩家，并更改场景与构建设置。现已禁止执行。 |
| `生成第二阶段大地图白盒`、`生成第三阶段工坊白盒`、`生成家里室内白盒` | 旧白盒生成器会重建对应正式场景中的对象和玩家配置；不能将其当作当前场景的常规修复工具。 |
| `配置第四阶段场景切换` | 原本修改并保存多个正式场景中的转场对象；现已停用。 |
| `应用村镇场景改造`、`应用院子正屋` | 早期美术工具依赖已被河湾布局替换的 `村镇美术` 根节点；前者会写入三个正式场景。菜单和直接调用均已停用。 |
| `配置集市与三条支线` | 在河湾布局中检查并复用现有集市角色；旧布局使用白盒生成逻辑。还会检查或配置工坊水桶，并可能保存资源。 |
| `河湾场景` 下的工具 | 包含检查、导出以及更新场景资源的操作，具体副作用以相应菜单实现为准。 |
| `运行完整项目测试` | 在已打开的 Unity 编辑器中运行项目测试；资源限制和日志要求见 `Game/AGENTS.md`。 |

上述白盒生成、早期场景切换和美术配置及其旧版检查菜单已归入停用的历史白盒菜单。生成和配置方法的直接调用也会在修改场景前拒绝执行；如果将来需要恢复，应先改为使用独立演示场景并验证其资源写入范围。

## 测试与程序集

多数通用编辑器测试集中在 `Assets/Scripts/Editor/Tests`，仍与编辑器工具使用预定义编辑器程序集。`BambooHarvestTests`、`BambooWorkbenchTests` 和 `BambooFinishingTests` 保留在项目协作约定指定的位置；河湾测试与部分工具共用文件，也暂时保留原位。其他测试分布在 `Assets/Hud2/Editor`、`Assets/MainMenu/Editor`、`Assets/ComputerUI/Editor` 及 `Assets/Tests/Editor`。最后一处有单独的 `Game.Editor.Tests.asmdef`，其中 `InteractionPromptUITests` 因程序集引用限制通过反射访问运行时代码。

运行时脚本目前主要使用 Unity 的预定义程序集。存档界面和 HUD 使用共享界面组件，存档与游戏流程仍有依赖；引入新的程序集定义前，先理顺依赖、确认测试可发现，并比较完整测试清单。不能只靠移动目录解决依赖问题。

## 整理时的约束

- 先保护正式场景和已有用户修改；不要运行白盒重建菜单来验证重构。
- 移动 Unity 资源时保留对应 `.meta` 和 GUID，并检查场景、Prefab 与资源引用。
- 保持存档格式、场景进入点、编辑器试玩和共享字体生命周期；行为变化需要独立说明和验证。
- 按功能逐步整理，分别验证和提交；具体资源限制、测试范围和场景保存方式以 `Game/AGENTS.md` 为准。
