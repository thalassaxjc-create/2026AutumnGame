# 彩色版画渲染（URP 17.3）

## 参考拆解

- P1 的 Diffuse → Shader to RGB → ColorRamp 从光照中提取明暗遮罩，再混合环境色与日光色。Unity 使用主光方向、实时投影和分段函数实现相近目的；Blender 的 Shader to RGB 和玻璃节点不能直接导入 Unity。
- P2 把贴图颜色/通道送进不同色阶，再混合为人为设计的色板；Alpha 独立控制叶片轮廓。这属于逐材质美术处理，不是一个全屏滤镜。
- P3 的观感还来自高饱和原色、暖米白亮部、蓝紫和粉紫暗部、真实投影、叶片剪影、墙面旧纹理和密集道具。Shader 只能处理已有表面，不能自动生成这些模型或笔触贴图。

当前实现保留贴图 UV、颜色和透明裁剪，在显示色域中量化颜色，然后回到线性空间进行分段光照。亮面与暗面分别着色；附着于世界表面的宽色斑及经过距离衰减的细颗粒模拟套色不均。默认弱化细碎法线，不加入景深或屏幕噪点；物体轮廓由下述独立的邻近颜色描边功能处理。该程序化颗粒不是参考图里人工绘制笔触的完全复刻。

## 使用

菜单 `宣纸帘/渲染风格/1 启用版画风格（自动备份）`：转换 Assets 下独立的 URP/Lit 不透明及 Alpha Clip 材质，保留 GUID、贴图、颜色、材质属性和场景引用。再次执行可以处理新导入的独立 Lit 材质。不会修改模型、摄像机、场景布局、UI、粒子、透明水面或 FBX 内嵌材质；内嵌材质先通过模型导入器 Extract Materials。

在 `宣纸帘 → 渲染风格 → 2 编辑全局颜色与明暗` 打开当前风格的设置。版画使用 `PrintStyleSettings.asset`，柔和插画使用 `SoftIllustrationSettings.asset`。两份资产都在 `Assets/Resources/Rendering`。版画的 `Strength` 调到 1 可使用完整风格，调到 0 时常规模型使用 URP PBR，专用材质使用各自的基础光照。调整设置无需重新转换材质。切换风格前先退出 Play Mode。

菜单 `3 恢复原 Shader（保留当前贴图颜色）`：返回转换前的 Shader，保留转换后手动调整的贴图和颜色。完整初始材质副本保存在 Editor 专用的 `Assets/Editor/Rendering/PrintStyleMaterialBackup.asset`，不会进入游戏构建；不要删除它后再尝试恢复。

## 手动调整全场景光照

1. 在上面的全局颜色面板调整 `Light Tint`、`Shadow Tint`、`Saturation`。版画风格还可以调整环境补光、反射与近地染色。要让屋顶和树冠接收完整环境光，请保持「限制到近地范围」关闭。
2. 运行游戏进入村庄，选 `宣纸帘 → 昼夜与大气 → 定位试玩中的时间预览`。在 `Village Atmosphere` 勾选 `Preview`，拖动 `Preview Hour`，例如正午 12、黄昏 18、夜晚 21。该选项只覆盖画面使用的时间，取消勾选后恢复跟随游戏时间。
3. 保持游戏运行，选 `宣纸帘 → 昼夜与大气 → 编辑全局大气与光照`。在 `VillageAtmosphereSettings.asset` 中调「日光与天光染色」统一冷暖，用「主光强度」和「环境光强度」调亮面与暗部。「远雾与低雾强度」控制村庄的空气透视，「云影强度」控制移动云影。Unity 自带的 Fog 仍由 Lighting 面板管理。
4. 两套风格共用大气设置。颜色改回白色、各项强度改回 1 就能恢复原昼夜曲线。修改设置资产会保留到退出播放后，保存项目即可。昼夜系统会在游戏时间改变时重新设置场景主光和环境光。

### 给新增模型接入全局风格

- 普通模型使用独立的 URP Lit 或 Unlit 不透明材质，支持 Alpha Clip。FBX 内嵌材质先在导入器的 Materials 页执行 Extract Materials。退出 Play Mode 后执行一次「1 启用版画风格（自动备份）」。该操作扫描整个 Assets 目录，完成后保留当前选择的风格。
- 项目里的石板、地形、竹子、树冠、草叶、河岸、人物和摊位已经接入。保留树叶、摊位等物体的专用 Shader，才能保留风动、裁剪和顶点数据。蒸汽和火光沿用自身的透明或发光效果，接收调色与雾。UI 保持原色。
- 自定义几何体可参照 `HuiOrchard.shader`。在前向 Pass 通过 `#include_with_pragmas` 引入 `Assets/Shaders/SceneStyleVariants.hlsl`，引入 URP Lighting 后再包含 `Assets/Shaders/SceneStyle.hlsl`。先生成未受光底色，交给 `SceneStyleLight`，最后调用一次 `SceneStyleAir`。单独加 `SceneStyle=Global` 标签无法产生光照。普通版画与插画 Shader 已在 Forward Pass 处理大气。

## 调整顺序

选中使用 `Game/Print Style Lit` 的材质，在 Inspector 顶部调整 `贴图强度 / Texture Strength`：0 为 Base Color 纯底色，1 为完整 Base Map，0.25 为较淡纹理。只混合 RGB，不改变贴图 Alpha、裁剪、透明度、平铺或其他材质。多选材质可一起调节，支持撤销；新材质默认 1。道路 Road、石材 Stone、屋顶 Tile / TileLight / TileDark 本次预设为 0.25。保留全部原贴图引用，随时调回 1。

`Color Quantization` 仍是全局分色参数。贴图强度淡化原始纹理，分色本身可能仍强化某些明暗边界。

1. 先在既有摄像机下确定亮/暗色。提高 `shadowColorMix` 会强化蓝紫暗部，但也降低材料固有色辨识度。
2. 再调整 `lightThreshold` 和 `lightSoftness`。默认 0.42 / 0.045，不建议完全无过渡，否则远处边缘容易闪烁。
3. `colorSteps` / `colorQuantization` 控制贴图简化；纹理本来较平的模型可以降低量化。
4. `accentAmount` 控制粉紫套色，`grainAmount` 控制颗粒，远景会自动减弱颗粒。
5. `normalDetail` 控制写实法线保留比例。保留主要建筑凹凸，避免每片细叶都出现强烈明暗噪声。

色彩统一不能替代每类资产的配色。参考图的植物可能使用独立色阶，当前全局方案以保留原材料识别性为先。深色木材不会自动变成橙色，普通竹叶不会自动成为粉色叶片；这些可通过原材质 `_BaseColor` 和贴图另行调整。

## 工程与资源

### 邻近颜色物体描边

全局设置“物体轮廓描边（邻近颜色／棕色）”控制 `PrintOutline.shader`：强度默认 0.85、线宽 1.25 渲染像素、邻近颜色混合 0.85、背景色亮度系数 0.35。邻近颜色设为 0 切换固定棕色；1 完全使用压暗后的背景色。背景是天空时自动使用棕色。总风格强度或描边强度为 0 时不着色。

PC/Mobile Renderer 使用 URP 自带 Full Screen Pass（PrintAdaptiveOutline），在透明物体绘制前读取当前颜色和深度，沿可见的前景深度边界描线；不修改相机或模型，不描纹理内部图案。适用于当前相机所有写入深度的不透明/裁剪物体，包括使用其它 Shader 的新模型。透明玻璃、水面及后绘制的 UI 不参与轮廓检测；同深度接缝、法线折角不保证有线。透视斜坡用双向深度差抵消，避免平地被误画成条纹。仅采样画面中能看见的邻近背景，无法知道被遮住的真实环境色。

该功能请求 URP 管理的不透明场景颜色副本与深度纹理，并增加一次只在边缘着色的全屏叠加绘制；不使用自建颜色拷贝或回读 CPU。缓冲由 RenderGraph/URP 分配、复用和释放；不在 Update 中创建 Material、Texture 或 RenderTexture。强度为 0 仍保留渲染输入请求；如需完全停用其渲染开销，在 Renderer 中关闭 PrintAdaptiveOutline。已备份修改前的 Renderer 配置到 Logs/BambooHarvest/AdaptiveOutline。按用户要求不运行测试，只做当前编辑器编译与场景显示检查。

全局设置的“阴影边缘红紫柔和过渡”控制主光实时投影边缘及分段明暗交界。Shadow Edge Softness 越高越柔和，默认 0.85；宽度建议 3～6 像素，强度或宽度设为 0 可关闭。投影色带对阴影覆盖率做双层加权邻域采样，再以平滑曲线淡出；表面明暗交界用高斯形衰减。红紫色与当前阴影色、表面亮度和遮蔽混合，不再叠加平涂细线；不模糊贴图，也不改变物体轮廓描边。仅支持主光实时阴影，宽度受分辨率及阴影过滤影响。开启时每像素增加最多九次主光阴影查询（软阴影内部还包含 PCF 采样），不增加相机、材质实例、纹理或 RenderTexture；强度为 0 跳过这些查询。本次保留用户当前强度 0.14、宽度 3.8、已调好的阴影色和轮廓参数。

- 保留 URP Lit 属性，在本地 `PrintLitInput.hlsl` 的 UnityPerMaterial 中统一追加贴图强度；六个 pass 使用同一布局，兼容现有 `_BaseColor` / MaterialPropertyBlock 改色。ForwardOnly 路径用于保持前向和延迟渲染下的同一风格。
- 复用 URP 的 ShadowCaster、DepthOnly、Meta、MotionVectors，以及深度法线、雾、光照贴图、裁剪和附加灯光实现。Style 强度为 0 时仍走 ForwardOnly，不宣称与延迟路径逐像素相同。
- 不分配任何运行时材质副本、纹理或 RenderTexture；只有共享配置资产。脚本重载、关闭 Domain Reload、退出运行均解除事件订阅并重新初始化全局参数。
- 新产生的 URP/Lit 动态材质及其它自定义 Shader 不自动替换。透明材质不做批量转换，避免损坏水面和特效。当前没有独立 Terrain 着色器。
- 必须在带图形设备的 Unity 中验证 Shader。日志、完整 EditMode XML 和对比截图保存在 `Logs/BambooHarvest/`。

## 河湾村材质接入（2026-12-06）

“启用版画风格”现在也识别不透明 URP Unlit 和 Riverside Matte 材质。河湾村共用的 VillagePaint 启用 `_PrintVertexColor` / `_PRINT_VERTEX_COLOR`，将网格中的 sRGB 顶点配色转换后与底色相乘，保留不同屋顶、墙面、地面和植物的颜色；Forward 与 Meta 烘焙路径使用相同配色。普通材质默认关闭此选项，既有材质的外观数据不变。不增加运行时材质实例或纹理。

本次转换 VillagePaint、WorkshopPlaque 和四个自然竹林材质；保留透明 ForestSoil 的叠加行为。已通过现有编辑器菜单应用，并检查 Scene 视图显示和导入日志；未运行完整项目测试。全局设置文件与转换前逐字节一致，原有 69 个版画材质也未改动。转换前文件备份位于 `Logs/BambooHarvest/GlobalPrintStyle/20261206-164426/`，新增原材质同时纳入现有恢复菜单的备份资产。

## 屋檐遮蔽与干净阴影（2026-12-08）

- 背光墙面的屋檐暗带主要依靠环境遮蔽；仅加深主光投影不能替代这部分。PC SSAO 使用 Interleaved Gradient、全分辨率、High（12 次采样）、High 双边滤波，Radius 0.8、Intensity 2.5。此前将 Radius 缩到 0.28 会漏掉 rural house 较深的屋檐，请不要用缩小覆盖范围来代替去噪。
- Shader 保留线性 AO 响应，不再用幂函数放大采样误差；全局 Grain Amount 为 0。主光独立使用 4096 阴影贴图和 Medium 软阴影，避免恢复大片柔化。
- 调整时同时检查 rural house 屋檐／小雨棚的暗带，以及普通店铺平墙的噪点；SSAO 依赖屏幕内几何，不能替代离屏遮挡的烘焙 AO。调整 PC Renderer 的 AO 会影响使用它的其他材质，不是仅作用于该房子。
- 本轮复用编辑器检查实际 GPU 渲染，无 Shader 编译错误；未运行完整 EditMode 测试。截图存放在 `Logs/BambooHarvest/PrintStyle/Eaves/`。

## 环境补光与反射（2026-12-08）

版画全局参数新增 Environment Fill（默认 0.3）、Environment Reflection（默认 0.5）、两项颜色及 Reflection Softness（默认 0.55）。补光读取已有 SH／光照探针／lightmap 的 RGB；反射使用 URP 的天空盒或反射探针，并保留材质金属度、平滑度与禁用反射开关。柔和度是最小粗糙度，调到 0 完全遵循材质。两项强度都为 0 可恢复新增前的计算。

间接光受完整 AO 遮蔽，不额外生成纹理、材质或实时反射相机，也不实现实时全局光照／屏幕空间反射。当前检查场景无局部 Reflection Probe，反射来自天空环境；周边建筑的反射需要场景提供相应探针。菜单“8 检查环境补光与反射”可独立导出补光、反射及组合效果，并恢复原参数；记录在 `Logs/BambooHarvest/PrintStyle/Environment/`。本轮两条路径实际 GPU 渲染均有可见差异，无 Shader 编译错误，未运行完整 EditMode 测试。

## 近地范围与地面反色

`Limit Height` 默认关闭，版画环境补光和反射覆盖所有高度。开启后，补光和反射分别按 `Fill Height` 和 `Reflection Height` 随高度衰减。两种模式下，地面反色都在近地范围内衰减，主要影响侧面和底部。把 `Ground Tint Strength` 设为 0 即可单独关闭染色。

地面反色根据世界坐标和指定颜色计算。可通过 `Ground Height` 设置参考平面，单个全局平面无法同时贴合不同高度的坡地。菜单「8 检查环境补光与反射」可导出不限制范围、关闭地面染色的对照图。

## 来源

PrintStyleLit.shader 的属性和 pass/keyword 框架，以及 PrintForwardPass.hlsl 中对 URP 标准片元流程的适配，基于项目安装的 URP 17.3 源码。com.unity.render-pipelines.universal copyright © 2020 Unity Technologies ApS，适用 Unity Companion License：https://unity.com/legal/licenses/unity-companion-license 。原包代码留在 Packages/Library 中，不修改包缓存。

光照/阴影接口说明：https://docs.unity3d.com/cn/6000.0/Manual/urp/use-built-in-shader-methods-shadows.html

## 验证记录（2026-12-02）

- Unity 6000.3.27f1 / URP 17.3 / DX12，工作进程限制为 2，所有 Unity 任务串行执行。
- 已转换 68 个独立 Lit 材质，场景文件、镜头参数、模型和交互脚本均未修改。
- 工坊和村庄 GPU 对比截图已导出，无 Shader 编译错误；`print-style-render-final.log` 正常退出。截图按场景保存的跟随目标取景，不代表已完成艺术资产制作。
- 完整 EditMode 首轮：123 项，120 通过、3 失败（`print-style-full-results.xml`）。其中新增材质测试的颜色完全相等断言已修正为 1e-5 容差。
- 在退出 Play Mode 后的基线复验中，Shader pass 检查暴露了未初始化 SRP 的测试上下文问题；测试现先执行一次 16×16 GPU 请求初始化 URP，并释放临时资源。
- 最终渲染专项：6/6 通过（`print-style-focused-results.xml`），覆盖 Shader pass、材质往返切换、透明/UI 排除、备份完整性、10,000 次参数更新资源数量稳定、100 次重复初始化和关闭。
- 完整项目运行中的 InteractionPromptUITests：6/6 通过，包括 10,000 次 Show/Hide 后字体数量稳定。
- 两项未解决的现有测试失败，在临时恢复全部 68 个材质为原 URP/Lit 后也以相同断言失败：`HudLayoutFixTests.LongDialogueAndEightChoicesKeepFooterClear`（底部布局间距）、`PlayerVisualTests.ImportedCharacterMovesWithExistingKeyboardControls`（预期 Running，实际 Standing Idle）。基线证据：`print-style-baseline-and-focused-results.xml`。未修改这些测试或游戏逻辑来消除失败；保留用户原有角色控制器和 PlayerVisualTests 未提交修改。
- 最终已恢复全部版画材质。未再次重跑完整 123 项，不能把专项通过表述为全项目通过。所有 XML、日志和截图位于 `Logs/BambooHarvest/`。
