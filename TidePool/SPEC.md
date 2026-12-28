---
id: tidepool-unity
type: module-design
status: draft
title: Unity 工程与依赖装配
parent: tidepool-architecture
depends-on: [tidepool-jiggle]
tags: [unity, integration]
---

# Unity 工程与依赖装配

## 职责

本目录才是 Unity Hub 应打开的工程；仓库根还包含文档和必须随克隆保留的本地依赖。版本以 `ProjectSettings/ProjectVersion.txt` 为准，当前为 **6000.6.7f1**。第一方场景装配由 [tidepool-game](Assets/_Game/SPEC.md) 管理。

## 导入与运行边界

- `Assets/`、`Packages/`、`ProjectSettings/` 以及资产 `.meta` 是工程源。Library、Temp、Logs、UserSettings 是本机产物。历史场景与旧生成工具保留在[归档](../docs/archive/README.md)或指定的 Git 提交中，不导入当前 Assets。
- 编辑器会用 LF 写回项目审计、Shader Graph、构建场景列表和 URP 全局设置。根目录的 [Git 属性表](../.gitattributes) 按路径指定这四份 YAML 文件以 LF 检出，避免首次导入和运行时产生无内容差异的改动。其他 `.asset` 仍按实际格式管理。
- 只在独立检出中按需导入水包的 `Samples~/Demos`。正式工程保留 `Assets/WebGpuWater` 中的项目材质和配置。清理前后逐场景比较递归依赖的 GUID，并复测资源按路径加载的编辑器工具。
- 模板默认场景保留在 `Assets/_Game/Scenes/PoolHall_ArmLab_01.unity`，方便在编辑器单独调试首关。正式构建列表依次为 `MainMenu`（0）、`PoolHall_ArmLab_01`（1）、`Bathhouse_Spiral_03`（2）。参见[主菜单](Assets/_Game/MainMenu/SPEC.md)和[第一方场景规范](Assets/_Game/SPEC.md#泳池通往井底澡堂)。
- 项目使用 URP 和新版 Input System。当前第一方直接读 `Keyboard.current`／`Mouse.current`；不能假定 `InputSystem_Actions.inputactions` 已接管所有输入，也不能仅凭存在多人相关依赖就宣称支持联网。
- UPM 声明看 manifest，解析结果看 lock，两者版本字段可能不同；更新依赖时应核对 Unity 实际解析，不根据文档数字擅自降级内置包。

## 实际依赖关系

[tidepool-game](Assets/_Game/SPEC.md) 消费 [tidepool-water-package](Packages/com.abstractocclusion.webgpuwater/SPEC.md) 和 [tidepool-jiggle](../sources/JigglePhysics/SPEC.md)。水包在本目录嵌入；Jiggle 由 `file:../../sources/JigglePhysics` 引用，单独复制 TidePool 文件夹不足以恢复它。

水包保持 embedded／项目相对路径，不替换为某台机器的下载缓存绝对路径。第一方 Runtime 不依赖 UnityEditor；编辑器工具仅在 Editor 目录运行。

## Windows 离线分享版

离线版沿用课程版的 Windows x64 平台、图标、启动画面、三个场景顺序和全屏配置。由独立的本地构建入口只为本次播放器编译指定 `TIDEPOOL_OFFLINE`，不修改全局编译符号、课程配置、数据库或 CI。离线入口见[主菜单规范](Assets/_Game/MainMenu/SPEC.md#离线主菜单)。仅使用内置环境音，不附带本机试听曲目、登录配置、账号数据、开发调试文件或数据库服务。

交付完整运行目录的 ZIP。将它解压到独立位置，在未提供可用数据库配置时启动，检查设置、进入首关、返回主菜单及退出。课程版仍需通过原登录验收。

## Windows 课程交付

课程发行使用 Windows x64、Mono、Direct3D 11 和现有 PC 画质，通过主菜单进入三个正式场景。发布构建关闭 Development Build、调试器及自动 Profiler 连接，保留 Player 日志，以 LZ4HC 压缩 Unity 数据后交付完整输出目录。产品、署名和包版本依次为 `TidePool`、`ZuiMu`、`1.1.0`。可执行文件图标使用用户确认的横版封面正中 1:1 裁切，保留完整 `TIDEPOOL` 字标和下方机械爪主体，各尺寸均由同一裁切缩放。首开以桌面原生分辨率无边框全屏，切回窗口可调整大小。课程包单实例运行，失焦时暂停 Player 更新。

双击可执行文件后的启动等待阶段，使用 Unity 原生启动画面显示 TidePool 的横版封面，关闭 Unity 标志、叠色、模糊和缩放动画。封面沿用蓝灰泳池、巨手和远处粉色螺旋澡堂的美术方向，画面的标题和主体保留常见屏幕比例的裁切余量。封面保留约两秒的最短展示，首场景加载完成后过渡到登录界面，无需另加场景或点击操作。

演示机保留[本机 MySQL 登录](Assets/_Game/Accounts/SPEC.md#环境与验收)，配置模板与建表 SQL 随说明交付，应用凭据由演示机单独配置。默认课程包使用内置环境音，构建前把本机自选音乐移出 Unity 导入范围。用户本次指定的本机配乐版沿用 Windows 课程配置，构建时将《能指链条》放入[音乐加载位置](Assets/_Game/MainMenu/SPEC.md#共用设置)，单独输出带配乐的包。临时导入的音乐及其 `.meta` 不纳入版本库。

## 验证边界

Unity 通过 GUID 定位资产。静态检查应在当前提交的 `TidePool/Assets` 中拒绝两个 `.meta` 复用同一个顶层 GUID。包内可选样例和未导入的历史归档单独管理。该检查不代替 Unity 递归依赖验证。

Unity 版本、包解析、场景导入与 Play 检查是不同检查。没有实际启动对应编辑器时，只能报告静态核对。操作入口见 [测试指南](../docs/testing.md)；历史报告不能代替当前编译、场景和画面验证。

GitHub Actions 在推送和面向主分支的 PR 上使用 Node.js 24 运行仓库规则和静态检查。检查覆盖分支命名、PR 四段正文、差异格式、资产与元数据配对、Git LFS 指针、启用场景的路径与 GUID，以及 Jiggle Physics 本地包路径与包名。CI 也检查仓库根的环境模板和误提交的本机环境文件。CI 无需 Unity 编辑器、许可证或数据库，不打包、不上传构建产物、不部署。

仓库根的 `.env.example` 只列出留空的 `UNITY_EDITOR` 和可选的 `TIDEPOOL_MYSQL_CONFIG`。本机复制为 Git 忽略的 `.env.local` 后填入路径，由本地验证命令显式加载。数据库凭据保存在工程外的[本机 JSON](Assets/_Game/Accounts/SPEC.md#环境与验收)。

Unity 验证在本地独立检出中使用工程指定版本，涵盖导入、编译、巨手数学断言和正式场景 Play Mode 回归。角色覆盖走跑、跳跃与碰撞，水位覆盖排水、拾信、涨水及 R 键复位。以本次运行的退出状态和结果为依据，并保留失败日志供审查。
