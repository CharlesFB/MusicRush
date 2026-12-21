---
name: "speckit-constitution"
description: "根据交互式或提供的主要输入创建或更新项目构成，确保所有相关模板保持同步。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/constitution.md"
---

## 用户输入

```text
$ARGUMENTS
```

## 项目规则

先读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`，本轮已读取且未变化则复用。风险路由、验证、文档同步和 handoff 以 Harness 为准。

显式命令保留 `spec → plan → tasks → implement` 文件接口。普通任务按 Harness 选择直接修改、短 spec 或完整计划，不能因命令模板存在而升级流程。用户已明确要求的审批节点必须保留；没有该要求时，不为阶段切换新增确认。

## 更新治理规则

仅在用户明确修改项目治理，或当前授权任务本身改变工作流语义时执行；普通业务功能只遵守现有规则。

1. 读取 `.specify/memory/constitution.md`，不存在时从 `.specify/templates/constitution-template.md` 初始化。读取用户本次请求与受影响的 Harness 规则，不把已有 constitution 当成未填写模板。
2. 修改本次涉及的原则与治理条款，保留有效项目约束。执行细节归 Harness，模块方法归通用 Skill，constitution 保留原则和权威关系。
3. 按语义版本更新：删除/重定义核心原则为 major，新增原则为 minor，无行为变化的文字修订为 patch。保留原批准日期，最后修改日期使用本地当日。
4. 沿真实引用检查相关模板、`.agents/skills/speckit-*/SKILL.md`、workflow、Harness 和 eval；只修改实际受影响文件，不遍历并重写所有 docs/specs。工作流行为变化补针对性 eval 并运行，文字修订无行为变化时说明原因。
5. 验证规则、命令和模板无冲突；JSON/YAML/脚本按触及范围检查，文档运行 `git diff --check`。更新 handoff，记录验证证据与未覆盖项。

## 交付

报告新版本、原则变化及受影响入口，不默认提交。模板中的项目名/版本/日期占位符必须填实，其他无关章节不生成。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_constitution`，完成后检查 `hooks.after_constitution`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
