# Git 分支工作流程扩展

Git 仓库初始化、功能分支创建、编号 (sequential/timestamp)、验证、远程检测以及 Spec Kit 的自动提交。

## 概述

此扩展提供 Git 操作作为可选的独立模块。它管理：

- **仓库初始化**以及可配置的提交消息
- **功能分支创建**具有顺序（`001-feature-name`）或时间戳（`20260319-143022-feature-name`）编号
- **分支验证**以确保分支遵循命名约定
- **Git 远程检测**，用于 GitHub 集成（例如，问题创建）
- **在核心命令之后自动提交**（可使用自定义消息配置每个命令）

## 命令

|命令 |描述 |
|---------|-------------|
| `speckit.git.initialize` |使用可配置的提交消息初始化 Git 仓库 |
| `speckit.git.feature` |创建具有顺序或时间戳编号的功能分支 |
| `speckit.git.validate` |验证当前分支是否遵循功能分支命名约定 |
| `speckit.git.remote` |检测 Git 远程 URL 以进行 GitHub 集成 |
| `speckit.git.commit` |自动提交更改（可配置每个命令 enable/disable 和消息）|

## 默认行为与钩子

`specify`、`plan`、`tasks`、`implement` 和 `constitution` 默认保持当前 Git 状态。更新已有 spec 不会自动建分支或切换分支；编写治理文档不会自动初始化仓库或产生初始提交。新建 spec 也不要求先新建分支。

- 扩展声明不再注册 `before_specify → speckit.git.feature` 和 `before_constitution → speckit.git.initialize`。项目 `.specify/extensions.yml` 的既有注册设为 `enabled: false`、`optional: true`，防止旧注册继续触发。
- 初始化、分支创建、验证、远程检测及提交命令仍可显式调用。分支只在用户要求或当前已授权工作确实需要隔离时使用；初始化及初始提交需要对应授权，不能从修改 spec/constitution 推断。
- `speckit.git.commit` 的前后置钩子在扩展中为可选，项目注册默认关闭，`git-config.yml` 的 `auto_commit` 也默认关闭。不为每个阶段询问提交确认。
- 若用户明确改变默认策略，需同时检查项目 hook 注册与 Git 配置，并保留范围及用户审批约束。重新安装后也应核对实际注册。

Spec 目录由核心命令管理，与分支名称独立；后续命令按明确功能目录或 `.specify/feature.json` 定位。

## 配置

配置存储在`.specify/extensions/git/git-config.yml`中：

```yaml
# Branch numbering strategy: "sequential" or "timestamp"
branch_numbering: sequential

# Custom commit message for git init
init_commit_message: "[Spec Kit] Initial commit"

# Auto-commit per command (all disabled by default)
# 以下为默认关闭的项目配置；只有用户明确要求才启用
auto_commit:
  default: false
  after_specify:
    enabled: false
    message: "[Spec Kit] Add specification"
```

## 安装

```bash
# Install the bundled git extension (no network required)
specify extension add git
```

## 禁用

```bash
# Disable the git extension (spec creation continues without branching)
specify extension disable git

# Re-enable it
specify extension enable git
```

## 优雅降级

当未安装Git或者目录不是Git仓库时：
- Spec 目录仍创建在 `specs/` 下
- 分支创建被跳过并带有警告
- 分支验证被跳过并带有警告
- 远程检测返回空结果

## 脚本

该扩展捆绑了跨平台脚本：

- `scripts/bash/create-new-feature.sh` — Bash 实现
- `scripts/bash/git-common.sh` — 共享 Git 实用程序 (Bash)
- `scripts/powershell/create-new-feature.ps1` — PowerShell 实现
- `scripts/powershell/git-common.ps1` — 共享 Git 实用程序 (PowerShell)
