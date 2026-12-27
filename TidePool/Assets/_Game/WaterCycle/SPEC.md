---
id: tidepool-water-cycle
type: submodule-design
status: draft
title: 水位与信件流程
parent: tidepool-game
depends-on: [tidepool-player, tidepool-water-package]
tags: [water, interaction]
---

# 水位与信件流程

## 职责与现状

Runtime 集中存放水位、开关、湿度、信件和相机保护脚本。Materials、Shaders 存放配套表现资源。池厅灯光仍由 PoolHall 读取当前状态。

PoolWaterCycle 拥有场景的水位流程，不重写外部水包的波浪模拟。当前状态为 Pool → Draining → Empty → Filling → Flooded：靠近控制点按 E 开始排水；Empty 后拾取信件触发回水／上涨，不是再按一次 E 切换。

巨手造成的致命抓取在释放角色后复用同一个关卡重置。水位、信件和下渗效果恢复初始，玩家回首次进入泳池的位置与朝向；血量和受击反馈由[巨手玩法](../../../../docs/superpowers/specs/2026-11-02-gianthand-layered-ik-design.md#抓取编排与玩家边界)拥有。

## 对外表面与边界

TryInteract、BeginFloodFromLetter、ResetSequence 和 CurrentPhase／Elapsed／WaterHeight 是流程表面。UnityEvent 为扩展点，不表示已有监听者；其他系统读取状态不应各自改写流程阶段。

PoolLetterPickup 处理拾取、阅读和临时暂停玩家／相机。只有玩家可自由移动且游戏输入可用时才拾取，巨手搬运、瞄准或设置持有输入时保留原控制权和水位阶段。关闭信件时恢复原 enabled 状态，阅读时水位仍推进。重置先清玩家运动再复位出生位置。

展开后的信纸使用独立屏幕画布和不透明底纸，正文在水位继续变化时保持可读。拾取提示仍跟随角色距离，读信时暂停背景的水位操作提示。

[澡堂入口信件](../Bathhouse/Spiral/SPEC.md#入口信件)复用信封和阅读版式，通过本关角色引用触发独立的拾取与阅读。

CeilingSeepage 按流程产生滴水并调用水包 AddRipple；FloodSurfaceState、FloodAtmosphere 负责湿润与氛围表现，不决定抓取成功或移动算法。正式泳池门外停用旧的方形干区，水、滴水和常规相机连续经过门前。干区相机保护只在启用了干区的场景内修正镜头与显隐。

## 参数与验证限制

首关以菜单方式加载时，水位可由专属呈现入口定住并退回原开局，雨滴和氛围读取独立的呈现强度。该入口持有水面写入权，暂停正常水位推进和 E/R 操作，信件及门洞仍依据真实玩法状态。交接时用现有重置恢复开局，再释放输入。

水位高度取自正式泳池的场景配置；验证使用该场景的水位目标值与时长。当前流程通过移动 waterFrame 改变水位。

`PoolWaterCycleRegression.RunBatch` 在正式泳池验证排水、拾信、涨水及 R 重置。
