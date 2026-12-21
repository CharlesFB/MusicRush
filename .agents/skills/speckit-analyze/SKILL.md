---
name: "speckit-analyze"
description: "任务生成后，对 spec.md、plan.md 和 tasks.md 执行非破坏性跨工件一致性和质量分析。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/analyze.md"
---

## 用户输入

```text
$ARGUMENTS
```

## 项目规则

先读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`，本轮已读取且未变化则复用。风险路由、验证、文档同步和 handoff 以 Harness 为准。

显式命令保留 `spec → plan → tasks → implement` 文件接口。普通任务按 Harness 选择直接修改、短 spec 或完整计划，不能因命令模板存在而升级流程。用户已明确要求的审批节点必须保留；没有该要求时，不为阶段切换新增确认。

## 当前功能定位

核对用户指定功能与 `.specify/feature.json`。需要覆盖定位时设置 `SPECIFY_FEATURE_DIRECTORY=specs/<feature>`；`SPECIFY_FEATURE` 仅覆盖脚本的分支标识，不能覆盖 feature.json 的目录选择。不要使用最新修改时间或最大编号猜测当前任务。脚本输出需与目标再次核对。

## 只读一致性分析

本显式命令检查 `spec.md`、`plan.md`、`tasks.md` 的一致性，通常在 tasks 生成后运行；不作为所有普通任务的固定阶段。本命令不编辑文件，不执行会修改文件的扩展钩子。用户只请求分析时报告修复建议；已授权后续修复时，可在本次只读分析完成后继续对应工作。

1. 运行 `.specify/scripts/bash/check-prerequisites.sh --json --require-tasks --include-tasks`，解析 `FEATURE_DIR`、`AVAILABLE_DOCS`；缺少必需输入时报告实际缺口，可选产物缺失不构成错误。
2. 读取三份核心工件的目标、验收、owner、实施顺序、风险及验证；按当前模板实际内容读取，不要求旧 FR/SC/US 标题全部存在。读取 constitution 和相关合约。
3. 建立“需求/验收 → 实施任务 → 验证证据”对应关系，复用已有 AC/FR/SC/US ID；没有 ID 时引用具体段落。
4. 只报告影响落地的问题：需求或任务缺失、边界冲突、owner 错误、无依据假设、风险验证不足、错误依赖、重复工件/工作、规则漂移。constitution 有真实冲突时指出，不能默默绕过；单纯章节名称或工件数量不同不构成冲突。
5. 给出少量可操作发现，标明严重度、路径、影响和修复建议。涉及需求、兼容或安全的关键问题阻塞依赖实现，其他问题按影响处理，不为“还有未勾选项”要求笼统审批。

## 交付

无发现时直接说明。存在发现时优先列阻碍实施的问题和覆盖缺口；不生成独立分析文件，除非用户要求保留。不要声称文档一致性检查证明了代码或 Unity 行为正确。

## 扩展钩子

读取 `.specify/extensions.yml` 的 `before_analyze` / `after_analyze` 时仅考虑只读且已启用的钩子。跳过提交、上下文更新和其他写操作；非空 condition 留给 HookExecutor。报告与本命令只读约束的真实配置冲突，不自动改配置。
