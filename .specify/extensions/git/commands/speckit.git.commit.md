---
description: "Spec Kit 命令完成后自动提交更改"
---

# 自动提交更改

Spec Kit 命令完成后自动暂存并提交所有更改。

## 行为

该命令在核心命令之后（或之前）作为挂钩调用。它：

1. 从钩子上下文确定事件名称（例如，如果作为 `after_specify` 钩子调用，则事件为 `after_specify`；如果为 `before_plan`，则事件为 `before_plan`）
2. 检查 `.specify/extensions/git/git-config.yml` 中的 `auto_commit` 部分
3. 查找特定事件键以查看是否启用了自动提交
4. 如果不存在特定于事件的键，则回退到 `auto_commit.default`
5. 如果已配置，则使用每个命令 `message`，否则使用默认消息
6. 如果启用并且有未提交的更改，则运行 `git add .` + `git commit`

## 执行

从触发此命令的挂钩确定事件名称，然后运行脚本：

- **Bash**：`.specify/extensions/git/scripts/bash/auto-commit.sh <event_name>`
- **PowerShell**：`.specify/extensions/git/scripts/powershell/auto-commit.ps1 <event_name>`

将 `<event_name>` 替换为实际的挂钩事件（例如 `after_specify`、`before_plan`、`after_implement`）。

## 配置

在 `.specify/extensions/git/git-config.yml` 中：

```yaml
auto_commit:
  default: false          # Global toggle — set true to enable for all commands
  after_specify:
    enabled: true          # Override per-command
    message: "[Spec Kit] Add specification"
  after_plan:
    enabled: false
    message: "[Spec Kit] Add implementation plan"
```

## 优雅降级

- 如果 Git 不可用或当前目录不是仓库：跳过并显示警告
- 如果不存在配置文件：跳过（默认禁用）
- 如果没有要提交的更改：跳过并显示一条消息
