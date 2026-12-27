---
id: tidepool-game
type: module-design
status: draft
title: 第一方演示与场景装配
parent: tidepool-unity
tags: [game, composition]
---

# 第一方演示与场景装配

## 职责

正式构建从主菜单启动，并预载深色巨手泳池。普通登录成功后自动进入泳池开场，保留已加载的泳池实例。之后按门洞现有条件进入井底澡堂。场景路径依次为 `Scenes/MainMenu.unity`、`Scenes/PoolHall_ArmLab_01.unity`、`Scenes/Bathhouse_Spiral_03.unity`。

## 模块之间的边

- [主菜单](MainMenu/SPEC.md)通过[账号模块](Accounts/SPEC.md)处理登录和本机 MySQL 操作，通过场景路径进入泳池。两关内部仍按原有规则运行。
- [tidepool-girl](Characters/GirlV06/SPEC.md) 从 [tidepool-player](Player/SPEC.md) 消费实际速度、跳跃确认和重置事件，头发再适配本地 Jiggle。
- [tidepool-gianthand](../../../docs/superpowers/specs/2026-11-02-gianthand-layered-ik-design.md) 采样真实玩家胶囊，通过玩家模块的拥有者接口锁定／搬运；不得把角色临时挂到手掌下代替碰撞处理。此为当前适配契约，不决定长期位移驱动选型。
- [tidepool-water-cycle](WaterCycle/SPEC.md) 控制水位与信件，通过玩家重置接口清理运动；波浪、波纹和水面查询交给水包。
- [tidepool-hall-presentation](PoolHall/SPEC.md) 读取水流程状态改变灯光。[tidepool-wall-eye](WallEye/SPEC.md) 只依赖目标 Transform，不依赖抓取或洪水状态机。
- [tidepool-player](Player/SPEC.md) 中音效消费实际运动与水面查询。相机执行常规跟随，干区相机保护由水流程随后修正。
- [tidepool-editor](Editor/SPEC.md) 生成／验证场景及资产；专属角色和巨手工具留在各模块 Editor 目录，不成为运行时依赖。

## 装配约束

### 泳池通往井底澡堂

门洞预制体由 `Bathhouse/Prefabs` 管理，触发器脚本位于 `Bathhouse/Runtime`。场景仍持有原预制体和脚本 GUID。三个正式场景路径集中于 `Core/Runtime/GameScenes.cs`，构建顺序由 EditorBuildSettings 控制。

首关从深色池厅与巨手开场，沿用保存的环境、角色与水位流程。玩家拾信触发涨水后，沿巨手右下方的门洞经过折角，水位仍处于 `Filling` 时由玩家胶囊触发换场。进入井底澡堂时卸载首关。水涨满后可按 R 复位并重试。

[井底澡堂](Bathhouse/Spiral/SPEC.md)沿用角色移动、造型和第三人称镜头。到达后从粉砖圆井底部出发，沿螺旋台阶爬到室内平台。

同一关节或状态的写入权必须明确；通过序列化引用绑定实际组件，不因短类名相同而删除或替换组件。不同场景保存的参数覆盖优先于 C# 默认值，修改默认不等于已修改场景。

**当前没有巨手完成后触发排水的场景连接。** `PoolWaterCycle` 有 UnityEvent 扩展点不代表已绑定；早期机关学习清单不是联动已实现的证据。新增联动需先确认并更新所属规范。

`Scenes` 保留正式主菜单、泳池和井底澡堂。旧池厅、长方形澡堂、圆弧实验和角色导入验证的场景文件可从 Git 历史查阅。数学断言与角色资产导入仍分别由巨手和角色模块验证。恢复场景仍需能加载已有烘焙光照，包括光照贴图和反射探针。

## 非运行模块

水体示例保留包内来源。恢复场景及配套光照、模板教程和未投入使用的机械手灰盒可从整理前的[历史版本](../../../docs/archive/README.md)整体取回。职责外资产的使用与保留遵守 [tidepool-sources](../../../sources/SPEC.md)。
