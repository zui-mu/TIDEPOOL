---
id: tidepool-editor
type: submodule-design
status: draft
title: 编辑器装配与验证工具
parent: tidepool-game
references: [tidepool-gianthand, tidepool-girl, tidepool-water-cycle]
tags: [editor, verification]
---

# 编辑器装配与验证工具

## 职责

本目录维护通用预览、正式关卡回归和开发输出定位。井底澡堂的场景装配工具归 `Bathhouse/Spiral/Editor`。角色和巨手的专属 Editor 工具由各自模块维护；所有工具均不是运行时依赖。

通用预览和角色编辑器工具通过 `TidePoolDevelopmentPaths.Folder` 在 `TidePool/Logs/Editor/` 下创建本地工作目录。每种工具在自己的目录中读写请求、状态、预览与报告。Unity 导入和运行时不会读取历史报告。批处理套件从工作目录收集本轮新写入的报告，按次保存在 `TidePool/Logs/ci/run-*/`。

## 执行边界

部分工具在 `InitializeOnLoad` 时开始轮询请求文件并写入状态。请求可能安装组件或保存场景。旧版 `Development/` 和 `Temp/` 下的请求不迁移、不执行。不要把旧请求复制到新的工作目录，也不要把本机命令文件提交给协作者。

Park → Expanded → Dream → WaterCycle → Monument 的历史生成链及其专用编辑器入口随五张场景退役。通用预览与正式关卡回归仍可从当前工程执行。运行会保存场景的装配命令前，应先保存用户工作，完成后核对场景和资产差异。

## 验证与已知偏差

真实 Play 测试会进入运行、模拟输入、产生临时对象／报告；不能同时手动控制角色。异步 RunBatch 的退出由测试自己管理；具体可运行命令和输出见 [测试指南](../../../../docs/testing.md)。

本地验证脚本默认执行导入、数学、角色和水位四项。显式传入 `--gameplay` 时追加十项主菜单、设置、巨手和两关流程检查，其中登录检查会创建和删除专用测试库的临时账号。批处理同时检查进程退出码与本次运行的成功标记或新生成的报告。GitHub Actions 仍只执行仓库规则检查。

正式水流程回归以拾信触发上涨为准。角色重建分支和旧移动跳回归也可能保存／验证旧规则；发现与现行设计不符的断言时记录差异。

历史结果和迁移资料在仓库的 `docs/archive/TidePool/Development/` 中按原路径保留。历史快照里的绝对路径只描述当时的环境。需要长期留存的新报告应单独审核后归档，避免引入本机路径、临时指令和敏感配置。
