# 原始资源与来源记录

sources/ 位于仓库根目录，保存原始资源与来源。通常 Unity 运行资产放在 TidePool/Assets；**JigglePhysics 是本地 UPM 运行依赖例外，不能删除或整体忽略 sources/**。来源与维护边界见 [SPEC.md](SPEC.md)。

- [Mixamo 清单](mixamo/download_manifest.json)记录 Y Bot、待机、行走、跑步四份原件的校验值。其他动作需单独核对。
- [Unity 官方样例](unity-official-tests/source.json)保留跨骨架验证所用的来源提交和文件名。
- [JigglePhysics](JigglePhysics/SPEC.md) 是本地 UPM 包。请同时保留原件 `JigglePhysics-v16.0.1.zip` 和[补丁记录](JigglePhysics/TIDEPOOL-PATCHES.md)。
- [澡堂五金生成脚本](Bathhouse/build_hardware.py)和[巨手音效说明](audio/gianthand/kenney-impact-sounds/License.txt)分别记录相关制作与来源信息。

当前角色和动画见 [GirlV06](../TidePool/Assets/_Game/Characters/GirlV06/SPEC.md)。旧 `GirlV06_MixamoValidation.unity` 场景已退役，请从[正式泳池](../docs/getting-started.md#选择调试入口)检查角色运动。测试入口见[测试指南](../docs/testing.md)，第三方许可和待核实项见[来源清单](../docs/third-party.md)。
