# Issue tracker: Local Markdown

本仓库的 issue 与 PRD 以 markdown 文件形式存于 `.scratch/`(无远程,单人项目)。

## 约定

- 一个 feature 一个目录:`.scratch/<feature-slug>/`
- PRD 为 `.scratch/<feature-slug>/PRD.md`
- 实现 issue 为 `.scratch/<feature-slug>/issues/<NN>-<slug>.md`,从 `01` 起编号
- Triage 状态记为文件顶部附近的一行 `Status:`(角色字符串见 `triage-labels.md`)
- 评论与对话历史追加到文件底部 `## Comments` 标题下

## 当 skill 说"发布到 issue tracker"

在 `.scratch/<feature-slug>/` 下新建文件(必要时创建目录)。

## 当 skill 说"获取相关工单"

读取所引路径的文件。用户通常会直接给出路径或 issue 编号。

## Wayfinding 操作

供 `/wayfinder` 使用。**map** 是一个文件,每个工单对应一个 **child** 文件。

- **Map**:`.scratch/<effort>/map.md` —— Notes / Decisions-so-far / Fog 正文。
- **Child ticket**:`.scratch/<effort>/issues/NN-<slug>.md`,从 `01` 起编号,正文写问题。一行 `Type:` 记录工单类型(`research`/`prototype`/`grilling`/`task`);一行 `Status:` 记录 `claimed`/`resolved`。
- **Blocking**:顶部附近一行 `Blocked by: NN, NN`。当所列的每个文件都 `resolved` 时该工单解除阻塞。
- **Frontier**:扫描 `.scratch/<effort>/issues/`,找 open、未阻塞、未认领的文件;编号最小者胜出。
- **Claim**:动手前先设 `Status: claimed` 并保存。
- **Resolve**:在 `## Answer` 标题下追加答案,设 `Status: resolved`,再把上下文指针(要点 + 链接)追加到 `map.md` 的 Decisions-so-far。
