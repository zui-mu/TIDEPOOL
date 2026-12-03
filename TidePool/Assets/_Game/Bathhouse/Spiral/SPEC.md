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
- 大小错落的悬吊眼珠沿用 WallEye 的球体网格、纹理细节和法线。螺旋澡堂使用独立的灰粉虹膜和红瞳贴图，最大的眼珠为深石榴红，其余为更暗的红，主泳池墙眼继续使用原材质。柔白微光细线从顶面中央垂入井内，几串贴近台阶内缘。泪滴光点分布在线上，亮度高于吊丝，虹膜和瞳孔可见。灯具仅有陈设与灯光表现。
- 两根并行主管沿墙连接各排花洒，短支管接到各淋浴位。花洒与管线保持在贴墙一侧。与踏板冲突的淋浴位整组省略，并按剩余淋浴位生成两路供水管。全场花洒无出水视觉表现。
- 角色和相机沿用该场景的装配。可从首关进入，也可直接打开场景试玩。螺旋台阶的尽头是室内平台。
- 对已有场景使用 `SpiralBathhouseAuthoring.ApplyFixturesBatch` 安装装饰和封顶。仅更新淋浴位与管线使用 `SpiralBathhouseAuthoring.ApplyDryShowersBatch`。完全重建使用 `SpiralBathhouseAuthoring.BuildBatch`，从泳池取角色和相机并解除泳池专用组件及水体引用，再保存本关及 `Bathhouse/Spiral/Generated` 中对应的生成资源。验证已保存场景使用 `SpiralBathhousePathCheck.Run`。

## 局部质感样板

样板覆盖第 46–56 级台阶及邻近井壁，以第 52 级的 `Eye Tear Chandelier/WallEye pendant 05` 为主眼。湿釉材质区分砖面、湿斑与砖缝，踏步轮廓与通行碰撞沿用原场景。主眼使用独立的暖瓷白眼白、细血丝、粉色虹膜和深红瞳材质，沿用眼球网格、位置、命名和跟随绑定。局部掠射光和静态探针产生清晰的釉面与角膜反光，吊线柔白，泪滴保留局部高光。

第 52 级附近的一套淋浴位用背墙法兰、弯头与短支管交代冷热水来路。管件的造型局限于贴墙位置，花洒沿用干式状态。使用楼梯和主眼近景两组同机位截图、沿样板的录屏和同画质 GPU 时间对比进行验收，通行与关卡切换按既有回归检验。全井材质与灯光统一安排在样板审阅后。
