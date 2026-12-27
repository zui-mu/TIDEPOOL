# 螺旋澡堂水汽实施计划

> **执行方式** 在原 Unity 工程顺序实施并验证。

目标是将已确认的水汽概念接入正式第二关。起点为本地 main `22cefc5`，实施分支为 `feat/spiral-bathhouse-steam`。

所属规范见[井底澡堂](../../../TidePool/Assets/_Game/Bathhouse/Spiral/SPEC.md#水汽与瓷砖)。

- [x] 在澡堂 Editor 增加 `SpiralBathhouseSteamCheck.RunBatch`，通过正式场景复现缺少高度驱动，并检查高低往返、停用还原与低中高实拍。
- [x] `SpiralBathhouseSteam` 使用已绑定玩家的世界高度控制本关 URP 距离雾。`SpiralBathhouseSteamAuthoring` 通过既有场景、台阶和花洒安装局部蒸汽、装饰水流和墙砖湿痕；只在澡堂生成和装饰刷新入口接入。
- [x] Unity 实拍并调整水汽与台阶可见性，复跑通行、换关、眼球追视、喷水与设置联调，并在装饰刷新后复跑水汽检查。
