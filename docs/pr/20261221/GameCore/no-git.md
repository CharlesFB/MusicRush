# 楼房果冻压缩与左右摆头循环

## Problem

- 用户要求在现有无尽地铁跑酷场景的楼房上实现果冻状压缩并变胖、压缩态向左/右摆头弹起回正的动画；音乐事件暂不接，固定 0.5 秒触发一个状态，循环为压缩 → 左摆 → 压缩 → 右摆 → 压缩……
- 左侧楼房从“压缩 → 右摆”开始循环，使同一时刻左右两侧的摆头方向关于街道中心对称。
- 仓库根与 `Christmas/` 工程均无 `.git`，路径安全分支标记沿用 `no-git`。开工时 `docs/pr/20261221` 不存在，`docs/pr` 仅有 2026-12-18 的旧记录。

## Attempts

- 只读检查现有 `EndlessSubwaySimulation`、`EndlessSubwayCurvedUnlit.shader`、场景构建器与 PlayMode probe。楼房由共享的 Unlit 弧面材质和逐 renderer 的 `_BaseColor` 属性块渲染，无阴影/法线数据；由于对象池复用，animation 状态必须考虑重置与相位。
- 设计：CPU 只存压缩量和摆头角两个弹簧通道，GPU 在楼根本地空间做压缩 + 按高度加权的摆头；公开动作方法与 0.5 秒本地时钟解耦，后续可替换成音乐事件调用。
- 实现：新增 `JellyBuildingView`（两个欠阻尼弹簧、`Squash`/`BounceLeft`/`BounceRight`/`ResetToRest`/`Advance`）；用 `MaterialPropertyBlock` 传 `_JellyShape`、`_JellyLean` 和 renderer→楼根/楼根→renderer 矩阵。Shader 在现有相机空间弧面之前按楼根本地空间做压缩、变胖和 hinge 以上按 smoothstep 加权的局部 Z 旋转。
- 摆放顺序：把 Body 与竖向 `Inner wall band` 换成 12 段高的单位 Cube 网格，避免原基础 Cube 只有上下两圈顶点时摆头退化成直线剪切。
- 时钟：`EndlessSubwaySimulation` 维护 0.5 秒时钟，`t=0` 首触发压缩，之后每个 0.5 秒在压缩与摆头之间交替；左侧楼房的摆头方向与右侧镜像。所有 64 个楼房槽位都推进弹簧（不在激活时重置相位），这样对象池换入新楼房时也不会脱离节拍。`ResetRun()` 和 `Advance(dt)` 都接入同一时钟。
- 首次 PlayMode probe 通过后，把三张预览截图改成相同距离/布局：仿真停在压缩峰值，直接调用每栋楼房的公开动作再推进弹簧，避免滚动导致对比画面位置不同。把重复的逐楼房 PASS 日志合并为一条总体断言。
- 构建 `BuildFromBatch` 的 stderr 出现两次 `attempt to write a readonly database`（Unity 许可数据库提示），退出码 0 且日志含完成的构建记录，未影响编译/场景生成。

## Scoped Code Pointers

- 规格：`specs/endless-subway-jelly-swing/spec.md`
- 运行时：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`
- 新增形态控制器：`Christmas/Assets/GameCore/Scripts/EndlessSubway/JellyBuildingView.cs`（含生成的 `.meta`）
- Shader：`Christmas/Assets/GameCore/Shaders/EndlessSubwayCurvedUnlit.shader`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 场景生成入口：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`
- 重新生成的场景：`Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity`（新增 `jellyStepInterval: 0.5`）
- 截图证据：`docs/assets/jelly-compressed.png`、`docs/assets/jelly-swing-left.png`、`docs/assets/jelly-swing-right.png`、`docs/assets/endless-subway-jelly-phases.png`、`docs/assets/endless-subway-jelly-preview.png`
- 验证日志：`Christmas/Logs/EndlessSubwayBuild.log`、`Christmas/Logs/EndlessSubwayPlayModeProbe.log`、`Christmas/Logs/EndlessSubwayPlayModeProbe.txt`

## 验证结果

- 2026-12-21 Unity 6000.0.68f1 `BuildFromBatch`：退出码 0；日志包含 `[EndlessSubway] Batch scene build completed.`，无 C# / Shader 错误。
- 2026-12-21 `EndlessSubwayPlayModeProbe.RunFromBatch`：退出码 0；真实 EnterPlaymode 后报告 `result=PASS`，67 行 PASS。关键数值：`t=0.25 s` 压缩量 1.118、竖向比例 0.754、水平比例 1.313；`t=0.6 s` 右侧摆角 `+0.210 rad`、左侧为等值反向；`t=1.6 s` 方向反转；`t=2.0 s` 第 5 次触发回到压缩。检查还覆盖 64 个槽位相位一致、`MaterialPropertyBlock` 数值与 `_BaseColor` 保留、三个公开动作独立调用以及高度分段 mesh。
- 已查看三阶段合图 `docs/assets/endless-subway-jelly-phases.png`：压缩帧楼体同时变矮变胖，左右摆头帧两轮方向互换并保持镜像；悬挑的屋面、窗带和天线跟随形变且没有破面。
- 三阶段预览图在停到压缩峰值后通过公开动作推进弹簧生成，用于同机位对比；每 0.5 秒的计时循环由 PlayMode `Advance` 数值检查覆盖。

## Open Items

- 未接音乐事件委托；当前时钟仅作为占位触发源。公开动作接口已独立测试。
- 未做独立 Player、真机运行或性能测量；只验证了 Editor 真实 PlayMode。
- 未改碰撞、轨道逻辑与已有弧面透视；形变仍是纯渲染效果。

---

# 手机屏幕左右雨刷转场 UI

## Problem

- 用户要为当前场景增加一个面向手机屏幕的转场 UI，并允许通过方法触发：两块初始在屏幕外的矩形分别从右向左、从左向右摆入再摆回，同时向内旋转后再回正，整体类似柔软雨刷；示例矩形用不同颜色区分，峰值要遮挡屏幕 90% 以上。
- 后续可能把示例矩形替换成 sprite；不要求接入音乐或实际切场景。
- 现有场景只有 OnGUI HUD、没有 Canvas/UGUI 场景对象；运行时程序集也尚未引用 `UnityEngine.UI`。本轮仍无 `.git`，handoff 沿用同一路径追加。

## Attempts

- 几何选型：两块 Image 在峰值时宽 0.75×视口、高 1.5×视口，中心在屏幕中心左右各 0.32×视口宽，左板转 −12°（顶部向中心）、右板 +12°，反转 180° 即镜像；在 16:9、20:9、4:3、9:16、9:20 上采样峰值覆盖率均超过 90%。把峰值中心从 0.18W 再往外移，使峰值时两种颜色的可见面积更均衡、16:9 也更接近全遮蔽。入场与退场使用五阶 smoothstep，时长 0.45s / 0.12s 保持 / 0.63s（合计 1.2s，未缩放时间）。
- 新增 `JellyWiperTransition`：`PlayTransition()` 触发，`Advance(dt)` 可步进；`Covered` / `Completed` 事件；播放中再次触发返回 false；`Awake` 隐藏两块 Image，重复播放会在完成复位后重新开始。`Image.sprite` 当前为空，后续直接换图即可。
- `EndlessSubwaySceneBuilder` 新增 `Jelly Wiper Transition` Canvas（ScreenSpaceOverlay、sortingOrder 32000、CanvasScaler 1920×1080 Match 0.5）与 `Wiper Left` / `Wiper Right` Image（`SubwayDemoStyle.WiperLeft` 粉红 / `WiperRight` 青绿，`raycastTarget=false`，场景里未激活），并写入 `EndlessSubwaySimulation.wiperTransition`。
- `EndlessSubwaySimulation` 在转场期间跳过 OnGUI HUD、屏蔽 W/S/空格/R；`T` 键用于手动调用 `PlayTransition()`，底部提示增加 `T wipe`。顺手给 Runtime / Editor asmdef 增加 `UnityEngine.UI` 引用。
- 截图最初按 ScreenSpaceOverlay 运行在批量模式下无法被 `RenderPipeline.StandardRequest` 捕获相机内容；截图辅助流程临时切到 ScreenSpaceCamera 并让 `camera.aspect = 16:9`、`Canvas.ForceUpdateCanvases()`，再调用 `PlayTransition()` 并在 0.55×入场、峰值保持、退场中点抓帧；最后恢复 Overlay 和原宽高比。原本的 0.5s 楼房果冻检查与截图保持通过。
- 把 wiper 状态、覆盖采样、事件次数和输入抑制标记加入 probe；`MeasureActualWiperCoverage` 用实际 RectTransform 采样当前视口（样本 120 列），确保不是只测公式。PlayMode 批处理下视口为 1663×1247，实际峰值为 99.8%。

## Scoped Code Pointers

- 规格：`specs/endless-subway-wiper-transition/spec.md`
- 转场控制器：`Christmas/Assets/GameCore/Scripts/EndlessSubway/JellyWiperTransition.cs`（含 `.meta`）
- 场景接线：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`、`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`、`Christmas/Assets/GameCore/Scripts/EndlessSubway/SubwayDemoStyle.cs`
- 程序集：`Christmas/Assets/GameCore/Scripts/EndlessSubway/Christmas.GameCore.EndlessSubway.Runtime.asmdef`、`Christmas/Assets/GameCore/Editor/Christmas.GameCore.EndlessSubway.Editor.asmdef`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`、`Christmas/Logs/EndlessSubwayPlayModeProbe.txt`、`Christmas/Logs/EndlessSubwayBuild.log`
- 场景：`Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity`
- 截图：`docs/assets/wiper-enter.png`、`docs/assets/wiper-covered.png`、`docs/assets/wiper-exit.png`、`docs/assets/endless-subway-wiper-phases.png`

## Open Items

- 未做真实场景切换、异步加载、音乐事件接线；只有转场视觉与 `Covered` / `Completed` 回调。
- 未用自动按键模拟验证 `T` 触发及转场期间输入屏蔽；只验证了 HUD 抑制属性、方法触发、事件与重入。相机离屏截图不含 IMGUI，OnGUI 的隐藏是代码条件保证。
- 未做独立 Player、真机或性能测量。

## 验证结果

- 2026-12-21 Unity 6000.0.68f1 `BuildFromBatch`：退出码 0；`[EndlessSubway] Batch scene build completed.`；场景已保存 Wiper Canvas、两个 Image、`wiperTransition` 引用和新字段。
- 2026-12-21 `EndlessSubwayPlayModeProbe.RunFromBatch`：退出码 0；`result=PASS`、113 行 PASS（含原有 0.5s 楼房果冻循环）。Wiper 新检查覆盖：全不透明异色 Image、CanvasScaler 配置、五组纵横比峰值覆盖（100.0% / 100.0% / 99.8% / 95.8% / 93.5%）、当前 1663×1247 视口的实际 RectTransform 覆盖率 99.8%、左右 ±12° 内转与镜像、6.00° 入场中点、7.41° 退场中点、起终点 0% 覆盖、`Covered` 先于 `Completed` 且各一次、重入拒绝、完成后复位并可重播。
- 已查看 `docs/assets/endless-subway-wiper-phases.png`：入场帧两块板分别自左右进入并朝中心倾斜，峰值帧粉红/青绿两色各占一半左右且 16:9 采样全遮蔽，退场帧方向与旋转回收；`wiper-covered.png` 看不出背景残留。三张图同场景同相机，仅 UI 姿态不同。

---

# 竖屏适配

## Problem

- 用户要求把当前游戏按照手机竖屏调整。现有 PlayerSettings 为横屏（`defaultScreenOrientation: 4`）与 1024×768 默认窗口；相机 FOV 58° 的横向取景较窄，OnGUI HUD 只按屏幕高度缩放，在 1080×1920 下 528 逻辑宽的顶部面板会超过屏宽。
- 转场 CanvasScaler 仍是横屏参考 1920×1080，需要改为竖屏参考；原有无尽地铁逻辑、果冻楼房循环和转场动作不应变化。

## Attempts

- 用当前 1280×720 预览做 9:16 中心裁切，确认在竖屏下轨道/建筑构图仍成立，但横向视野偏窄、HUD 以高度换算会溢出；据此把垂直 FOV 从 58° 调到 72°，观察目标 Y 从 1.0 下移到 0.42 保持消失点垂直位置，同时保留相机位置与全部世界逻辑。
- `EndlessSubwaySceneBuilder.BuildScene` 开头通过 `SerializedObject(ProjectSettings.asset)` 设置 `defaultScreenOrientation: 1`、默认窗口 1080×1920、只允许正向竖屏自动旋转；`CreateCamera` 写 FOV 72° 与新观察目标；`CanvasScaler.referenceResolution` 改为 1080×1920，编辑期预览尺寸同步。移动平台 `Awake` 增设 `Screen.orientation = ScreenOrientation.Portrait`。
- OnGUI HUD 的 `uiScale` 从仅按高度改为 `min(Screen.width / 576, Screen.height / 720)`，范围 0.5～2；1080×1920 算出 1.875（旧值 clamp 到 2 会让顶部面板超出 1080）。其余 HUD/世界布局不动。
- 竖屏抓帧时发现原转场几何（面板宽 75%、内转 12°）在 9:16 峰值的中下方会留下可见 V 形缝（采样 95.8%）。改宽比到 80% 与内转角到 6° 后 9:16 峰值 99.9%、9:20 99.5%，16:9/20:9/4:3 为 100%，两种颜色仍可区分；转入/转出时间不变。
- Probe 的 `CaptureOffscreenFrame` 增加宽高参数；新增 `SUBWAY_PORTRAIT_PREVIEW_PATH`、`SUBWAY_PORTRAIT_WIPER_PREVIEW_DIR` 抓帧入口；增加默认方向、窗口、自动旋转、FOV 四条竖屏检查，并把 CanvasScaler 断言改为 1080×1920。重新生成了横屏与竖屏两组 wiper 截图和 720×1280 主预览。

## Scoped Code Pointers

- 规格：`specs/endless-subway-portrait/spec.md`
- 场景构建/相机/PlayerSettings：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`
- 运行时朝向/HUD 缩放：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`
- 转场参考分辨率/回退：`Christmas/Assets/GameCore/Scripts/EndlessSubway/JellyWiperTransition.cs`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 项目设置/场景：`Christmas/ProjectSettings/ProjectSettings.asset`、`Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity`
- 竖屏截图：`docs/assets/endless-subway-portrait-preview.png`、`docs/assets/portrait-wiper-enter.png`、`portrait-wiper-covered.png`、`portrait-wiper-exit.png`、`docs/assets/endless-subway-portrait-wiper-phases.png`
- 重抓的横屏回归图：`docs/assets/wiper-enter.png`、`wiper-covered.png`、`wiper-exit.png`、`endless-subway-wiper-phases.png`

## Open Items

- 未在真实 Android/iOS 设备验证系统旋转、刘海/打孔安全区或软键盘；只验证 Editor 项目设置与相机 FOV。
- HUD 适配为缩放公式核算（1080 屏宽下 `uiScale=1.875`，信息面板右缘 1035px < 1080），未对 IMGUI 做像素级截图；相机离屏图不含 OnGUI HUD。
- 编辑器批量 GameView 仍是 1663×1247 (4:3)，不是真机比例；9:16 效果通过 720×1280 的相机/转场离屏截图验证。

## 验证结果

- 2026-12-21 Unity 6000.0.68f1 `BuildFromBatch`：退出码 0，`[EndlessSubway] Batch scene build completed.`；`ProjectSettings.asset` 已写 `defaultScreenOrientation: 1`、`defaultScreenWidth: 1080`、`defaultScreenHeight: 1920`、`allowedAutorotateToPortrait: 1`、其余自动旋转为 0；场景 `field of view: 72`、CanvasScaler `ReferenceResolution 1080×1920`。
- 2026-12-21 `EndlessSubwayPlayModeProbe.RunFromBatch`：退出码 0，`result=PASS`，118 行 PASS。新增 4 条竖屏设置/FOV 断言通过；原 0.5s 果冻循环、转场事件/重入/覆盖仍通过。转场覆盖改为 16:9 100%、20:9 100%、4:3 100%、9:16 99.9%、9:20 99.5%，当前 1663×1247 视口的实际 RectTransform 峰值覆盖 100%，中点 3.00°、回程中点 3.71°。
- 已查看 `endless-subway-portrait-preview.png`：720×1280 下三条轨道从底部汇聚到中央消失点，两侧楼房、路灯、天空保留，视野比 FOV 58° 时更完整。已查看 `endless-subway-portrait-wiper-phases.png`：9:16 入场为粉红左板右移、青绿右板左移并同时内转；峰值几乎没有中缝；退场镜像回收。横屏 `endless-subway-wiper-phases.png` 也已用最终几何重新抓帧。

---

# 仓库初始化与首次本地提交

## Problem

- 用户在 2026-12-21 建立 Git 仓库并要求本地提交；此时 `master` 尚无任何提交，`origin` 指向 `https://github.com/CharlesFB/MusicRush.git`，本次不推送。
- 根 `.gitignore` 的 Unity 生成目录规则以仓库根锚定（`/Library/` 等），但 Unity 工程位于 `Christmas/`，导致 `Christmas/Library` 的约 3.8 万个文件、`Logs`、`Temp`、`UserSettings` 不会被忽略。
- 用户明确补充提交 message 头为 INIT/ADD/MOD/FIX/DOC 五种，其中 INIT 用于仓库首次提交，其余四种沿用既有约束。

## Attempts

- 盘点 `git status --short --untracked-files=all`：38676 项未跟踪；对生成目录运行 `git check-ignore` 后确认是嵌套路径规则未命中，而不是文件损坏。
- 在 `.gitignore` 增加 `/Christmas/{Library,Temp,obj,Build,Builds,Logs,UserSettings,MemoryCaptures}/` 的锚定忽略；再次检查未跟踪总计 215 项、4.7MB，已无 Unity 生成目录。`Christmas/.agents` 与 `Christmas/.claude` 下的 Unity CLI skill 文档（各 21 个文件，内容重复）保留为普通未过滤文件，随仓库首次提交。
- 在 `AGENTS.md` 的提交规则补充 INIT 为首次提交标记。按用户要求使用 `INIT : ...` 建立根提交；不添加远端推送。

## Scoped Code Pointers

- 仓库规则与忽略规则：`AGENTS.md`、`.gitignore`
- 首次提交范围：当前工作树（Unity 工程 `Christmas/`、`specs/`、`docs/pr/`、`docs/assets/`、`.agents/`、`.specify/`、根 README）

## Open Items

- 仅本地提交，未 push、未新建分支或 tag。
- 首次提交包含此前全部验收入口、截图和 PR 记录；`Christmas/.agents`、`Christmas/.claude` 的重复 Unity CLI skill 副本也随提交，如不需要可在后续单独清理。
