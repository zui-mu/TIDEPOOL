# 历史归档

本目录供复盘和复现实验使用。当前项目入口在仓库根的 [TidePool](../../TidePool/)，现行说明见[模块索引](../README.md)。不要把本目录导入 Unity，也不要把历史命令文件复制到本机的工具请求目录。

| 原位置或用途 | 归档位置 |
| --- | --- |
| 编辑器迁移记录、试验截图与旧测试结果 | [TidePool/Development](TidePool/Development/README.md) |
| 池厅扩建前的场景备份 | [TidePool/HallExpansionBackups](TidePool/HallExpansionBackups/) |
| 早期抓取需求与学习清单 | [TidePool/Documentation](TidePool/Documentation/) |
| 反射示意图和绘图实验 | [work](work/) |
| 跳跃控制器基线 | [Temp/JumpSequenceVerification](Temp/JumpSequenceVerification/) |
| 已撤回的跳跃方案 | [designs](designs/) |
| 历次执行计划和 Jiggle 实验记录 | [plans](plans/) 与 [backups](backups/) |

历史报告保留生成时的路径、机器信息和当时的结论。归档中的 `.unity`、`.cs` 和 `.shader` 不进入当前工程的导入与编译流程。请用[测试指南](../testing.md)中的命令取得新证据。

## 找回整理前的资源

整理前的完整版本为 [e558633](https://github.com/zui-mu/TIDEPOOL/commit/e5586330ac4b17c305f01cf9df24a57da9cb212e)。包含早期巨手灰盒、旧墙眼 FBX、池厅试验网格、`Assets/_Recovery` 的两个场景及光照贴图。水体演示仍可从包内 `Samples~/Demos` 导入。

如需比对旧画面，在仓库根运行以下命令创建独立检出。目标路径应为空，避免在当前工作区覆盖场景或导入旧脚本。

```sh
git worktree add --detach ../TidePool-before-layout e5586330ac4b17c305f01cf9df24a57da9cb212e
git -C ../TidePool-before-layout lfs pull
```

用 Unity Hub 打开 `../TidePool-before-layout/TidePool/`。需要恢复单项素材时，先核对现用 GUID，随同原始 `.meta` 和依赖一起恢复，避免在同一工程产生重复 GUID。
