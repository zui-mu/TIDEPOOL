---
id: tidepool-spiral-bathhouse
type: module-design
status: draft
title: 井底澡堂
parent: tidepool-game
depends-on: [tidepool-player, tidepool-wall-eye]
tags: [bathhouse, scene]
---

# 井底澡堂

井底澡堂 `Assets/_Game/Scenes/Bathhouse_Spiral_03.unity` 是正式第二关。入口通向粉砖圆井。换场条件见[第一方场景规范](../../SPEC.md#泳池通往井底澡堂)。花洒沿圆墙与台阶向上排布，井底台阶压低净空的区段留空。井底保持干燥，顶端用室内顶面封闭。最后一级上方保留正常净空，并接一小段室内平台。

- 圆井内径 14.4 m。140 级无栏杆台阶上升 22.4 m，共 3.5 圈。这次沿用已保存的踏板、连续碰撞斜面、主井壁与地面网格。
- 大小错落的悬吊眼珠沿用 WallEye 的球体网格、纹理细节和法线。螺旋澡堂使用独立的灰粉虹膜和红瞳贴图，最大的眼珠为深石榴红，其余为更暗的红，主泳池墙眼继续使用原材质。柔白微光细线从顶面中央垂入井内，几串贴近台阶内缘。泪滴光点分布在线上，亮度高于吊丝，虹膜和瞳孔可见。
- 两根并行主管沿墙连接各排花洒，短支管接到各淋浴位。花洒与管线保持在贴墙一侧。与踏板冲突的淋浴位整组省略，并按剩余淋浴位生成两路供水管。全场花洒无出水视觉表现。
- 角色和相机沿用该场景的装配。可从首关进入，也可直接打开场景试玩。螺旋台阶的尽头是室内平台。
- 对已有场景使用 `SpiralBathhouseAuthoring.ApplyFixturesBatch` 安装装饰和封顶。仅更新淋浴位与管线使用 `SpiralBathhouseAuthoring.ApplyDryShowersBatch`。完全重建使用 `SpiralBathhouseAuthoring.BuildBatch`，从泳池取角色和相机并解除泳池专用组件及水体引用，再保存本关及 `Bathhouse/Spiral/Generated` 中对应的生成资源。验证已保存场景使用 `SpiralBathhousePathCheck.Run`。

## 第二圈吊眼

最大的深红瞳吊眼默认偏向井心。玩家沿第二圈台阶靠近时，其角色胶囊进入一段贴合楼梯高度的触发区。明示验收点位于第 47～49 级附近，预留视距，使用正常第三人称视角观察转动。

触发后约 0.35 秒转向角色头部，并在区内持续追视。离开时约保留 0.25 秒的视线，再用约 0.6 秒回到初始朝向。一次追视至少持续约 0.85 秒，短暂经过或刚离开就返回都能看到连续动作。楼梯上下相邻圈不会触发。追视动画只控制这一颗球体的旋转权重，吊线、泪滴及灯光固定在场景里。

只安装这段互动使用 `SpiralEyeGazeAuthoring.ApplyBatch`。已保存场景用 `SpiralEyeGazeCheck.RunBatch` 检查角色实际进入触发区、逐帧转向、视野内可见、横移追视和离开复位。
