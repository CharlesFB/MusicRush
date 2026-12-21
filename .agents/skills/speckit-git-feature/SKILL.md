---
name: speckit-git-feature
description: 创建具有顺序或时间戳编号的功能分支
compatibility: 需要带有 .specify/ 目录的Spec Kit项目结构
metadata:
  author: github-spec-kit
  source: git:commands/speckit.git.feature.md
---

## Unity Harness 叠加

在执行此仓库中的 Spec Kit git 技能之前：
- 读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`。
- 分支命名可能遵循Spec Kit编号，但功能规划和任务
  仍必须使用项目实际的 Unity 根路径 `{{UNITY_ROOT}}/`。
- 保留不相关的 Unity/editor 更改。

# 创建功能分支

为给定规范创建并切换到新的 git 功能分支。此命令仅处理**分支创建** - spec 目录和文件由核心 `/speckit-specify` 工作流程创建。

## 用户输入

```text
$ARGUMENTS
```

在继续之前，您**必须**考虑用户输入（如果不为空）。

## 环境变量覆盖

如果用户显式提供了 `GIT_BRANCH_NAME`（例如，通过环境变量、参数或在其请求中），请在调用脚本之前通过设置 `GIT_BRANCH_NAME` 环境变量将其传递给脚本。当设置 `GIT_BRANCH_NAME` 时：
- 脚本使用精确值作为分支名称，绕过所有 prefix/suffix 生成
- `--short-name`、`--number` 和 `--timestamp` 标志被忽略
- 如果名称以数字前缀开头，则从名称中提取 `FEATURE_NUM`，否则设置为完整分支名称

## 先决条件

- 通过运行 `git rev-parse --is-inside-work-tree 2>/dev/null` 验证 Git 是否可用
- 如果 Git 不可用，则警告用户并跳过分支创建

## 分支编号模式

通过按以下顺序检查配置来确定分支编号策略：

1. 检查 `.specify/extensions/git/git-config.yml` 中的 `branch_numbering` 值
2.检查`.specify/init-options.json`中的`branch_numbering`值（向后兼容）
3. 如果都不存在则默认为`sequential`

## 执行

为分支生成一个简洁的短名称（2-4 个单词）：
- 分析特征描述并提取最有意义的关键词
- 尽可能使用动作名词格式（例如“add-user-auth”、“fix- payment-bug”）
- 保留技术术语和首字母缩略词（OAuth2、API、JWT 等）

根据您的平台运行适当的脚本：

- **Bash**：`.specify/extensions/git/scripts/bash/create-new-feature.sh --json --short-name "<short-name>" "<feature description>"`
- **Bash（时间戳）**：`.specify/extensions/git/scripts/bash/create-new-feature.sh --json --timestamp --short-name "<short-name>" "<feature description>"`
- **PowerShell**：`.specify/extensions/git/scripts/powershell/create-new-feature.ps1 -Json -ShortName "<short-name>" "<feature description>"`
- **PowerShell（时间戳）**：`.specify/extensions/git/scripts/powershell/create-new-feature.ps1 -Json -Timestamp -ShortName "<short-name>" "<feature description>"`

**重要**：
- 不要传递 `--number` — 脚本自动确定正确的下一个数字
- 始终包含 JSON 标志（Bash 为 `--json`，PowerShell 为 `-Json`），以便可以可靠地解析输出
- 每个功能只能运行此脚本一次
- JSON 输出将包含 `BRANCH_NAME` 和 `FEATURE_NUM`

## 优雅降级

如果未安装 Git 或者当前目录不是 Git 仓库：
- 分支创建被跳过并带有警告：`[specify] Warning: Git repository not detected; skipped branch creation`
- 脚本仍然输出 `BRANCH_NAME` 和 `FEATURE_NUM`，以便调用者可以引用它们

## 输出

该脚本输出 JSON：
- `BRANCH_NAME`：分支名称（例如，`003-user-auth` 或 `20260319-143022-user-auth`）
- `FEATURE_NUM`：使用的数字或时间戳前缀
