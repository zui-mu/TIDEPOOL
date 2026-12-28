# TidePool

TidePool 是一款 Unity 第三人称探索游戏，也是研究骨骼 FK、IK 和 Shape IK 的课程工程。玩家登录后进入巨手泳池，排水、拾信，在水位上涨时穿过门洞，再沿螺旋澡堂的台阶向上探索。

**[第一次运行](docs/getting-started.md) · [模块导航](docs/README.md) · [提交改动](CONTRIBUTING.md) · [测试指南](docs/testing.md) · [资源来源](docs/third-party.md)**

## 从哪里开始

| 任务 | 代码入口 | 验证路径 |
| --- | --- | --- |
| 登录、注册和菜单交接 | [MainMenu](TidePool/Assets/_Game/MainMenu/Runtime)、[Accounts](TidePool/Assets/_Game/Accounts/Runtime) | 主菜单连接本机 MySQL |
| 排水、拾信和躲避抓取 | [WaterCycle](TidePool/Assets/_Game/WaterCycle/Runtime)、[GiantHand](TidePool/Assets/_Game/GiantHand)、[PoolHall](TidePool/Assets/_Game/PoolHall) | 首关抓取、重生与门洞切换 |
| 眼球、喷水和结局 | [Bathhouse](TidePool/Assets/_Game/Bathhouse/Spiral/Runtime) | 澡堂开花洒、瞄准、命中、落地 |
| 移动、镜头与动画 | [Player](TidePool/Assets/_Game/Player/Runtime)、[Characters](TidePool/Assets/_Game/Characters/GirlV06) | 两关走跑跳、转镜头和控制权恢复 |
| 场景路径和设置 | [Core](TidePool/Assets/_Game/Core/Runtime)、[Settings](TidePool/Assets/_Game/Settings/Runtime) | 读信、瞄准、暂停与返回登录 |

研究目标见[目标与需求](goal-and-requirements.md)，模块边界见[系统架构](architecture.md)。各模块 Spec 仍为待审阅的草案。使用代理时请先读 [AGENTS.md](AGENTS.md)。

## 只想试玩

拿到 Windows x64 **离线版 ZIP** 后，先完整解压，再双击解压目录中的 `TidePool.exe`，点 **Play** 进入泳池。保留同目录的 `TidePool_Data`、运行库与其他文件。无需安装 Unity、Docker 或 MySQL。关卡中按 Esc 打开设置，选择 **Back to menu** 返回主菜单。

工程默认保留课程版登录。离线版制作与验证步骤见[测试指南](docs/testing.md#windows-离线分享版)。

## 克隆与打开

需要 Git、Git LFS 和 Unity Hub。编辑器版本以 [ProjectVersion.txt](TidePool/ProjectSettings/ProjectVersion.txt) 为准，当前 **6000.6.7f1**。

```sh
git lfs install
git clone https://github.com/zui-mu/TIDEPOOL.git
cd TIDEPOOL
git lfs pull
```

1. Unity Hub 添加仓库内的 **`TidePool/`**，不是仓库根目录。
2. 等待 Unity 恢复包并重新生成 Library；不要把旧电脑的 Library 当作迁移必需品。
3. 从 `Assets/_Game/Scenes/MainMenu.unity` 启动完整流程。登录前按[账号模块说明](TidePool/Assets/_Game/Accounts/SPEC.md#环境与验收)配置本机 MySQL。单独调试关卡可打开同目录的 `PoolHall_ArmLab_01.unity` 或 `Bathhouse_Spiral_03.unity`。
4. 先核对 Console，再进入 Play。巨手数学检查入口见[测试指南](docs/testing.md#巨手)。

必须克隆**整个仓库**：`sources/JigglePhysics` 是运行时本地 UPM 依赖。水包嵌入在 `TidePool/Packages/com.abstractocclusion.webgpuwater`，保持项目相对路径；不要换成 Asset Store 下载缓存或旧电脑的绝对路径。

## 当前演示操作

ArmLab 的当前输入直接使用新版 Input System：

- WASD 移动，左 Shift 跑步，Space 跳跃。
- 按住鼠标右键转相机，滚轮缩放。
- 靠近控制点按 E 排水，池底拾取信件后触发上涨；阅读界面按其提示操作。
- 拾信后，在水位涨满前进入巨手右下方的门洞，沿通廊绕过尽头的挡墙，右转进入井底澡堂。
- R 重置水位演示及玩家位置。
- T 在接地静止且控制器支持时切换 Salsa；移动／跳跃／被抓会终止。
- 巨手主动伸手或合爪时，任一爪尖碰到角色就会抓起她并扣 25 点血。血量归零后，等巨手松手便回到首关入口，水位和信件也一起复位。

井底澡堂使用相同的移动和跑步键。站稳在台阶上，按 Q 瞄准、左键喷水，按 Esc 或 Q 退出瞄准。被花洒或径流淋到且被未命中的眼珠盯住时会掉血，归零会在本关入口重生。浴室里可按 E 阅读入口和顶层信件。合上顶层信后，漫游相机进入平台区域会触发英文提示和悬眼注视，从延长的平台跳下、落到井底进入结尾。结尾仍可按 Esc 打开设置并返回登录。

在课程演示机上也要单独准备本机 MySQL、应用账号和配置文件。工程内可选的本地配乐未入库，从 Git 取回的工程使用内置循环环境音。分发带第三方曲目的包前应确认曲目的使用与分发许可。

准备 Windows 课程包时，在 `File → Build Profiles` 中选择 `TidePool Windows Course`。确认使用全局正式场景列表、`ZuiMu / TidePool` 版本 `1.1.0`，以及工程的 [Windows 交付设置](TidePool/SPEC.md#windows-课程交付)。先检查 `Assets/_Game/Settings/Resources/TidePoolSettings` 中没有本地试听曲目，再将构建输出保存到仓库外的新版本目录。交付时保留 `.exe` 和同目录的全部运行文件，并随附账号部署说明。

角色当前移动跳已缩短准备／恢复，头发采用 Jiggle。更精确的行为与研究完成范围请读对应 Spec，不能仅凭演示能运行就认定课程要求已全部达成。

## 仓库边界

- `TidePool/Assets/`：Unity 运行资产、场景与第一方脚本；资产和 `.meta` 一起维护。
- `TidePool/Packages/`、`TidePool/ProjectSettings/`：包源码／解析清单及工程设置。
- `sources/`：原始资源和来源；其中 JigglePhysics 是正式本地依赖。
- `docs/`、根目标／架构文档、各模块 `SPEC.md`：设计、协作与验证说明。
- [docs/archive/](docs/archive/README.md) 集中保留早期实验、备份与开发证据。只在回溯历史时查看。

编辑器报告写入 `TidePool/Logs/Editor/`，批处理日志写入 `TidePool/Logs/ci/`。这两个目录和 `.env.local` 仅在本机使用。新成员可按[上手指南](docs/getting-started.md)配置独立的 MySQL 测试库。

## 检查与保存

在 Unity 中可运行 `Tools > GiantHand > Run Math Checks` 或 `Tools > Girl V06 > 4 - Check project assets`。其他菜单可能进入 Play、模拟输入或保存场景，先阅读 [测试指南](docs/testing.md)，不要把安装菜单当成只读检查。

在独立检出中完成环境配置后，可运行完整玩法检查。它会在本机测试库创建和删除临时玩家。GitHub Actions 只做仓库检查。

```sh
node --env-file=.env.local scripts/ci/run-unity.mjs --gameplay
```

提交前检查改动范围。

```sh
git status --short
git diff --check
git diff --stat
# 确认 Unity 保存完毕，再按实际范围添加文件
git add <本次修改的文件或目录>
git commit -m "docs: describe the documentation change"
```

功能／修复使用对应提交类型，不直接照抄 docs 示例。分支必须采用 `<类型>/<小写英文短横线描述>`；禁止 `codex/`、`claude/`、`Claude/` 等代理／模型名前缀，完整规则见 [贡献指南](CONTRIBUTING.md#分支命名)。

## 换电脑与排障

- 资源若只有 LFS 指针文本，先运行 `git lfs pull`；丢失 `.meta` 会破坏 GUID 引用，不能靠重新导入随意重建。
- 水包和 Jiggle 带有 Unity 6.6 兼容补丁，更新依赖时先阅读各自 Spec 与补丁记录，不能用原包覆盖本地修改。
- 如果编辑器显示 `Untitled` 空场景，在 Project 窗口双击 `Assets/_Game/Scenes/PoolHall_ArmLab_01.unity` 即可打开泳池首关。
- 在 x64 Windows 上遇到 Bee `HostPlatform architecture detection failure []`，检查**系统级** `PROCESSOR_ARCHITECTURE=AMD64`；项目 `.env.local` 不替代 Machine scope。不要在其他架构的机器上照抄这个值。
- 历史 PASS 不是当前复验；已知课程缺口、头发净空失败和旧回归偏差见 [测试指南](docs/testing.md)。

## 来源与许可

本仓库包含第三方资产与包，各自许可证／来源记录继续适用，见 [sources](sources/README.md) 和各包目录。本文件不为整个项目新增统一开源许可。AI 辅助与学生独立验证的边界见研究 Spec。
