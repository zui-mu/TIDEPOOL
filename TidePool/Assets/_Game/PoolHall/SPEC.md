---
id: tidepool-hall-presentation
type: submodule-design
status: draft
title: 池厅灯光与渲染表现
parent: tidepool-game
depends-on: [tidepool-water-cycle]
tags: [presentation]
---

# 池厅灯光与渲染表现

## 职责

PoolHallLampRig 读取水流程的 Filling 时钟，驱动池厅灯色、亮度、环境光与焦散 cookie。表现层解释状态，不反向推进水位、触发抓取或控制玩家。

池厅资产集中放在 PoolHall，灯具编排由 Runtime 负责。Meshes、Materials、Textures、Shaders 与 Lighting 分别保存现用几何、表面、纹理、着色器和烘焙数据。Atmosphere 保留原有灯光与雾效的内部组织。旧 MonumentRenderPipeline 及未绑定的管线副本由整理前版本保留，现用渲染配置仍由 Assets/Settings 提供。

## 边界与验证

正式泳池场景保存灯具、材质和配置。修改全局渲染状态时须检查退出后的恢复；灯光过渡、渲染后端和焦散效果须在相应场景中实际观察。

具体美术参数是场景配置，不在本 Spec 复制；未单独确认的视觉风格不得从历史生成工具推断为新的设计要求。
