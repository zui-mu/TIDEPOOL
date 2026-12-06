# 螺旋澡堂随行花洒与近阶眼追视实施计划

> **执行方式** 在原工程和当前水汽分支上顺序实施。

起点为 `19677fa`。所属设计见[井底澡堂](../../../TidePool/Assets/_Game/Bathhouse/Spiral/SPEC.md)。

- [x] 扩展 `SpiralBathhouseSteamCheck.RunBatch` 与 `SpiralEyeGazeCheck.RunBatch`，先复现旧场景固定花洒以及只有主眼追视。
- [x] 按实际踏步安装可用花洒。复用出水和溅滴粒子，让当前同圈最近的一套按距离切换，已发射的水滴留在原处落下。
- [x] `SpiralEyeGazeAuthoring` 按眼球离路面的几何距离安装独立追视。`SpiralEyeGaze` 在当前圈的踏步区转向玩家头部，沿用原权重动画。主眼保留既有喷水目标及绑定。
- [x] 安装到正式场景，验证每颗眼珠、跨圈、花洒切换、台阶通行和设置及喷水回归。装饰刷新后复跑两项行为检查，并核对场景与工作区差异。
