# 螺旋澡堂站定瞄准喷水实施计划

基线 `5b21aba62dfe7dd7b058ad1c325aee54a16c955c`，工作分支 `feat/bathhouse-water-jet`，使用原 Unity 工程和 `6000.6.7f1`。设计与验收条件见[澡堂 Spec](../../../TidePool/Assets/_Game/Bathhouse/Spiral/SPEC.md#站定瞄准喷水)及[角色 Spec](../../../TidePool/Assets/_Game/Characters/GirlV06/SPEC.md#澡堂站定瞄准与出水动作)。

## 动作接入

- [x] 用 GirlV06 Humanoid Avatar 预览 `Shooting.fbx` 的有效 take，保存动作全段的正面、侧面、肩后对照，记录长度、选定的保持姿势和发力帧。原 FBX 保持原路径，Unity 动画源放在 GirlV06 的编辑器导入目录。
- [x] 在澡堂专用的 Animator Controller 增加瞄准层，保持动作通过静止采样，单发使用同一动作源。退出时把输出交还基础层。

## 输入、镜头与射线

- [x] `BathhouseAimController` 使用 Input System 键鼠，向 `PlayerMovement` 占用运动输入，向 `CameraFollow` 占用瞄准机位。专项检查持键重进、发力前取消、暂停与换场释放。
- [x] `BathhouseWaterJet` 用相机中心射线算瞄点，从手前发射点再查最近物理阻挡。专项验证落空、目标命中和墙／台阶优先，验证动画时刻只出水一次。
- [x] `SpiralEyeWaterReaction` 挂在独立命中对象控制泪滴和声响。安装器给现有玩家、相机、踏步和指定悬眼绑定，重建正式场景和重装装饰时复用安装入口。

## 验证与交付

- [x] 在实际澡堂用 `BathhouseWaterJetCheck.RunBatch` 覆盖运动、镜头、出水、中断和重载。加 `-bathhouse-record` 可在 `TidePool/Logs/BathhouseWaterJet/Recording` 保存逐帧画面。
- [x] 复跑 `SpiralBathhousePathCheck.Run`、`BathhouseFlowCheck.RunBatch` 和当前基线已有的 `MainMenuLoginCheck.RunBatch`，数据库使用专用测试库。另用 `BathhouseWaterJetCheck.BuildWindowsBatch` 检查正式构建列表的 Windows x64 包。
- [x] 审查场景与 `.meta`，核对两份 FBX 的 LFS 对象和工作区备份。验证和 PR 草稿按仓库规定四段记录。
- [ ] 在功能分支上完成用户试玩验收。推送、开 PR 和远端合并各自确认授权。

在原工程的 `TidePool/Logs/BathhouseWaterJet` 留存实际测试和运行证据。共享设置、追视与质感样板仍在各自功能分支。喷水的通用 UI 拦截与暂停测试随本分支运行，真实设置面板和追视的联合回归随对应功能分支集成。
