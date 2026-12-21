# 无尽地铁轨道与弧面透视测试场景

## Problem

- 用户需要先解释 Subway Surfers 式无限轨道、轨道附近随机装饰、以及游玩视角中“凸向玩家的弧面透视”如何实现，再在 `Assets/GameCore/Scenes` 下落一个可播放的简单模拟场景。
- 当前仓库根目录与 `Christmas/` Unity 工程均无 `.git`，分支名使用路径安全的 `no-git`；开工时 `docs/pr/` 仅有 `.gitkeep`，无既有 handoff 可复用。`specs/` 同样只有 `.gitkeep`。任务前 `Assets/GameCore` 下只有空目录和 `Launch.unity`，没有业务 C# 或 shader。
- 采用“直线 CPU 逻辑 + 固定长度环形 chunk 窗口 + 仅渲染阶段的相机空间弧面弯折”，不引入真实的弯道几何数据。

## Attempts

- 只读检查 Unity `6000.0.68f1`、URP 17.0.4、Input System 1.18.0 与 Test Framework 1.6.0；关闭了启动后占用该工程的空闲 Unity 编辑器进程，以便使用批处理做构建和 PlayMode 验证。
- 首次批处理编译发现 `CreateBox` 返回 `GameObject` 而部分字段声明为 `Transform`；统一取 `.transform` 后编译通过。
- Unity Test Framework 的 PlayMode 测试在本工作区无法运行：编辑器无权限写全局 GI Cache，引擎持续输出 `Failed to create GICache directory...`，Test Framework 把该无关 Error 判为失败，甚至在测试体运行前即失败；`LogAssert.ignoreFailingMessages` 无法覆盖测试启动前的日志。改为 `EndlessSubwayPlayModeProbe`：真实进入 PlayMode、执行同样的断言、写报告并以 0/1 退出。
- 自定义 probe 初版在 Domain Reload 后丢失静态状态并曾超时；用 `[InitializeOnLoad]` 静态构造 + `SessionState` 持久化阶段状态并自动重新挂 `EditorApplication.update` 后解决。
- 批处理模式没有呈现 Game View backbuffer，`ScreenCapture.CaptureScreenshot` 无法产出文件；改为 `RenderPipeline.StandardRequest` 把相机渲染到 1280×720 `RenderTexture` 并 `EncodeToPNG`，最终 probe 退出码 0、33 项检查通过。

## Scoped Code Pointers

- 规格与实现说明：`specs/endless-subway-arc-view/spec.md`
- 运行时：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`、`DeterministicRandom.cs`、`SubwayDemoStyle.cs`
- Shader：`Christmas/Assets/GameCore/Shaders/EndlessSubwayCurvedUnlit.shader`、`EndlessSubwayDuskSky.shader`
- 场景构建器：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`
- PlayMode 验证器：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 生成场景：`Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity`（并追加到 `ProjectSettings/EditorBuildSettings.asset`）
- 生成材质：`Christmas/Assets/GameCore/Art/EndlessSubway/CurvedUnlit.mat`、`DuskSky.mat`
- 渲染证据：`docs/assets/endless-subway-arc-comparison.png`（flat / convex A/B）、`endless-subway-arc-preview.png`、`endless-subway-flat-preview.png`
- 验证日志：`Christmas/Logs/EndlessSubwayBuild.log`、`EndlessSubwayPlayModeProbe.log`、`EndlessSubwayPlayModeProbe.txt`

## 验证结果

- 场景构建（2026-12-18）：`Unity -batchMode -projectPath Christmas -executeMethod Christmas.GameCore.EndlessSubway.EditorTools.EndlessSubwaySceneBuilder.BuildFromBatch -quit`，退出码 0，13 s；无 C# 编译错误或 shader error。
- 真实 PlayMode probe：`Unity -batchMode -projectPath Christmas -executeMethod Christmas.GameCore.EndlessSubway.EditorTools.EndlessSubwayPlayModeProbe.RunFromBatch`，退出码 0，21 s；33 项 PASS，包括：
  - 16 个 chunk 根节点在超过 2.35 圈后数量不变、Z 起点保持在窗口边界内、累计里程继续增长；
  - `ResetRun + Advance(53.4)` 两次得到完全相同的装饰布局，跨一整圈后布局变化；
  - 394 个活跃建筑/广告牌 renderer 的 X 边界全部在轨道走廊外；
  - shader 全局 `_SubwayArcParams` 与 Inspector 弧度参数一致；
  - `ActiveDecorationCount` / `ActiveGantryCount` 与实际活跃对象数在多次回收后一致（分别为 92 / 4 与预览状态 90 / 4）；
  - 1280×720 A/B 截图成功写出。
- 人工查看 `docs/assets/endless-subway-arc-comparison.png`：flat 图中轨道汇聚到平直消失点；curved 图中远端轨道中心线形成弧顶、外侧车道下沉、建筑边线随相机空间弯折，符合“凸向玩家的弧面透视”的视觉目标。

## Open Items / Gaps

- 未做独立 Player 构建、真机运行或性能测量（本次验收是 Editor + 真实 PlayMode + 相机离屏渲染）。
- probe 的 `RenderTexture` 截图只包含世界相机画面，不包含 `OnGUI` HUD；HUD 字段与布局在代码中，但未做像素级截图验证。
- 原计划保留的 NUnit PlayMode 测试 assembly 已移除（它在受限工作区会因 GI Cache 无关 Error 在测试体前失败），由上述 probe 替代；未修改全局 Unity 偏好或绕过文件系统限制。
- Unity Test Framework 在正常权限环境中是否可直接运行未验证；本仓库不自动提交。
