# 无尽地铁楼房果冻摆动循环

## 目标与边界

在当前 `EndlessSubwayTest` 场景已经生成的楼房上增加一套可编程的果冻形变：先压缩并变胖，再按高度摆头弹起回正。音乐事件暂不接入，先用固定 0.5 秒的本地时钟依次触发“压缩 → 左摆 → 压缩 → 右摆 → 压缩……”。

- 世界 `+X` 一侧称为右侧，`-X` 一侧称为左侧。右侧楼房首次摆头向左，左侧楼房首次摆头向右；之后两者各自交替方向。这样同一时刻左右楼房的摆头方向始终关于街道中心镜像。
- 每 0.5 秒只触发一个状态；`t = 0` 立即进入压缩，`t = 0.5` 右侧左摆 / 左侧右摆，`t = 1.0` 再压缩，`t = 1.5` 右侧右摆 / 左侧左摆，以此类推。
- 只有触发时进入 `JellyBuildingView` 的公开动作方法才改变姿态；时钟只负责调用这些方法，方便后续用音乐事件委托替换。
- 本次不接入音频或音乐事件，不改轨道、碰撞和弧面透视逻辑。

## 可观察验收

- 常态为原尺寸、顶点不变；压缩时楼体变矮、水平变胖；摆头时地平线以上部分按高度逐渐侧弯，底部不动，屋顶、窗带和天线跟随。
- 压缩来自欠阻尼弹簧，压缩后会略有回弹；摆头时从压缩态弹起、先向指定侧摆动，再衰减回常态。
- 同一触发时刻所有右侧楼房向同一侧摆、所有左侧楼房向镜像的另一侧摆；任意时刻左右两组角度绝对值一致、符号相反。
- `ResetRun()` 后`t = 0` 重新触发压缩并清零时钟；`Advance(dt)` 与正常 `Update` 使用同一时钟，在任意步长下状态由已触发次数决定，不丢触发。
- 楼房对象池复用、尺寸或随机布局改变后，形变参数和时钟仍正确；不产生额外的 chunk/renderer 对象。
- 以下三个公开动作在整个循环中保持可调用：`Squash()`、`BounceLeft()`、`BounceRight()`。

## 真实文件 / owner

- 运行时钟、楼房尺寸、渲染参数写入：`Christmas/Assets/GameCore/Scripts/EndlessSubway/EndlessSubwaySimulation.cs`
- 楼房弹簧、公开动作、每楼属性块：新增 `Christmas/Assets/GameCore/Scripts/EndlessSubway/JellyBuildingView.cs`
- 楼房形变顶点阶段：`Christmas/Assets/GameCore/Shaders/EndlessSubwayCurvedUnlit.shader`
- 验证：`Christmas/Assets/GameCore/Editor/EndlessSubwayPlayModeProbe.cs`
- 场景重新生成入口：`Christmas/Assets/GameCore/Editor/EndlessSubwaySceneBuilder.cs`

## 实现清单

1. 在现有弧面顶点弯折之前增加楼房本地空间的果冻形变：按 `sy = 1 - 0.22*c` 缩放高度、`sxz = 1 + 0.28*c` 缩放水平；超过 `hinge` 的高度按 smoothstep 权重绕局部 Z 轴旋转摆头角。
2. 楼房子 renderer 通过每楼 `MaterialPropertyBlock` 传入楼高、系数、角度、物体到楼根/楼根到物体的矩阵；保留已有 `_BaseColor`。非楼房 renderer 的楼高为 0，顶点阶段直接跳过。
3. 新增 `JellyBuildingView`：两个欠阻尼弹簧通道（压缩量、摆头角），公开 `Squash()`、`BounceLeft()`、`BounceRight()`、`ResetToRest()`、`Advance(dt)`。
4. 把楼房主体和竖向窗带改为沿高度分段的单位 Cube 网格，否则原始 Cube 只有上下两圈顶点，摆头只会变成直线剪切。
5. 在模拟中维护 0.5 秒时钟，`Advance` 内分段积分弹簧并触发动作；所有楼房槽位都推进弹簧，保证对象池切换后仍在同一相位。`ResetRun` 重播首个压缩。
6. 扩展 PlayMode probe：覆盖 0.5 秒节拍、压缩与回弹数值、左右镜像、第二次反向摆头、池复用后相位、公开动作及属性块写入。

## 验证与缺口

- 已运行（2026-12-21，Unity 6000.0.68f1）：
  - `EndlessSubwaySceneBuilder.BuildFromBatch`：退出码 0，日志包含 `[EndlessSubway] Batch scene build completed.`，无 C# / Shader 编译错误；重新生成场景并序列化 `jellyStepInterval: 0.5`。
  - `EndlessSubwayPlayModeProbe.RunFromBatch`：退出码 0，报告 `result=PASS`、67 项 PASS。新增检查覆盖：64 个建筑槽位都有 `JellyBuildingView`；`t=0` 首触发为压缩；`t=0.25s` 压缩值 `1.118`、竖向比例 `0.754`、水平比例 `1.313`；`t=0.6s` 右侧 `theta=+0.210 rad`、左侧相等反向；整个对象池的左右槽位相位一致；`t=1.0s` 再次压缩、`t=1.6s` 方向反转、`t=2.0s` 回到压缩（第 5 次触发）；`MaterialPropertyBlock` 写入 `_JellyShape`/`_JellyLean` 且保留 `_BaseColor`；`Squash()`、`BounceLeft()`、`BounceRight()` 可独立调用；主体使用分段网格。
  - 真实 PlayMode 离屏渲染已保存到 `docs/assets/`：`jelly-compressed.png`、`jelly-swing-left.png`、`jelly-swing-right.png`、三阶段合图 `endless-subway-jelly-phases.png`、当前预览 `endless-subway-jelly-preview.png`。三阶段图使用同一相机、距离和布局；两侧楼体在压缩时同时变矮变胖，左右摆头时方向镜像，第二轮反向。
- 说明：三阶段预览在仿真停到压缩峰值后，直接调用楼房公开动作推进弹簧来冻结同机位对比；实际 0.5 秒计时触发的完整序列由 PlayMode probe 的 `Advance` 数值检查覆盖。
- 未做：音乐事件接线、独立 Player 构建、真机/性能测量。当前只验证 Editor PlayMode。
