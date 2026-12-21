# 手机屏幕左右雨刷转场 UI

## 目标与边界

为当前 `EndlessSubwayTest` 场景增加一层立即位于画面之上的转场 UI：两块初始在屏幕外的彩色矩形（`Image`，后续可以替换 `sprite`）从左右向内摆入、同时向内旋转，达到覆盖屏幕的峰值后再原路摆回并转正。整体使用柔和缓动，效果接近两条雨刷。

- 使用 UGUI `Canvas`（Screen Space Overlay）+ `CanvasScaler`（1080×1920，Match Width Or Height 0.5），几何比例跟随当前 Canvas rect，不写死物理像素，适配手机横竖屏和不同宽高比。
- 左侧矩形最初在屏幕左侧之外；进入时中心向右移、顶部向屏幕中心倾斜；右侧镜像。两者同时运动，到达覆盖峰值后同时退出并回到原旋转角 0。
- 示例面板为两块不同颜色的不透明矩形；`Image.sprite` 保留为空，之后可直接换图，布局和动画接口不变。
- 通过公开方法 `PlayTransition()` 触发，不依赖音乐/输入系统；另外暴露 `Covered` / `Completed` 事件和 `IsPlaying`。
- 不实际执行切场景或加载资源；只在播放期间暂时隐藏现有 OnGUI HUD，并屏蔽模拟的键盘控制（`T` 是本场景的手动触发键），以免 HUD 画到 UGUI 上方或转场中被操作。

## 可观察验收

- 静止时两块面板不可见（复位后位置仍在屏幕外且不激活）；`PlayTransition()` 后立即可见，持续时间约 1.2 秒，使用未缩放时间，暂停状态下也能播完。
- 右侧面板中心从 `+(屏幕半宽 + 面板半宽 + 边距)` 向屏幕中心移动到指定峰值偏移；左面板等值反向。右侧局部 Z 角 0 → 正值（逆时针，顶部向左/向内），左侧 0 → 负值（顶部向右/向内），到峰值后再回到 0。
- 峰值姿态下两矩形共同覆盖视口 ≥90%。目标几何：面板宽 80% 视口宽、高 150% 视口高，峰值中心在屏幕中心左右各 32% 视口宽，向内旋转 6°；用 16:9、20:9、4:3、9:16、9:20 手机比例采样验证。
- 任一时刻不留下一个停止在半路的姿态；完成后 `IsPlaying=false`、`Completed` 恰好触发一次且面板重新隐藏。进入峰值时 `Covered` 恰好触发一次；播放中再次调用 `PlayTransition()` 返回 `false` 且不重启动画；完成后再调用可再次播放。
- 尺寸/横竖屏变化后几何重新计算；两块面板的轴心、锚点都在 Canvas 中心，旋转只改变可视姿态，不改 Canvas 的比例规则。
- 转场期间 OnGUI HUD 被跳过；结束后恢复。`T` 触发后随即阻止空格、R、W/S 等输入；`PlayTransition()` 仍可从代码直接调用。

## 真实文件 / owner

- 新增转场控制器：`Christmas/Assets/GameCore/Scripts/EndlessSubway/JellyWiperTransition.cs`
- Canvas/Image 构建与场景接线：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`
- HUD 隐藏、T 触发和输入屏蔽：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 运行时程序集需引用 `UnityEngine.UI`；Editor 程序集同样需要。

## 实现清单

1. 新增 `JellyWiperTransition`：两个 `Image` 引用，可调的面板比例、峰值偏移比例、内转角、入场/保持/退场时长；使用五阶平滑缓动。坐标以 Canvas root 的 `rect` 为基准。
2. `Awake/Start` 复位并隐藏面板；`PlayTransition()` 设置 `_elapsed=0`、`IsPlaying=true`、激活两份 `Image`；`Advance(dt)` 用于推进（`Update` 用未缩放的 `Time.unscaledDeltaTime`）。
3. 在 `EndlessSubwaySceneBuilder` 中创建 `Transition Canvas`（Canvas + CanvasScaler）、左右两个 `Image` 面板（不同颜色、`raycastTarget=false`、`Image.Type.Simple`），并序列化引用和参数到 `JellyWiperTransition` 与 `EndlessSubwaySimulation`。
4. 模拟的 `OnGUI` 在 `IsPlaying` 时直接返回；`ReadInput` 中先处理 `T` 触发，再在转场期间返回。底部提示加 `T wipe`。
5. 给 Runtime / Editor asmdef 加 `UnityEngine.UI` 引用，重建场景、编译并扩大 PlayMode probe：验证初态/峰值数值、覆盖比例、镜像方向、事件顺序、重入策略、完成复位、HUD 和输入屏蔽以及可重复播放。

## 验证与缺口

- 已运行（2026-12-21，Unity 6000.0.68f1）：
  - `EndlessSubwaySceneBuilder.BuildFromBatch`：退出码 0，日志含 `[EndlessSubway] Batch scene build completed.`；场景保存了 `Jelly Wiper Transition`（Canvas + CanvasScaler + `JellyWiperTransition`，两个 Image 子节点未激活）、`wiperTransition` 引用、`jellyStepInterval: 0.5`。
  - `EndlessSubwayPlayModeProbe.RunFromBatch`：退出码 0，`result=PASS`、118 行 PASS（含后续的竖屏适配检查）。新增覆盖：两个 Image 不同不透明颜色；Canvas 为 ScreenSpaceOverlay + 1080×1920 Scale With Screen Size；五组手机比例的峰值覆盖率为 16:9 100%、20:9 100%、4:3 100%、9:16 99.9%、9:20 99.5%；当前 1663×1247 视口峰值为 100%；右侧摆角 0→+6°、左侧 0→−6°；中点 3.00°、回程中点 3.71°；起点/终点覆盖 0.0%；`Covered` 在峰值恰好一次、`Completed` 在隐藏后恰好一次；播放中重入返回 false；完成后可再次播放；转场期间 HUD 抑制标记为真、结束后恢复。
  - 离屏截图已保存（已按竖屏场景重抓）：横屏回归 `docs/assets/wiper-enter.png`、`wiper-covered.png`、`wiper-exit.png` 与合图 `endless-subway-wiper-phases.png`；竖屏 `docs/assets/portrait-wiper-enter.png`、`portrait-wiper-covered.png`、`portrait-wiper-exit.png` 与合图 `endless-subway-portrait-wiper-phases.png`。批量模式为了能通过相机离屏捕获 UGUI，截图期间临时将 Canvas 切到 `ScreenSpaceCamera` 并指向主相机，截完恢复 Overlay；生产场景仍是 ScreenSpaceOverlay。
- 未直接模拟键盘事件：`T` 触发和转场期间对 W/S/空格/R 的过滤已写入 `ReadInput()`，但自动检查只验证了 HUD 抑制状态、控制器重入策略和公开方法；未做实际按键自动化。OnGUI 的物理像素遮盖也未截图（相机离屏图不含 IMGUI）。
- 不接音乐、不做真实场景切换、不做真机/独立 Player 构建或性能测量。
