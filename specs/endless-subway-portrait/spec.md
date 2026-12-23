# 无尽地铁竖屏适配

## 目标与边界

把当前 `EndlessSubwayTest` 场景的默认游戏窗口与手机朝向改为竖屏，并修正横屏假设下的相机构图和 HUD 缩放。目标设备按 9:16 竖屏为主，兼顾 20:9 等更长的手机屏。

- PlayerSettings：默认方向固定 `Portrait`，默认窗口 1080×1920；自动旋转只允许正向竖屏，不允许倒置竖屏与左右横屏。
- 移动平台运行时在 `Awake` 中请求 `Screen.orientation = ScreenOrientation.Portrait`（Editor 不受影响）。
- 相机仍在 `(0, 3.35, -6.2)`，垂直 FOV 从 58° 调到 72°，观察目标从 `(0, 1.0, 18)` 调到 `(0, 0.42, 18)`；逻辑、轨道、弧面透视、雾、楼群动画与转场时长/颜色/事件不改。
- 现有 OnGUI HUD 布局尺寸保持原设计，但缩放改为同时受屏宽与屏高约束：`min(Screen.width / 576, Screen.height / 720)`，范围 0.5～2，使 528 逻辑宽的信息面板在 1080 宽竖屏上不出界。
- 转场 CanvasScaler 的参考分辨率改为 1080×1920，仍使用比例布局和 16:9..9:20 采样覆盖；为消除竖屏峰值中缝，把面板宽比 75%→80%、内转角 12°→6°。
- 不做触控操作、安全区避让、独立横屏布局重排；不修改世界坐标与碰撞。

## 可观察验收

- `ProjectSettings.asset` 的 `defaultScreenOrientation` 为 Portrait，`defaultScreenWidth/Height` 为 1080/1920；`allowedAutorotateToPortrait=true`，其余三个方向为 false。
- 9:16 竖屏相机离屏渲染中，三条轨道从下方向消失点汇聚，左右建筑与天空仍可见，FOV 为 72°、相机位置不变。
- 可玩视角保持正向：天空在上、轨道在下。相机保持 `LookRotation(..., Vector3.up)`，不绕视线滚转；PC / Mobile 的 Universal Renderer 将 Intermediate Texture 设为 Always，避免 Game View / Player 把已正向的画面上下翻转。
- 1080×1920 下 HUD 的 uiScale 为 1.875，552 逻辑宽的信息面板右缘落在 1080 像素内；1080×1920 底部按键提示同样不出界；原横向编辑器视口仍能按高度缩小。
- 转场 `CanvasScaler` 为 1080×1920；在 9:16 下的峰值覆盖率 ≥90%（最终采样 99.9%，9:20 为 99.5%，16:9/20:9/4:3 为 100%）。
- 原有 0.5 秒楼房果冻循环、转场事件/重入/覆盖检查和布局确定性不变。

## 真实文件 / owner

- 相机与 PlayerSettings：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`
- 运行时朝向与 HUD 缩放：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`
- 转场参考分辨率与无界面回退：`Christmas/Assets/GameCore/Scripts/EndlessSubway/JellyWiperTransition.cs`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 生成场景：`Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity`；项目设置：`Christmas/ProjectSettings/ProjectSettings.asset`
- 呈现方向：`Christmas/Assets/Settings/PC_Renderer.asset`、`Christmas/Assets/Settings/Mobile_Renderer.asset`

## 实现清单

1. SceneBuilder 调用序列化 PlayerSettings，写默认方向/尺寸/自动旋转开关；重新生成场景，写入 72° FOV 与新观察目标、1080×1920 的 CanvasScaler 参考。
2. `EndlessSubwaySimulation.Awake` 在移动平台固定竖屏；`OnGUI` 的 uiScale 改为按宽度与高度的最小值计算。
3. `JellyWiperTransition` 的无 GameView 回退改为 1080×1920；按压测结果把面板宽比调到 80%、内转角调到 6°，让 9:16 峰值几乎全覆盖。
4. Probe 增加 PlayerSettings 竖屏断言、FOV 断言与转场参考分辨率更新；`CaptureOffscreenFrame` 支持任意宽高，并新增竖屏主预览与转场竖屏抓帧开关。
5. 做一次 CPU 对称几何/覆盖和 PlayMode 回归，更新截图与文档。

## 验证与缺口

- 已运行（2026-12-21，Unity 6000.0.68f1）：
  - `BuildFromBatch` 退出码 0，日志包含 `[EndlessSubway] Batch scene build completed.`；重建后 `ProjectSettings.asset` 的 `defaultScreenOrientation: 1`、`defaultScreenWidth: 1080`、`defaultScreenHeight: 1920`，仅 `allowedAutorotateToPortrait: 1`；场景相机 `field of view: 72`、CanvasScaler `ReferenceResolution 1080×1920`（Match 0.5）。
  - `EndlessSubwayPlayModeProbe.RunFromBatch` 退出码 0，`result=PASS`、118 行 PASS；新增四条竖屏配置断言（默认方向、窗口、自动旋转、FOV）全部通过，原有 0.5 秒果冻循环与转场事件/重入/覆盖检查仍通过。转场五组采样覆盖为 16:9 100%、20:9 100%、4:3 100%、9:16 99.9%、9:20 99.5%，当前 1663×1247 视口实际 RectTransform 峰值覆盖为 100%；中点 3.00°、回程中点 3.71°。
  - 竖屏离屏截图：`docs/assets/endless-subway-portrait-preview.png`（720×1280，FOV 72°，三条轨道与两侧建筑）；`docs/assets/portrait-wiper-enter.png`、`portrait-wiper-covered.png`、`portrait-wiper-exit.png`、合图 `endless-subway-portrait-wiper-phases.png`。`docs/assets/endless-subway-wiper-phases.png` 等横屏回归图也已用最终几何重抓（最终默认方向为竖屏）。
  - 按 `uiScale = min(1080/576, 1920/720) = 1.875` 核算，信息面板逻辑右缘 24+528=552，物理右缘 552×1.875=1035 像素，小于 1080；底部提示右缘 (24+440)×1.875=870，同样在屏内。这个 HUD 适配按公式核算，未做 IMGUI 像素级截图。
- 不验证真实 Android/iOS 设备、系统旋转动画、刘海/打孔安全区、软键盘；只验证 Editor 的项目设置与竖屏离屏渲染。当前批量 GameView 仍为 1663×1247 的 4:3 视口，不代表真机比例。
- 2026-12-23：用户确认实机/编辑器画面上下颠倒。场景相机四元数仍为正向俯视，仓库内既有离屏预览也是天空在上。本次把 PC / Mobile Renderer 的 `m_IntermediateTextureMode` 改为 Always，并在 probe 增加相机朝向、Renderer 中间纹理和竖屏帧天空在上的检查。本机 Unity 6000.0.68f1 无有效许可证，`unity run` 在导入前以许可失败退出，上述 PlayMode 检查尚未跑通。
