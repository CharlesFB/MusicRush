---
name: "speckit-clarify"
description: "通过询问最多 5 个高度针对性的澄清问题并将答案编码回规范中，识别当前功能规范中未指定的区域。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/clarify.md"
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

## 澄清

1. 运行 `.specify/scripts/bash/check-prerequisites.sh --json --paths-only`，解析 `FEATURE_DIR`、`FEATURE_SPEC`，读取现有 spec；缺少 spec 时报告实际路径，不生成无关计划。
2. 对目标、边界、验收、状态/接口变化和依赖做一次定向检查。只记录影响实现决策的问题，不逐项输出通用分类清单。
3. 先用用户已提供信息、当前代码和已有合约解答。仍存在会改变范围、验收或安全状态的歧义时，最多提出 5 个明确问题；通常只需 1–3 个。提供有理由的建议，不能用猜测补齐接口、兼容性或状态安全等关键决定。
4. 将答案写回对应 spec 条目，删除被替代的旧假设；确需保留决策依据时加简短澄清记录。保留用户尚未回答的必要问题，继续不依赖它们的工作。
5. 若已有相关 `checklists/requirements.md`，仅更新本次澄清改变的条目及事实；无此文件不创建。澄清不是所有功能的固定阶段，无实质歧义时直接说明并继续已授权工作。

## 交付

报告已解决问题、更新的 spec 路径，以及仍会阻塞具体工作的未解决项。不要把缺少可选工件或未相关清单当作阻碍。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_clarify`，完成后检查 `hooks.after_clarify`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
