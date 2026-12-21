# 无尽地铁轨道与弧面透视测试场景

## 目标与边界

在 `Christmas/Assets/GameCore/Scenes/EndlessSubwayTest.unity` 提供一个打开即可播放的独立测试场景，用小型、可读的实现演示三件事：

1. 无限前进：轨道在逻辑上始终沿 `+Z` 直线延伸，只维护一段固定长度的环形窗口；窗口向前滑动时把最远端的 chunk 接到身后，累计里程使用 `double`，避免无限运行时靠不断创建对象或持续增大世界坐标。
2. 轨道两侧的随机装饰：装饰不改变轨道或碰撞逻辑，按“绝对 chunk 序号 + 固定种子”确定性生成，并随 chunk 回收复用对象。
3. 凸向玩家的弧面透视：CPU 侧轨道数据保持直线，仅在所有世界材质的顶点着色器里把相机空间位置向弧面弯折，形成近处向玩家隆起、远处沿弧线收束的视觉效果。

不包含：角色控制、碰撞、障碍物、真实列车调度、上架发行包体优化。这些都可以在相同的“直线逻辑坐标 + 渲染弯折”边界上继续扩展。

## 可观察验收

- 进入 Play 后相机静止朝前，轨道、枕木、钢轨和路灯持续向相机流来；HUD 显示累计距离、当前速度、环形 chunk 数量、回收次数和弧面参数。
- 运行超过一整圈（`chunkCount * chunkLength` 米）后，chunk 根节点数量保持不变；根节点起点始终落在 `[-2L, (N-2)L]`，轨道几何覆盖 `[-2L, (N-1)L]`，累计里程继续增长。
- 每个环形槽位被回收时会按新的绝对 chunk 序号重算装饰布局；同一序号在同一 seed 下布局一致，且地面装饰的放置范围不侵入轨道安全走廊。
- 弧面不是通过改轨道逻辑实现：改变场景中 `aheadBendAt100m` / `sideBendAt10m` 只影响 `_SubwayArcParams` 和画面，不影响里程、回收或装饰位置。
- 有真实 PlayMode 的自动检查、同帧同相机的 flat/curved 渲染对比图作为验证证据。

## 实现方式

### 1. 无限运动：直线世界 + 固定长度环形窗口

相机和世界根保持不动，`totalDistance` 用 `double` 累加 `speed * dt`。对环形窗口里的每个槽位：

```text
firstIndex = floor(totalDistance / L) - 1
absIndex   = firstIndex + i              // i = 0..N-1，可以小于 0
slot       = positiveMod(absIndex, N)
z          = absIndex * L - totalDistance
```

每次只改 chunk 根的局部 `Z`。跨过一个 chunk 边界时，原先在身后（`absIndex` 最小）的槽位换成新的最大绝对序号 `firstIndex + N - 1`，被放回最远处。场景取 `L = 12 m`、`N = 16`，环长 192 m（另有一个身后缓冲 chunk）；视野中的雾在 132 m 之前完全吃掉远端，所以瞬移不可见。未改逻辑坐标、没有持续增长的 `transform.position`，也不需要每帧创建/销毁对象；长时间运行的精度来自 `double` 里程，`z` 始终是窗口内的小数。

### 2. 轨道附近随机装饰：绝对序号驱动 + 对象池复用

每个 chunk 在两条人行道外侧预留 2 个 `Z` 区段。每个区段用
`MakeRandom(seed, absIndex, side, plot)` 得到独立的 `SplitMix64` 序列，先掷出“建筑 74% / 广告牌 19% / 留空 7%”，再用后续随机数决定宽度、高度、退距、`Z` 位置、颜色、灯杆是否出现/灯罩颜色等。随机数流绑定的是**绝对序号**，不是一个会被重置的全局 `UnityEngine.Random`：同一个 `absIndex` 在重置后重放会得到同一布局，而 chunk 被回收换到新序号后会重新生成另一套布局。建筑/广告牌/灯杆对象在初始化时创建，回收时只切换 active、位置、缩放和颜色。

### 3. 凸向玩家的弧面透视：只在顶点着色器里弯折相机空间

所有世界物体使用 `EndlessSubway/CurvedUnlit`，逻辑坐标仍是直线。顶点着色器在 `TransformWorldToView` 之后、投影矩阵之前做：

```hlsl
float depth   = max(0, -positionVS.z);
float lateral = positionVS.x;
positionVS.y -= _SubwayArcParams.x * depth * depth
              + _SubwayArcParams.y * lateral * lateral;
```

CPU 只写两个参数：`kA = aheadBendAt100m / 10000`、`kS = sideBendAt10m / 100`。`kA` 使中心线先朝地平线抬升，再在远处被压成向下的弧；`y` 的极值在离相机约 50 m 处形成轨道远端的弧顶，因此屏幕上的轨道终点呈圆弧轮廓而不是直线消失点。`kS` 让外侧车道比中央车道落得低，整片轨面像从中心向玩家鼓起的地球表面。侧向弯折要在顶点足够密时才能看到，所以人行道按宽向拆成 8 条，轨道天然分成 3 条 lane。

该步骤不修改 CPU 坐标、不参与碰撞，也不改变 `absIndex` 推导。场景因此可以随意调 `aheadBendAt100m` / `sideBendAt10m`；`docs/assets/endless-subway-arc-comparison.png` 就是在同一场景、同一相机、同一 chunk 状态下把着色器参数临时置零得到的 A/B 证据。代价是 3D 体积需要足够分段（本 demo 中人行道已按宽向拆成 8 条、单栋建筑宽 3–4 m，近距离仍可能看到轻微折线）；真实产品若使用带阴影/法线的材质，需要同步调整世界空间法线或改用全屏后处理畸变。

## Owner 与真实文件

- 运行时 owner：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`（新模块，无既有 manager/事件可复用）。
- 着色器 owner：`Christmas/Assets/GameCore/Shaders/EndlessSubwayCurvedUnlit.shader`、`EndlessSubwayDuskSky.shader`。
- 场景与资源构建器：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`，输出 `Assets/GameCore/Scenes/EndlessSubwayTest.unity`、`Assets/GameCore/Art/EndlessSubway/*.mat`。
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`（真实 EnterPlaymode → 检查 → URP `StandardRequest` 截图 → 退出）。
- 期望图：`docs/assets/endless-subway-arc-preview.png`、`docs/assets/endless-subway-flat-preview.png`、`docs/assets/endless-subway-arc-comparison.png`。

## 实施清单

1. 运行时按 `chunkCount` 一次性创建轨道与装饰对象池；每帧只更新 chunk 根的 `Z` 位置。
2. 绝对序号由 `floor(totalDistance / chunkLength)` 推导，`slot = positiveMod(absIndex, chunkCount)`；序号变化时重新应用该槽位的随机装饰。
3. 每个对称侧、每个 z 区段在建筑 / 广告牌 / 留空之间用局部确定性 PRNG 选择；灯杆独立概率出现，位置与颜色变化。所有装饰基础置于轨道两侧的人行地面上。
4. 自定义 URP unlit 着色器在 `TransformWorldToView` 之后、投影之前执行 `y -= kForward * depth² + kSide * x²`。雾与天空地平线使用同一色系，在所有 chunk 回收位置之前完全淡出。
5. 编辑器构建器创建场景、相机、天空材质和 base material，并写入 Build Settings；不手工拼 YAML。
6. `EndlessSubwayPlayModeProbe.RunFromBatch` 通过 `EditorApplication.EnterPlaymode` 进入真实 PlayMode，加载真实场景，检查回收数量、窗口边界、距离增长、确定性、轨道走廊、shader 全局参数，再用 `RenderPipeline.StandardRequest` 渲染 1280×720 对比图。

## 验证与缺口

- 已运行（2026-12-18）：
  - `Unity -batchMode -projectPath Christmas -executeMethod Christmas.GameCore.EndlessSubway.EditorTools.EndlessSubwaySceneBuilder.BuildFromBatch -quit`：退出码 0，13 s；无 C# 编译错误，生成场景与 2 个材质。
  - `Unity -batchMode -projectPath Christmas -executeMethod Christmas.GameCore.EndlessSubway.EditorTools.EndlessSubwayPlayModeProbe.RunFromBatch`：退出码 0，21 s，真实 PlayMode 中 33 项检查全部 PASS（报告 `Christmas/Logs/EndlessSubwayPlayModeProbe.txt`）。
  - 同一 probe 渲染：1280×720 `endless-subway-arc-preview.png` 与 flat 对照图，已人工查看确认弧顶/侧向鼓面可见。
- 未运行/限制：Unity Test Framework 的 PlayMode Test 在本工作区因编辑器无法写全局 GI Cache、Test Framework 将其记为 Error 而全部在测试体之前失败，因此改为上述标准 URP 渲染的 PlayMode probe；probe 的离屏图不含 IMGUI HUD，没有做独立 Player 构建或设备验证。
