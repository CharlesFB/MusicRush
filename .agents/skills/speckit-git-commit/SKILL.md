---
name: speckit-git-commit
description: 按显式授权和配置提交当前任务的 Spec Kit 更改
compatibility: 需要带有 .specify/ 目录的Spec Kit项目结构
metadata:
  author: github-spec-kit
  source: git:commands/speckit.git.commit.md
---

# 提交当前任务更改

遵循 `.agents/skills/unity-harness/SKILL.md` 的范围规则。自动提交默认关闭，项目的提交 hook 默认禁用；普通业务任务不会在阶段结束时触发提交或询问提交确认。

仅在用户明确要求提交，或用户明确启用相应自动提交配置后执行。已有授权无需重复询问，但仍需核对 `git status` 与待提交差异，识别当前任务文件，保留无关 Unity/Editor 修改。

## 现有脚本接口

- **Bash**：`.specify/extensions/git/scripts/bash/auto-commit.sh <event_name>`
- **PowerShell**：`.specify/extensions/git/scripts/powershell/auto-commit.ps1 <event_name>`

`event_name` 使用实际事件，如 `after_plan`。脚本读取 `.specify/extensions/git/git-config.yml` 的事件配置，未配置时回退 `auto_commit.default`；缺配置或未启用时无操作。

现有脚本会暂存全部工作区变更。只有全部变更均已确认属于本次授权提交范围时才能调用；存在无关变更时使用显式文件路径暂存和提交，且先核对现有暂存内容，不能把用户已暂存的无关文件一起提交。不要为调用脚本而启用配置，也不默认推送。

报告提交结果、提交范围或未提交的实际原因。
