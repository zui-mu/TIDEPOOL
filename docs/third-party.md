# 代码与资源来源

本页索引仓库中能核对的来源、使用位置和待补信息。它不为项目增加统一许可。第三方原文以对应文件为准，来源管理规则见 [sources 规范](../sources/SPEC.md)。

## 代码与依赖

| 内容 | 在项目中的作用 | 核对依据 |
| --- | --- | --- |
| TidePool 第一方实现 | `Assets/_Game` 下的登录、角色控制、巨手算法、关卡编排和编辑器工具等 | [架构](../architecture.md)与[模块索引](README.md)。第一方目录中也有第三方文件，例如下面的数据库驱动。自研代码对外授权范围待项目维护者确认。 |
| Unity 和 UPM 包 | 编辑器、URP、Input System、uGUI 等 | [Unity 版本](../TidePool/ProjectSettings/ProjectVersion.txt)、[依赖声明](../TidePool/Packages/manifest.json)、[实际解析版本](../TidePool/Packages/packages-lock.json)。各包条款随其来源核对。 |
| AbstractOcclusion.WebGpuWater | 嵌入式水体包，包含本地适配 | [MIT 原文](../TidePool/Packages/com.abstractocclusion.webgpuwater/LICENSE.md)列出 Evan Wallace 和 Abstract Occlusion。[包级说明](../TidePool/Packages/com.abstractocclusion.webgpuwater/SPEC.md)记录了兼容修改、输入路由和纹理重建限制。 |
| JigglePhysics | 角色发辫的本地 UPM 依赖 | [MIT 原文](../sources/JigglePhysics/LICENSE)、[v16.0.1 归档校验值和补丁](../sources/JigglePhysics/TIDEPOOL-PATCHES.md)。上游下载地址和完整差异仍待核实。 |
| MySqlConnector | `Accounts/Plugins/MySqlConnector.dll` | [版本、NuGet 来源与 SHA-256](../TidePool/Assets/_Game/Accounts/Plugins/README.md)、[MIT 原文](../TidePool/Assets/_Game/Accounts/Plugins/MySqlConnector.LICENSE.txt)。本机 MySQL 服务需另行配置。 |

## 模型与动画

- **角色和动作**。运行资产见 [GirlV06](../TidePool/Assets/_Game/Characters/GirlV06/SPEC.md)。[Mixamo 清单](../sources/mixamo/download_manifest.json)记录了 Y Bot、待机、行走、跑步四个原件。条目中的候选目录编号尚未核实。其他动作如跳跃、射击和舞蹈，以及角色模型本身，需要分别确认原件来源和可分享范围。不要将这份清单外推到全部 FBX。
- **跨骨架测试**。[Unity 样例记录](../sources/unity-official-tests/source.json)指定了来源仓库、提交和 `DefaultMale_Humanoid.fbx` 的测试用途。见 [Unity Companion License 说明](../sources/unity-official-tests/LICENSE.md)。
- **澡堂五金**。[Blender 生成脚本](../sources/Bathhouse/build_hardware.py)的输出目标是 `Assets/_Game/Bathhouse/Models/BathhouseHardware.fbx`。重新导出前核对模型、比例和场景绑定，避免无关重写。
- **巨手、墙眼和环境**。场景挂载和生成脚本能说明资源如何使用。原始美术工程、网格和纹理的来源及对外授权需另行记录。

## 声音与美术

| 项目 | 现有记录与缺口 |
| --- | --- |
| 巨手扣合声 | `Audio/GiantHand/GiantHand_GripImpact.ogg` 与 `sources/audio/gianthand/kenney-impact-sounds/impactMetal_heavy_000.ogg` 内容一致。Kenney 的 Impact Sounds 1.0 附有 [CC0 说明](../sources/audio/gianthand/kenney-impact-sounds/License.txt)。 |
| 玩家脚步、起跳、落地及水声 | `Assets/_Game/Audio/Player/` 下的 WAV 需要补充来源和许可记录，不能沿用巨手音效的许可。 |
| 环境音与本机试听 | [合成代码](../TidePool/Assets/_Game/Settings/Runtime/GameSettingsAudioSynth.cs)生成环境音和按键音。本机可选试听曲目通过忽略目录单独配置。提交或分发前检查工程中实际包含的音频，单独核实曲目使用范围。 |
| 启动图、图标和界面 | `MainMenu/Art/` 保存启动图、字标和 Windows 图标，`Settings/Art/` 保存齿轮。处理方式见 [Windows 课程交付](../TidePool/SPEC.md#windows-课程交付)。原画来源和许可范围待补。 |

## 添加或替换资源

随 PR 提供作者、来源链接或接收记录、版本或日期、原文件校验值、许可文本位置、项目内路径和修改摘要。区分源文件共享与成品内使用的范围，未核清的项目明确列出。不要提交购买凭证、私有下载链接或本机密钥。涉及 Unity 资产的改动同时核对 [LFS 和 .meta](../CONTRIBUTING.md#unity-资产与-git-lfs)。
