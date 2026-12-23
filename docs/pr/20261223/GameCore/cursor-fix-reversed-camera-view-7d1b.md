# 修正无尽地铁上下颠倒视角

## Problem

- 用户反馈当前游戏场景是 180 度反过来的视角，并确认实际看到的是画面上下颠倒：天空在下、轨道在上。
- 开工时 `docs/pr/20261223` 不存在；最近相关记录是 `docs/pr/20261221/GameCore/no-git.md` 的竖屏适配。场景相机、既有离屏预览和 URP Renderer 是本次定位对象。

## Attempts

- 只读核对 `EndlessSubwayTest` 的 `Subway Camera`：位置 `(0, 3.35, -6.2)`，旋转 `{x: 0.060207527, y: 0, z: 0, w: 0.9981859}`，由 `LookRotation(..., Vector3.up)` 生成，约 6.9° 俯视、无滚转。运行时模拟只沿 `-Z` 推 chunk，不改相机姿态。
- 查看 `docs/assets/endless-subway-portrait-preview.png`：天空在上、轨道从下方向消失点汇聚。720×1280 像素抽样中，顶部 1/8 平均亮度约 70.5，底部 1/8 约 45.9。既有 PlayMode probe 用 URP `StandardRequest` 写入 RenderTexture，没有覆盖 Game View 回写。
- 因此没有把相机绕视线滚转 180°。那样会把当前正向相机、离屏截图和弧面 shader 的相机空间 Y 一起翻过来。
- 当前质量档是 PC。`PC_RPAsset` 开启 HDR、深度图和 opaque 图，`PC_Renderer` / `Mobile_Renderer` 原先 `m_IntermediateTextureMode: 0`（Auto）。将两份 Renderer 改为 Always（`1`），强制 URP 走中间纹理并做最终 blit，避免 Game View / Player 把正向画面上下翻转。
- 根 `.gitignore` 的 NuGet 规则 `**/[Pp]ackages/*` 把 `Christmas/Packages` 一并忽略，克隆后工程缺少 `manifest.json`。在文件末尾重新纳入 Unity Packages，并按既有记录补回 URP 17.0.4、Input System 1.18.0、Test Framework 1.6.0、ugui 2.0.0 及 Unity 6 常用模块。
- Probe 增加相机 up / +Z 朝向、两份 Renderer 中间纹理，以及 180×320 竖屏帧“天空亮度高于轨道”的检查。竖屏 spec 同步记录正向呈现约定。

## Scoped Code Pointers

- Renderer：`Christmas/Assets/Settings/PC_Renderer.asset`、`Christmas/Assets/Settings/Mobile_Renderer.asset`
- 相机与场景：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`、`Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 规格：`specs/endless-subway-portrait/spec.md`
- 工程依赖：`.gitignore`、`Christmas/Packages/manifest.json`

## 验证结果

- 静态核对：两份 Renderer 现为 `m_IntermediateTextureMode: 1`；`git check-ignore` 显示 `Christmas/Packages/manifest.json` 已被 `!/Christmas/Packages/**` 重新纳入；`git diff --check` 通过。
- 既有竖屏预览仍是正向构图，本次没有改相机旋转或场景 YAML。
- 2026-12-23 尝试 `unity run /workspace/Christmas --editor-version 6000.0.68f1 --timeout 120 ... EndlessSubwaySceneBuilder.BuildFromBatch`：Editor 在导入前因无有效许可证退出。`unity license status` 为未激活、未登录。未完成 C# 编译、PlayMode probe 或 Game View 实机确认。

## Open Items

- 需要在已激活 Unity 许可证的环境重跑 `BuildFromBatch` 与 `EndlessSubwayPlayModeProbe.RunFromBatch`，并在 Game View / Player 确认天空在上、轨道在下。
- 本次补回的 `Packages/manifest.json` 依据仓库记录的包版本重建，首次打开后应由 Unity 生成 `packages-lock.json`。
- 若 Intermediate Texture Always 之后 Game View 仍上下颠倒，需要再查 Player/Game View 回写路径；在拿到正向 Game View 证据前，不改相机滚转。
