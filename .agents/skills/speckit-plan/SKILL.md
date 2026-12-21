---
name: "speckit-plan"
description: "使用计划模板执行实施计划工作流程以生成设计工件。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/plan.md"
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

## 定位与设计

1. 从仓库根运行 `.specify/scripts/bash/setup-plan.sh --json`，解析 `FEATURE_SPEC`、`IMPL_PLAN`、`SPECS_DIR`、`BRANCH`。保留脚本的功能目录和模板解析契约，检查 feature 是否对应当前任务。
2. 读取 spec、当前 constitution、脚本解析的 plan 模板和相关代码/资源。只有实际未知问题才补研究，已验证的项目机制直接引用。
3. 在 `IMPL_PLAN` 记录真实 owner、改动顺序、依赖、风险与验证证据路径。遵守 constitution；有实际冲突时记录解决方式，不再抄写整套原则或建立两轮相同的门槛清单。
4. 按下表决定附加工件。不适用时删除模板章节，不创建空文件；理由最多在 plan 中集中一句。已有权威文档能表达改动时优先更新并链接。

| 工件 | 触发条件 |
|---|---|
| `research.md` | 存在影响方案选择的未知问题，且调查结果值得独立保存 |
| `data-model.md` | 状态、实体关系或存储结构有实际变化，需要单独说明 |
| `contracts/` | 持久数据、公共接口、生成格式、验证报告或工作流契约发生变化 |
| `quickstart.md` | 环境、操作或复现步骤较复杂，需要独立运行指南 |
| `checklists/` | 用户请求或复杂需求需要独立审阅 |

公共接口、异步竞争及生成资产仍选择相应专项回归；可选文档缺失不代表可以省去这些验证。

## 同步与交付

不在每次 plan 后更新 `AGENTS.md`，不运行默认上下文刷新。只有用户明确要求改变共享上下文，或本次治理任务确实改变长期项目规则时，才调用 `/speckit-agent-context-update`；固定 plan 引用必须显式指定。

报告 `IMPL_PLAN` 和实际生成/更新的附加工件、尚未解决且影响实施的问题。显式命令仍输出 plan，后续 `/speckit-tasks` 沿用该路径；不为缺失的可选工件阻塞。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_plan`，完成后检查 `hooks.after_plan`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
