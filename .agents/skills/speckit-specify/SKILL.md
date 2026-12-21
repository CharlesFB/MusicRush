---
name: "speckit-specify"
description: "根据自然语言特征描述创建或更新特征规范。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/specify.md"
---

## 用户输入

```text
$ARGUMENTS
```

结合当前对话处理输入，不要求用户重复已提供的信息。

## 项目规则

先读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`，本轮已读取且未变化则复用。风险路由、验证、文档同步和 handoff 以 Harness 为准。

显式命令保留 `spec → plan → tasks → implement` 文件接口。普通任务按 Harness 选择直接修改、短 spec 或完整计划，不能因命令模板存在而升级流程。用户已明确要求的审批节点必须保留；没有该要求时，不为阶段切换新增确认。

## 定位与记录

1. 识别本次功能或用户指定的已有 spec；更新已有功能时保留其目录和有效内容。空输入且上下文也无需求时才要求补充。
2. 新建 spec 时，目录解析依次使用用户明确提供的 `SPECIFY_FEATURE_DIRECTORY`，否则读取 `.specify/init-options.json` 的 `branch_numbering`：`timestamp` 用 `YYYYMMDD-HHMMSS`，`sequential` 或未配置用 `specs/` 下下一个三位编号。短名用 2–4 个英文关键词。
3. 更新已有 spec 不自动创建或切换分支；新建 spec 也不以新分支为前置条件。默认 `before_specify` 分支钩子关闭。用户显式调用 `/speckit-git-feature`、明确要求新分支，或本次已授权实现确需隔离工作时，再使用分支能力并解析 `BRANCH_NAME`、`FEATURE_NUM`；用户指定的 `GIT_BRANCH_NAME` 原样传入。目录名称与分支名称独立，每次调用只处理一个功能。
4. 通过现有 preset/template 解析栈取得 `spec-template`，使用 `.specify/templates/spec-template.md` 作为项目默认模板。新文件从模板建立；不要覆盖已有 spec。
5. 记录 `SPEC_FILE=<feature-directory>/spec.md`，将实际解析的路径保存到 `.specify/feature.json` 的 `feature_directory` 字段，保留其他有效字段。下游命令依此定位，不能改用最后修改时间推测当前功能。

## 明确改动和验收

用中文填写目标与边界、可观察的验收场景、已核查的 owner 路径、实施清单、验证与风险。成熟机制普通功能在这一份短 spec 内即可；复杂高风险功能把详细设计和任务链接到后续 plan/tasks。保留用户点名的机制、时序、节点和路径，引用已有合约，不重复模块知识。

每项需求必须能够验收，但不要为小功能虚构业务 KPI、额外用户故事或数据实体。数据/接口/生成格式变化时记录兼容和失败要求；未知的高影响行为不能套用“行业默认值”。仅追问影响范围、验收或状态安全的缺失信息，其他合理假设简短记录；等待必要答案期间继续不依赖它的工作。

写完就地核对验收、边界、owner、风险和验证是否相互一致。`checklists/requirements.md` 只在用户请求，或复杂需求确实需要独立审阅清单时创建；已有相关清单则更新实际状态。不为齐套生成 plan、research、data-model、quickstart 或 checklist，不为已遵守的规则修改治理文件。

## 交付

报告 spec 路径、风险分级、实际未解决问题。单独调用本命令到此结束；用户已要求完整实现时继续既定工作流，无需重复审批。

## 扩展钩子

执行前检查 `.specify/extensions.yml` 的 `hooks.before_specify`，完成后检查 `hooks.after_specify`：

- 文件或事件不存在时跳过；YAML 无效时报告配置问题并继续独立工作。
- `enabled: false` 跳过，缺失 `enabled` 默认启用。非空 `condition` 留给 HookExecutor，不自行求值。
- 未请求的 `optional: true` 钩子默认跳过，不逐个询问；上下文更新和自动提交不默认执行。
- 对无条件且已启用的必需钩子，将命令中的 `.` 转为 `-`，输出 `EXECUTE_COMMAND: <command>` 并调用对应 Skill；等待结果再做依赖工作。用户明确的范围/审批约束优先。
- 自动提交遵循 Git 配置且默认关闭；不得把无关文件纳入提交。
