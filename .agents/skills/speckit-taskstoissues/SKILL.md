---
name: "speckit-taskstoissues"
description: "根据可用的设计工件，将现有任务转换为可操作的、按依赖关系排序的 GitHub 问题。"
compatibility: "需要带有 .specify/ 目录的Spec Kit项目结构"
metadata:
  author: "github-spec-kit"
  source: "templates/commands/taskstoissues.md"
---


## 用户输入

```text
$ARGUMENTS
```

在继续之前，您**必须**考虑用户输入（如果不为空）。

## 执行前检查

**检查扩展挂钩（在任务到问题转换之前）**：
- 检查项目根目录中是否存在 `.specify/extensions.yml`。
- 如果存在，读取它并查找 `hooks.before_taskstoissues` 键下的条目
- 如果 YAML 无法解析或无效，则静默跳过钩子检查并正常继续
- 过滤掉 `enabled` 明确为 `false` 的钩子。将没有 `enabled` 字段的挂钩视为默认启用。
- 对于每个剩余的钩子，不要**尝试解释或计算钩子 `condition` 表达式：
  - 如果钩子没有 `condition` 字段，或者是 null/empty，则将钩子视为可执行文件
  - 如果钩子定义了非空 `condition`，则跳过钩子并将条件评估留给 HookExecutor 实现
- 当从钩子命令名称构造斜杠命令时，用连字符 (`-`) 替换点 (`.`)。例如，`speckit.git.commit`→`/speckit-git-commit`。
- 对于每个可执行挂钩，根据其 `optional` 标志输出以下内容：
  - **可选挂钩** (`optional: true`)：
    ```
    ## Extension Hooks

    **Optional Pre-Hook**: {extension}
    Command: `/{command}`
    Description: {description}

    Prompt: {prompt}
    To execute: `/{command}`
    ```
- **强制挂钩** (`optional: false`)：
    ```
    ## Extension Hooks

    **Automatic Pre-Hook**: {extension}
    Executing: `/{command}`
    EXECUTE_COMMAND: {command}

    Wait for the result of the hook command before proceeding to the Outline.
    ```
- 如果没有注册钩子或者`.specify/extensions.yml`不存在，则静默跳过

## 大纲

1. 从仓库根运行 `.specify/scripts/bash/check-prerequisites.sh --json --require-tasks --include-tasks` 并解析 FEATURE_DIR 和 AVAILABLE_DOCS 列表。所有路径都必须是绝对路径。对于像“I'm Groot”这样的参数中的单引号，请使用转义语法：例如'I'\''m Groot'（或者如果可能的话使用双引号：“I'm Groot”）。
1. **IF EXISTS**：加载 `.specify/memory/constitution.md` 以了解项目原则和治理约束。
1. 从执行的脚本中，提取 **tasks** 的路径。
1. 通过运行以下命令获取 Git 远程：

```bash
git config --get remote.origin.url
```

> [!警告]
> 仅当遥控器是 GITHUB URL 时才继续执行后续步骤

1. 对于列表中的每个任务，使用 GitHub MCP 服务器在代表 Git 远程的仓库中创建一个新问题。

> [!警告]
> 在任何情况下都不会在与远程 URL 不匹配的仓库中产生问题

## 执行后检查

**检查扩展挂钩（任务到问题转换后）**：
检查项目根目录中是否存在`.specify/extensions.yml`。
- 如果存在，读取它并查找 `hooks.after_taskstoissues` 键下的条目
- 如果 YAML 无法解析或无效，则静默跳过钩子检查并正常继续
- 过滤掉 `enabled` 明确为 `false` 的钩子。将没有 `enabled` 字段的挂钩视为默认启用。
- 对于每个剩余的钩子，不要**尝试解释或计算钩子 `condition` 表达式：
  - 如果钩子没有 `condition` 字段，或者是 null/empty，则将钩子视为可执行文件
  - 如果钩子定义了非空 `condition`，则跳过钩子并将条件评估留给 HookExecutor 实现
- 当从钩子命令名称构造斜杠命令时，用连字符 (`-`) 替换点 (`.`)。例如，`speckit.git.commit`→`/speckit-git-commit`。
- 对于每个可执行挂钩，根据其 `optional` 标志输出以下内容：
  - **可选挂钩** (`optional: true`)：
    ```
    ## Extension Hooks

    **Optional Hook**: {extension}
    Command: `/{command}`
    Description: {description}

    Prompt: {prompt}
    To execute: `/{command}`
    ```
- **强制挂钩** (`optional: false`)：
    ```
    ## Extension Hooks

    **Automatic Hook**: {extension}
    Executing: `/{command}`
    EXECUTE_COMMAND: {command}
    ```
- 如果没有注册钩子或者`.specify/extensions.yml`不存在，则静默跳过
