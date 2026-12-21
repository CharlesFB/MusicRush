# UnityAgentTemplate

可复制到任意 Unity 项目的 AI Agent 约束模板。它从现有项目的 `AGENTS.md`、`.agents/` 与 `.specify/` 中提炼出通用部分：风险分级、按需读取、验收与验证、Spec Kit 命令接口、交付记录和行为评估；项目名称、目录、特定业务与平台接入相关约束均未带入。

## 目录结构

```text
AGENTS.md                         根入口：项目底线、风险路由、验证与交付
.agents/skills/unity-harness/     通用流程 Skill（风险分级、工件与验证）
.agents/skills/speckit-*/         Spec Kit 命令接口（15 个）
.specify/memory/constitution.md   治理原则
.specify/templates/               spec / plan / tasks / checklist / constitution 模板
.specify/scripts/bash/            路径、feature 与模板解析脚本
.specify/extensions/              git / agent-context 扩展与 hooks（默认关闭）
.specify/workflows/               Spec Kit workflow 编排定义
specs/                            各 feature 的 spec / plan / tasks
docs/pr/                          当日的交付与验证记录
```

## 使用

1. 把 `AGENTS.md`、`.agents/`、`.specify/`、`specs/`、`docs/` 复制到 Unity 项目根目录。本 `README.md` 只用于说明模板，不必复制，避免覆盖目标项目自己的 README。
2. 全局替换下列占位符后，再搜索一次 `{{` 确认没有遗漏。`.specify/workflows/speckit/workflow.yml` 中的 `{{ inputs.* }}` 是 Spec Kit 自己的工作流变量，不要改。

| 占位符 | 含义 | 示例 |
|---|---|---|
| `{{PROJECT_NAME}}` | 项目正式名称 | `MyGame` |
| `{{UNITY_ROOT}}` | 相对仓库根的 Unity 工程根目录，不含尾斜杠 | `Unity` |
| `{{MAIN_SCENE}}` | 主场景的相对路径 | `Unity/Assets/Scenes/Main.unity` |
| `{{RUNTIME_ROOT}}` | 业务代码目录的相对路径 | `Unity/Assets/Scripts/Runtime` |
| `{{PROJECT_README}}` | 项目说明文档的相对路径 | `README.md` |
| `{{DATE}}` | 启用模板的本地日期，格式 `yyyy-mm-dd` | `2026-12-18` |

3. 在 [AGENTS.md](AGENTS.md) 的“项目底线”内按注释提示补充项目真实存在的架构、资源、平台或验证约束。不要保留不适用的目录或系统描述。
4. 按团队约定确认“验证与交付”中的 `docs/pr` handoff、eval、Git 提交规则是否需要保留或调整。

## 约束关联

```text
AGENTS.md（入口 / 项目底线）
   ├─ 读取 → .agents/skills/unity-harness/SKILL.md（流程 owner）
   ├─ 按需 → 项目代码、prefab、配置、specs/
   └─ 显式命令 → .agents/skills/speckit-*/ → .specify/scripts + templates
                                                  └─ specs/<feature>/…
.specify/memory/constitution.md → 指向 AGENTS.md 与 unity-harness
.agents/skills/unity-harness/evals/evals.json → 行为评估
docs/pr/… → 开工四点盘点与收尾 handoff
```

## 已保留的通用约定

- 风险分级：单一 owner 小修直接处理；普通功能留短 spec；高风险变更读 Harness、补契约和专项验证。
- 按需加载：只读取本任务相关的 spec、代码、资源与文档。
- 验证证据分级：静态、构建/Editor、PlayMode、设备/外部平台不混用；未执行不标为通过。
- Skill/Harness/Agent 行为变化同步针对性 eval 与治理文档。
- Spec Kit 的 spec → plan → tasks → implement 接口；项目默认不自动建分支或提交。
- `docs/pr` handoff 与提交信息格式为模板默认规则，可按团队实践调整。

## 注意

- `.specify/feature.json` 当前是 `{}`，`specs/` 为空：先运行 `/speckit-specify` 或显式设置 `SPECIFY_FEATURE_DIRECTORY` 再使用后续命令。
- `.specify/extensions.yml` 中的 hooks 全部 `enabled: false` / `optional: true`，git 的 `auto_commit.default` 也是 `false`，没有默认自动化副作用。
- `.specify/` 的 `init-options.json`、`integration.json` 与 `integrations/*.manifest.json` 保存了 Spec Kit 0.9.4 的安装记录（沿用 Codex 集成约定）。换用其他集成时用 Spec Kit 重新生成这些元数据；`.agents/skills` 的目录约定本身保持不变。
- 不使用 Spec Kit 时，可移除 `.specify/` 与 `.agents/skills/speckit-*`，仅保留 `AGENTS.md` 与 `.agents/skills/unity-harness/`；本模板默认提供完整链路。
