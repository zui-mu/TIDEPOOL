# TidePool 开发记录归档

迁移日期：2026-10-23。原位于 `D:/awestlakeselfstudy` 的四个 `unity_*` 文件夹已归档到本目录；文件清单和 SHA256 位于 `Migration/copied-files.json`。

用 Unity Hub 打开仓库根的 [TidePool](../../../../TidePool/)。本目录保留开发截图、工具状态、旧池厅和历史脚本，禁止导入 Assets。当前设计见[项目目标](../../../../goal-and-requirements.md)和[文档索引](../../../README.md)。

编辑器在 `TidePool/Logs/Editor/` 写入新的运行结果。请从[测试指南](../../../testing.md)查找现用命令，勿重放旧请求。

## 备份与验证

- `Migration/OriginalEditorSources`：迁移前八个编辑器脚本。
- `Migration/scene-runtime-before.json`：场景与运行时 C# 的迁移前哈希。
- `Migration/unity-health.txt`：迁移后 Unity 编辑器域加载检查。
- `Migration/verification.json`：文件完整性、目录清理前确认结果。
- `unity_pool_lighting/BeforeLampLighting.unity` 与 `BeforeBrightStart.unity` 是备份，不是 Unity Hub 应打开的项目。
- 旧记录里对历史测试的 PASS 只代表当时版本；最近的明亮开场检查是 `unity_pool_lighting/transition-pass.txt`。

历史记录中的独立 `shape_ik_project` 和 D 盘课程路径不是当前运行依赖。当前巨手数学位于 `Assets/_Game/GiantHand/Math`；旧的 Learning/Scripts 移植描述不再作为现行路径承诺。不要把 `.venv`、Python 缓存、历史快照或整套学习目录塞进 Assets。
