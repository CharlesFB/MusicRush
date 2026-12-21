---
name: speckit-git-remote
description: 检测 Git 远程 URL 以进行 GitHub 集成
compatibility: 需要带有 .specify/ 目录的Spec Kit项目结构
metadata:
  author: github-spec-kit
  source: git:commands/speckit.git.remote.md
---

## Unity Harness 叠加

在执行此仓库中的 Spec Kit git 技能之前：
- 读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`。
- 如果配置的遥控器实际指向，则仅报告 GitHub 遥控器
  github.com；不要从项目名称中推断出一个。
- 保留不相关的 Unity/editor 更改。

# 检测Git远程URL

检测 Git 远程 URL 以与 GitHub 服务集成（例如，问题创建）。

## 先决条件

- 通过运行 `git rev-parse --is-inside-work-tree 2>/dev/null` 检查 Git 是否可用
- 如果 Git 不可用，则输出警告并返回空：
  ```
  [specify] Warning: Git repository not detected; cannot determine remote URL
  ```

## 执行

运行以下命令获取远程URL：

```bash
git config --get remote.origin.url
```

## 输出

解析远程URL并确定：

1. **仓库所有者**：从 URL 中提取（例如，从 `https://github.com/github/spec-kit.git` 中提取 `github`）
2. **仓库名称**：从 URL 中提取（例如，`https://github.com/github/spec-kit.git` 中的 `spec-kit`）
3. **Is GitHub**：远程是否指向GitHub仓库

支持的 URL 格式：
- HTTPS：`https://github.com/<owner>/<repo>.git`
- SSH：`git@github.com:<owner>/<repo>.git`

> [!警告]
> 如果远程 URL 实际上指向 github.com，则仅报告 GitHub 仓库。
> 如果 URL 格式不匹配，请勿假设遥控器为 GitHub。

## 优雅降级

如果没有安装Git，则该目录不是Git仓库，或者没有配置远程：
- 返回空结果
- 不要出错——其他工作流程应该在没有 Git 远程信息的情况下继续
