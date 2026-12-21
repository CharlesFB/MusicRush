---
name: "speckit-tasks"
description: "根据可用的设计工件，为该功能生成可操作的、按依赖关系排序的 tasks.md。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/tasks.md"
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

## 生成任务

1. 从仓库根运行 `.specify/scripts/bash/setup-tasks.sh --json`，解析 `FEATURE_DIR`、`TASKS_TEMPLATE`、`AVAILABLE_DOCS`。保留 JSON 字段及模板解析接口。
2. 读取必需的 `spec.md`、`plan.md`；research、data-model、contracts、quickstart 仅按实际存在且相关的内容加载。不补造缺失的可选工件。
3. 根据真实依赖生成 `tasks.md`。一个小功能可以只有一组实施与验证任务；多个验收故事才分组。没有共享基础设施改动时不生成“设置/基础”空阶段，不重复已完成的开工读取与调查任务。
4. 每项任务明确动作、真实文件路径和完成证据。按风险纳入最轻的有效验证；测试不全局可选，也不为低影响改动编写镜像实现的测试。持久化、格式/生成资产、异步生命周期、异步竞争和治理变化保留相关验证。
5. 文档同步只列实际受影响的权威资料；开工四点盘点只引用已有记录，末尾包含一次 handoff 更新。仅 Agent 行为或工作流语义变化才列 eval 更新，普通功能不修改治理文件。

## 文件格式

```text
- [ ] T001 [P?] [US1?] 在 <真实路径> 完成 <动作>，验证 <结果>
```

ID 从 `T001` 顺序递增，不重复；`[US1]` 只在 spec 有对应故事时使用。`[P]` 只用于读写互不冲突且没有前置依赖的任务，同一 prefab/场景/序列化资源不得并行编辑。保留已有任务 ID 和完成证据，不把未运行检查标为完成。

任务按依赖实施并在受影响风险点验证；无需额外的并行示例、MVP 策略或全套阶段说明。验证目标先于相应实现确定，失败后修复再验证；已通过且未失效的检查不重复运行。

## 交付

报告 `tasks.md` 路径、关键依赖和验证缺口，确认任务可直接执行。显式命令仍依赖 spec/plan；普通短 spec 路径按 Harness 直接实施，不必调用本命令。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_tasks`，完成后检查 `hooks.after_tasks`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
