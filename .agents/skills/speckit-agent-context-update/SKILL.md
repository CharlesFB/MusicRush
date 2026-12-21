---
name: speckit-agent-context-update
description: 刷新coding agent上下文文件中的托管 Spec Kit 部分
compatibility: 需要带有 .specify/ 目录的Spec Kit项目结构
metadata:
  author: github-spec-kit
  source: agent-context:commands/speckit.agent-context.update.md
---

# 更新 Agent 上下文

仅在用户明确要求，或本次治理工作确实需要改变共享上下文时调用。普通 specify/plan 不调用本命令；相关自动 hook 默认关闭。

读取 `.specify/extensions/agent-context/agent-context-config.yml` 的 `context_file` 与 `context_markers.start/end`，只更新托管区块。配置缺失或 `context_file` 为空时无操作退出；保留托管区块外的内容。

- **Bash**：`.specify/extensions/agent-context/scripts/bash/update-agent-context.sh [plan_path]`
- **PowerShell**：`.specify/extensions/agent-context/scripts/powershell/update-agent-context.ps1 [plan_path]`

无 `plan_path` 时写入按当前任务定位 spec/plan/tasks 的长期指引，不扫描最新修改的计划。有参数时，先验证它指向工程内已有 `plan.md`，再保存显式计划引用；错误路径不修改文件。固定计划仅供相关任务读取，不代表其他任务当前计划。

脚本依赖 Python 3 与 PyYAML；PowerShell 可使用 `ConvertFrom-Yaml`。报告更新路径或实际未执行原因。
