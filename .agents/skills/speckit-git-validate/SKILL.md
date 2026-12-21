---
name: speckit-git-validate
description: 验证当前分支遵循功能分支命名约定
compatibility: 需要带有 .specify/ 目录的Spec Kit项目结构
metadata:
  author: github-spec-kit
  source: git:commands/speckit.git.validate.md
---

## Unity Harness 叠加

在执行此仓库中的 Spec Kit git 技能之前：
- 读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`。
- 验证 Spec Kit branch/spec 命名，而不将分支名称视为
  Unity 项目路径的真实来源。
- 保留不相关的 Unity/editor 更改。

# 验证功能分支

验证当前的 Git 分支是否遵循预期的功能分支命名约定。

## 先决条件

- 通过运行 `git rev-parse --is-inside-work-tree 2>/dev/null` 检查 Git 是否可用
- 如果 Git 不可用，则输出警告并跳过验证：
  ```
  [specify] Warning: Git repository not detected; skipped branch validation
  ```

## 验证规则

获取当前分支名称：

```bash
git rev-parse --abbrev-ref HEAD
```

分支名称必须与以下模式之一匹配：

1. **顺序**：`^[0-9]{3,}-`（例如，`001-feature-name`、`042-fix-bug`、`1000-big-feature`）
2. **时间戳**：`^[0-9]{8}-[0-9]{6}-`（例如，`20260319-143022-feature-name`）

## 执行

如果在功能分支上（匹配任一模式）：
- 输出：`✓ On feature branch: <branch-name>`
- 检查`specs/`下是否存在对应的spec目录：
  - 对于顺序分支，查找 `specs/<prefix>-*`，其中前缀与数字部分匹配
  - 对于时间戳分支，查找 `specs/<prefix>-*`，其中前缀与 `YYYYMMDD-HHMMSS` 部分匹配
- 如果spec目录存在：`✓ Spec directory found: <path>`
- 如果spec目录丢失：`⚠ No spec directory found for prefix <prefix>`

如果不在功能分支上：
- 输出：`✗ Not on a feature branch. Current branch: <branch-name>`
- 输出：`Feature branches should be named like: 001-feature-name or 20260319-143022-feature-name`

## 优雅降级

如果未安装 Git 或者该目录不是 Git 仓库：
- 检查 `SPECIFY_FEATURE` 环境变量作为后备
- 如果设置，则根据命名模式验证该值
- 如果未设置，则跳过验证并发出警告
