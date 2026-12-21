---
name: "speckit-checklist"
description: "根据用户需求生成当前功能的自定义checklist。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/checklist.md"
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

## 生成定向需求清单

本命令由用户明确调用，或复杂需求确实需要独立审阅时使用。它检查需求是否完整、清楚且可验收，不代替测试执行。

1. 运行 `.specify/scripts/bash/check-prerequisites.sh --json --paths-only`，解析 `FEATURE_DIR`、`FEATURE_SPEC`。读取 spec；plan/tasks 只在存在且相关时读取，短 spec 不要求先创建 plan。
2. 从本次请求确定主题、适用范围与使用者。仅对会实质改变清单的问题澄清；已有足够上下文直接生成，不增加固定问卷。
3. 使用 `.specify/templates/checklist-template.md`，在 `FEATURE_DIR/checklists/<topic>.md` 创建或更新主题清单。已有同主题清单优先定向更新，保留仍有效条目、ID 和未解决问题，避免重复追加。
4. 每项使用 `- [ ] CHK001 问题 [对应 spec 条目]`，ID 唯一。只列本任务的需求缺口，例如失败回调是否定义、兼容边界是否明确；共通 Harness 规则引用即可。
5. 未勾选本身不阻塞实现。注明真正未解决需求、前置依赖或必要验收条件及其影响；用户明确设置的审批要求仍保留。无关、过时和等待后续验证的条目分别标明，不伪装为通过。

## 交付

报告清单路径、主题和有实际影响的未解决项，不默认创建额外计划或治理变更。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_checklist`，完成后检查 `hooks.after_checklist`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
