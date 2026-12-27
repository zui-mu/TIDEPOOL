---
id: tidepool-girl
type: submodule-design
status: draft
title: GirlV06 角色表现
parent: tidepool-game
depends-on: [tidepool-player, tidepool-jiggle]
tags: [character]
---

# GirlV06 角色表现

## 职责

把玩家运动状态呈现为女孩的 Humanoid 动画、视觉朝向、肩部修形与双辫动态；保持原 FBX、蒙皮与源动画的来源可追溯。场景实例的主控覆盖与源 prefab 的独立预览用途分开。

## 所属规范与边界

- [tidepool-jump](../../../../../docs/superpowers/specs/2026-11-06-full-jump-sequence-design.md) 拥有完整跳跃时钟与实际起跳确认；其子节点 tidepool-moving-jump 拥有移动跳规则。
- [tidepool-hair](../../../../../docs/superpowers/specs/2026-11-06-girl-braid-dynamics-design.md) 拥有当前 Jiggle 适配、绑定和重置；旧自写弹簧不能同时写发骨。
- GirlShoulderCorrectives 负责肩部姿态修形，GirlPlayerAnimation 根据真实速度驱动走跑和视觉子对象转向；角色导入通过资源检查验证；泳池中的运行装配由角色 Play Mode 回归验证。

## 当前接入事实

ArmLab 使用 Player/GirlVisual；CharacterController 是碰撞代理，视觉网格不替代玩家胶囊。水体 rendererOverride 指向 Body，不使用隐藏胶囊计算角色可视水体交互。

当前动画桥关闭 Root Motion，读取玩家模块的实际速度，通过跳跃处理器请求冲量；实际锁定会被视为 carried，抑制舞蹈／空中切换。这里只描述现状，**长期世界位移驱动仍未决**，见 tidepool-goals。头发和四肢的骨骼运动并未被禁止。

带相应控制器参数时，T 在接地静止状态切换 Salsa，移动、起跳或被抓会终止；这是当前演示行为，不扩展为正式舞蹈系统或菜单需求。

## 澡堂站定瞄准与出水动作

按[螺旋澡堂站定喷水规范](../../Bathhouse/Spiral/SPEC.md#站定瞄准喷水)接入 `sources/mixamo/Shooting.fbx`。保留原文件，按既有 Mixamo Humanoid 流程选择 `mixamo.com` 有效片段，约 1.17 秒。在 GirlV06 的正面、侧面、肩后预览中检查脚滑、肩肘、手腕和发辫遮挡，从实际动作挑出保持姿势与发力帧。保持姿势从源动作采样，原片没有单独的静止瞄准段。

该动作关闭 Root Motion。Animator 负责身体和手臂的基础姿势，肩部修形继续由 GirlShoulderCorrectives 负责，发辫继续由当前 Jiggle 适配负责。动作时间触发喷水，水柱与命中反馈不写骨骼。玩家世界位置及碰撞继续由本轮场景的 CharacterController 路径处理，长期世界位移驱动仍待研究。

本轮预览定位为 30 FPS、35 帧，保持使用源第 4 帧，出水使用第 12 帧。独立的澡堂 Animator 层只接管上身，不使用源片的跨步站姿覆盖楼梯上的下肢表现。共享角色 Controller 仍是基础走跑跳的来源，修改其状态时需要核对澡堂 Controller 的对应基础层。

## 资产与验证

导入检查负责 Avatar、网格和运行组件依赖；集成回归负责真实运动；跳跃和发辫各有专项验证。安装／重建工具可能保存场景和控制器，不能当作只读检查。旧重建分支和旧回归断言不一定已跟上当前缩短的移动跳规则。

角色导入、装配、跳跃和发辫检查遵循[编辑器输出约定](../../Editor/SPEC.md)。本机命令与测试报告均在导入目录之外，避免打开工程就改变受版本控制的测试证据。

[PLAYER_INTEGRATION.md](PLAYER_INTEGRATION.md) 保留接入证据与旧实测，当前操作及验证方法见 [测试指南](../../../../../docs/testing.md)。
