# Agent 上下文扩展

本扩展按显式请求更新 `AGENTS.md` 等文件的 Spec Kit 托管区块。普通功能的 specify/plan 不再刷新共享上下文；安装声明和项目 hook 注册均关闭自动调用。

## 使用

```bash
# 保存长期的按任务定位指引，不固定当前功能
.specify/extensions/agent-context/scripts/bash/update-agent-context.sh

# 仅在明确需要固定某项功能时使用已有计划路径
.specify/extensions/agent-context/scripts/bash/update-agent-context.sh specs/<feature>/plan.md
```

PowerShell 对应 `scripts/powershell/update-agent-context.ps1 [plan_path]`。无参数不会根据文件时间或最大编号猜测当前功能。显式参数必须是工程内已有 `plan.md`；错误参数在写入前失败。

## 配置

`.specify/extensions/agent-context/agent-context-config.yml` 指定 `context_file` 和 `context_markers.start/end`。仅替换标记包围的托管内容；普通业务任务不要调用此扩展。

脚本需要 Python 3 与 PyYAML；PowerShell 也可使用 `ConvertFrom-Yaml`。缺少依赖时报告未执行，不将其当作上下文更新成功。可通过 `specify extension disable agent-context` 禁用扩展。
