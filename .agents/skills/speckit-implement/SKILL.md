---
name: "speckit-implement"
description: "通过处理和执行tasks.md中定义的所有任务来执行实施计划"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/implement.md"
---

## 用户输入

```text
$ARGUMENTS
```

结合当前对话处理输入，不要求用户重复已提供的信息。

## 项目规则

先读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`，本轮已读取且未变化则复用。风险路由、验证、文档同步和 handoff 以 Harness 为准。

显式命令保留 `spec → plan → tasks → implement` 文件接口。普通任务按 Harness 选择直接修改、短 spec 或完整计划，不能因命令模板存在而升级流程。用户已明确要求的审批节点必须保留；没有该要求时，不为阶段切换新增确认。

## 当前功能定位

核对用户指定功能与 `.specify/feature.json`。需要覆盖定位时设置 `SPECIFY_FEATURE_DIRECTORY=specs/<feature>`；`SPECIFY_FEATURE` 仅覆盖脚本的分支标识，不能覆盖 feature.json 的目录选择。不要使用最新修改时间或最大编号猜测当前任务。脚本输出需与目标再次核对。

## 定位与检查

1. 从仓库根运行 `.specify/scripts/bash/check-prerequisites.sh --json --require-tasks --include-tasks`，解析 `FEATURE_DIR`、`AVAILABLE_DOCS`。显式命令需要 `tasks.md` 和 `plan.md`；缺失时补齐相应输入，不改脚本接口规避要求。
2. 读取 spec、plan、tasks、相关代码和资源；可选工件仅存在且相关时读取。使用已有四点盘点，确认 dirty files 边界，不反复记录同一开工检查。
3. 若有 checklist，检查未完成项与本次工作是否有关。未打勾本身不构成审批门槛：无关、过时或后续验证项记录适用性后继续；未解决需求、真实前置依赖、必要验收条件或用户明确审批要求才暂停依赖工作，并说明具体原因。继续独立工作，不请求笼统“是否仍要继续”。
4. 仅当任务本身新增工具/生成文件而需要调整忽略规则时，检查对应 ignore 文件；不要扫描技术栈并创建无关 `.dockerignore`、`.npmignore` 等文件。

## 实现与验证

- 按任务依赖实施最小改动；相关模块方法由通用 Skill 提供，实际 owner、Prefab、状态与版本以当前项目核查结果为准。
- 独立任务可以并行，同一文件/序列化资源顺序处理。遇到失败先定位并修复，只有无法安全继续的依赖项暂停。
- 运行计划按风险选择的验证；公共接口、持久化兼容、生成格式及异步生命周期不能由静态构建代替行为验证。
- 测试失败后修复并重跑受影响检查；已有通过证据且没有相关变动时复用。未运行/受阻验证保留未完成状态及原因。
- 实施、验证证据完成后才把任务标为 `[x]`。汇报有意义的进展，不逐项播报机械打勾。

## 同步与交付

只同步受影响的权威文档，更新一次 `docs/pr/<yyyymmdd>/<module>/<branch>.md`。核对最终差异和范围，区分静态、Editor、设备、外部平台证据。完成报告给出结果、已运行验证和剩余缺口；存在未完成的必要工作时不得宣布全部完成。默认不暂存、不提交、不推送。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_implement`，完成后检查 `hooks.after_implement`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
