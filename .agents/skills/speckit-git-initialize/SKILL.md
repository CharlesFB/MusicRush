---
name: speckit-git-initialize
description: 使用初始提交初始化 Git 仓库
compatibility: 需要带有 .specify/ 目录的Spec Kit项目结构
metadata:
  author: github-spec-kit
  source: git:commands/speckit.git.initialize.md
---

## Unity Harness 叠加

在执行此仓库中的 Spec Kit git 技能之前：
- 读取 `AGENTS.md` 和 `.agents/skills/unity-harness/SKILL.md`。
- 该仓库已经有 Git 元数据；不要重新初始化或创建广泛的
  除非明确请求，否则对 Unity 生成的文件进行初始提交。
- 保留不相关的 Unity/editor 更改。

# 初始化 Git 仓库

如果当前项目目录中尚不存在 Git 仓库，则初始化该仓库。

## 执行

从项目根目录运行适当的脚本：

- **Bash**：`.specify/extensions/git/scripts/bash/initialize-repo.sh`
- **PowerShell**：`.specify/extensions/git/scripts/powershell/initialize-repo.ps1`

如果未找到扩展脚本，请回退到：
- **Bash**：`git init && git add . && git commit -m "Initial commit from Specify template"`
- **PowerShell**：`git init; git add .; git commit -m "Initial commit from Specify template"`

该脚本在内部处理所有检查：
- 如果 Git 不可用则跳过
- 如果已经在 Git 仓库中则跳过
- 使用初始提交消息运行 `git init`、`git add .` 和 `git commit`

## 定制

替换脚本以添加特定于项目的 Git 初始化步骤：
- 自定义`.gitignore`模板
- 默认分支命名（`git config init.defaultBranch`）
- Git LFS 设置
- Git钩子安装
- 提交签名配置
- Git Flow 初始化

## 输出

关于成功：
-`✓ Git repository initialized`

## 优雅降级

如果没有安装 Git：
- 警告用户
- 跳过仓库初始化
- 该项目在没有 Git 的情况下继续运行（仍然可以在 `specs/` 下创建规范）

如果已安装 Git 但 `git init`、`git add .` 或 `git commit` 失败：
- 向用户显示错误
- 停止此命令而不是继续部分初始化的仓库
