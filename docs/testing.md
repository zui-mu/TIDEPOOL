# 检查与验证指南

## GitHub Actions

推送及面向 `main` 的 PR 会运行 `Repository rules`，PR 编辑正文也会重新检查。PR 校验 GitHub 生成的试合并结果。线上只运行仓库规则和静态检查，验证范围见 [Unity 工程 Spec](../TidePool/SPEC.md#验证边界)。

遇到 `Duplicate Unity GUID` 时，先核对报错中两个资产的来源。移动资产要保留原来的 `.meta`。需要独立副本时，在 Unity 的 Project 窗口中复制，再检查场景和预制体引用。不要给已被引用的资产批量重建 GUID。

## 本地验证

在仓库根使用 Node.js 24 运行与 GitHub Actions 相同的仓库检查。分支名请替换为实际名称。核对 PR 正文时加 `--body-file <正文文件>`。

```sh
node --test scripts/ci/check-repository.test.mjs
node scripts/ci/check-repository.mjs --base origin/main --head HEAD --branch ci/check-workflow
```

### Unity 回归

在独立检出中拉齐 Git LFS 资源，关闭该副本的 Unity 编辑器。将仓库根的 [`.env.example`](../.env.example) 复制为 `.env.local`，把 `UNITY_EDITOR` 填成符合 [ProjectVersion.txt](../TidePool/ProjectSettings/ProjectVersion.txt) 的已激活编辑器绝对路径。已有进程环境变量优先于文件里的值。所有命令在仓库根执行。

**基础检查共 4 项**，覆盖资源导入与编译、巨手数学、角色移动和水位。使用可用的图形设备运行。

```sh
node --env-file=.env.local scripts/ci/run-unity.mjs
```

**完整玩法检查共 14 项**，包括上述 4 项。先按[账号模块说明](../TidePool/Assets/_Game/Accounts/SPEC.md#环境与验收)准备本机专用 MySQL 测试库。使用非默认配置时，在 `.env.local` 中将 `TIDEPOOL_MYSQL_CONFIG` 指向项目外的配置 JSON。登录检查会创建、修改和删除以 `qa_` 开头的随机账号，意外中断时可能留下本次测试账号。不要对正式用户库运行这项检查。

```sh
node --env-file=.env.local scripts/ci/run-unity.mjs --gameplay
```

| 追加的检查 | 日志名（省略 `.log`） | 核对内容 |
| --- | --- | --- |
| 主菜单 | `login` | 注册、登录、账号管理和首关交接 |
| 设置 | `settings-data`、`settings-panel`、`settings-flow` | 设置数据、预制件、暂停与跨场景恢复 |
| 巨手和关卡切换 | `grab`、`transition` | 抓取、受伤、重生、门洞和切关 |
| 螺旋澡堂 | `stairs`、`gaze`、`steam`、`jet` | 台阶通行、眼珠追视、淋水伤害、射击和结尾 |

每次运行将日志和本次生成的 JSON 副本保存在 `TidePool/Logs/ci/run-*/`。查看进程退出码和每项 `PASS` 或 `FAIL`，按输出路径定位日志。导入失败会中止后续检查。脚本核对 Unity 退出码、成功标记或新报告，并核验角色导入版本、编译结果和玩家测试场景。编辑器工作目录中已有的通过报告不能代替本轮结果。两种模式都不会打包。

水位回归在正式池厅模拟 E 排水和拾信、Esc 结束阅读、R 复位，长时间的水位变化通过游戏已有的推进方法加速。角色动作、碰撞、读取信件期间的水位变化和输入响应由 Play Mode 验证。

批处理运行期间临时关闭编辑器的启动搜索索引，以避免新检出中空索引干扰 Play 回归；结束时恢复本地搜索设置。

## 先区分检查的含义

静态文档／源码核对、Unity 编译、确定性数学、真实 Play、画面检查和课程批量评测是不同层次。历史 PASS 只证明对应版本；报告须记录场景、编辑器、配置、运行入口与失败，不能只写“全部通过”。

## 运行前后

1. 使用 ProjectVersion 指定的 Unity 打开整个仓库中的 TidePool 工程，拉齐 LFS 与本地 Jiggle 依赖，等待编译结束。
2. 先保存或另存用户场景，确保没有另一轮测试运行。回归期间不要手动操作角色。编辑器域加载时会在 `TidePool/Logs/Editor/` 中更新本机状态文件。
3. 核对是检查、测试还是安装／保存命令；`Tools > Girl V06 > 5`、`11` 等安装入口可能改场景／资源，不能当作只读验证。
4. 完成后退出 Play，检查 Console、报告、场景 dirty 状态与 git diff；不要自动保存测试临时对象。

## Windows 离线分享版

只在 Windows 上手动运行。先按上文准备独立检出与 `.env.local`，在仓库根使用 PowerShell。使用一个尚不存在的项目外输出目录。离线测试无需账号库，课程版仍按下方登录回归单独验收。

```powershell
$editor = node --env-file=.env.local -e "console.log(process.env.UNITY_EDITOR)"
$project = (Resolve-Path -LiteralPath TidePool).Path
New-Item -ItemType Directory -Force -Path "$project/Logs" | Out-Null
& $editor -batchmode -projectPath $project -tidePoolOffline -executeMethod OfflineMenuCheck.RunBatch -logFile "$project/Logs/offline-check.log" | Out-Null
if ($LASTEXITCODE -or !(Select-String -Quiet -LiteralPath "$project/Logs/offline-check.log" -Pattern 'OFFLINE MENU PASS')) { throw 'Offline menu check failed' }
$env:TIDEPOOL_OFFLINE_OUTPUT = Join-Path (Split-Path -Parent $PWD.Path) 'TidePool-Offline-Windows-x64'
& $editor -batchmode -quit -buildTarget Win64 -projectPath $project -executeMethod OfflineWindowsBuild.Run -logFile "$project/Logs/offline-build.log" | Out-Null
if ($LASTEXITCODE) { throw 'Offline build failed' }
```

确认三个按钮均可点击，Play 后钢框在镜头移向玩家之前消失。进泳池后从设置返回主菜单，再次点 Play 应能重新开始。检查退出按钮能关闭播放器。

按[交付规范](../TidePool/SPEC.md#windows-离线分享版)收集运行文件、使用说明和第三方许可。排除调试目录、数据库配置和本机曲目。将 ZIP 解压到另一个目录，使用无效的 `TIDEPOOL_MYSQL_CONFIG` 路径测试离线入口。保留构建和运行日志在压缩包之外。

## 巨手

- `Tools > GiantHand > Run Math Checks`，入口 `TidePool.GiantHand.Editor.GiantHandMathChecks.Run`：FK、腕掌、目标、锁拥有权、等长圆弧及驱动的部分断言，结果在 Console。
- ArmLab 还需人工检查完整捏取、抬升、下降、释放，以及玩家走开、五指失败、碰撞阻挡、引用丢失、禁用／重置后的锁恢复。

现数学检查不覆盖 CCD、完整网格净空、非等长、全周期异常或 1000 个随机样本。统一研究指标与对照要求由 tidepool-gianthand 管理。

## 本机编辑器输出

[通用编辑器工具](../TidePool/Assets/_Game/Editor/SPEC.md)及角色工具将报告和请求存放在 `TidePool/Logs/Editor/`。下面的子目录均相对此路径。各工作目录首次使用时自动创建，Git 忽略这些输出。需要保存的证据请另行备份。

| 子目录 | 用途 |
| --- | --- |
| `Diagnostics/`、`PoolHall/` | 编辑器健康状态、池厅快照与游戏预览 |
| `character_validation/`、`character_integration/` | 角色资源和运行报告、安装前备份 |
| `JumpSequenceVerification/` | 跳跃请求、状态、逐帧记录和采样 |
| `GirlHairDynamics/`、`GirlJiggle/` | 发辫采集、验证请求和状态 |

编辑器会自动读取请求文件。不要从历史归档或旧版 `Development/`、`Temp/` 复制 `command.txt`、`check-import.request`、`request.txt` 或 `request.json`。部分指令会安装组件、保存场景或进入 Play。日常检查优先使用上面的命令或相应菜单。

## 角色与动画

- `Tools > Girl V06 > 4 - Check project assets` 检查 Avatar、网格、动画和运行组件，输出 `character_validation/project-import-check.json`。
- `6 - Test integrated player` 在真实场景验证走跑、阻挡、跳跃、重置和镜头，输出 `character_integration/runtime-report.json`。
- `7 - Test full jump sequence`、`8 - Capture full jump sequence`、`9 - Test moving jumps` 的专项报告为 `character_integration/jump-sequence-regression.json`。
- `10 - Test braid dynamics` 检查旧自写弹簧核心。`12 - Capture and verify braid dynamics` 进行实际角色采集并支持 Jiggle，报告为 `character_integration/hair-dynamics-report.json`。
- Jiggle 专属工具轮询 `GirlJiggle/request.txt` 的 check／install／test／save，并在同目录生成 `report.json`。

旧移动跳回归仍可能要求按输入分类、全程锁定类型或完整 frame 50 恢复，与本轮确认的速度分类／接地重判／缩短区间不同。记录失败及冲突，不能为了交付文档而改测试掩盖它。

[历史 Jiggle 快照](archive/backups/2026-11-07-jiggle-snapshot.md) 的 14/15 通过含身体代理净空失败；旧自写弹簧的通过记录不能替代它，也不能宣称现头发没有穿插。

## 批处理入口

以下方法已存在；从仓库根执行，`UNITY_EDITOR` 设为目标版本的实际可执行文件。输出放在忽略的 `TidePool/Logs/`。**Play 型测试由 RunBatch 自己在完成后退出，不加 `-quit`；不要随意加 `-nographics` 绕开需要真实图形环境的检查。**

```sh
mkdir -p TidePool/Logs
"$UNITY_EDITOR" -batchmode -projectPath "$PWD/TidePool" \
  -executeMethod GirlV06ProjectImportCheck.RunBatch \
  -logFile "$PWD/TidePool/Logs/import-check.log"
```

替换 executeMethod 可运行 `GirlPlayerIntegrationTest.RunBatch` 或 `GirlJumpSequenceRegression.RunBatch`，日志也分别命名。这些方法自行管理退出码；如长时间无结果，检查日志，不无限重复启动多个编辑器。

`BathhouseFlowCheck.RunBatch` 进入 Play，验证首关门前的旧干区已停用、门洞在非涨水阶段保持关闭，并从首关拾信后实际走入 `Bathhouse_Spiral_03`。使用图形设备运行，测试完成后自行退出。

`SpiralBathhousePathCheck.Run` 打开已保存的第二关，检查粉砖圆井的碰撞、台阶至顶端平台的路线、花洒与装饰。通过 `-executeMethod SpiralBathhousePathCheck.Run -quit` 调用。`BuildPreviewAndRun` 会重新生成并保存场景，验证已保存的版本使用 `Run`。

`SpiralBathhouseSteamCheck.RunBatch` 加载第二关验证花洒独立延迟、持续出水、贴砖水膜、台阶水滴落到井底、水汽随高度变化、直喷或径流与追视共同扣血，以及血量耗尽后的入口重生。`BathhouseWaterJetCheck.RunBatch` 键鼠实跑瞄准、命中、英文计数、障碍遮挡和设置交接。结局检查实际相机触发后字幕从稀疏变为叠加、十三颗悬眼追视角色与坠落路径、字幕随落地眨眼收起，以及睁眼后所有悬眼注视仰视镜头。两项 Play 检查均自管理退出。

巨手同步检查也可由 `-executeMethod TidePool.GiantHand.Editor.GiantHandMathChecks.Run` 调用；该方法只抛断言／写日志，没有同类 Play 完成退出协议，自动化调用需单独检查日志和退出行为，不能混用上述测试的通过判据。

`TidePool.GiantHand.Editor.GiantHandGrabFeedbackCheck.RunBatch` 打开正式泳池场景并自行退出。检查已保存的抓取节奏、抓中音效绑定，以及场景内单爪触碰、搬运暂停、伤害去重、致命抓取动作和入口重生。伸手途中把角色移入门槛后，检查收回、血量及移动锁。`GiantHandGrabFeedbackAuthoring.ApplyBatch` 是场景绑定入口，会保存场景，回归使用 `RunBatch`。

## 主菜单与账号

在编辑器和 Windows 独立包分别从主菜单进入。用课程测试账号完成注册、重复注册和密码错误检查，再从独立账号管理入口验证查询、改昵称和删号。临时断开数据库以验证错误提示和重试。普通登录成功后确认退水和镜头运动结束时进入可操作的第三人称状态。确认构建列表顺序并实跑上文的泳池到井底澡堂检查。请用专用测试库，保留退出状态和证据。连接器测试、完整视觉和跨关设置验收按[主菜单规范](../TidePool/Assets/_Game/MainMenu/SPEC.md)与[账号规范](../TidePool/Assets/_Game/Accounts/SPEC.md)记录。

本机账号库就绪后，指定版本的 Unity 执行 `-executeMethod MainMenuLoginCheck.RunBatch`，由回归自行退出。检查真实泳池预载、三维表单射线、暂定水位、账号流程、自动退水和同一场景与相机的控制权交接。此命令会在专用库写入并删除测试账号。

## 水包与水流程

包有确定性 PlayMode 程序集 `AbstractOcclusion.WebGpuWater.Tests`，当前项目 manifest 没有 testables，不能声称该程序集必然已在 Test Runner 出现。先核对发现情况；修改 testables 属依赖配置变更，不在本次文档操作中顺手添加。

确定性套件不覆盖全部 GPU、异步回读、URP 画面或输入样例。旧 WaterSplashRange 使用旧 Input API，在当前新版输入设置下有兼容风险；包样例与第一方主场景分开验证。

用 `PoolWaterCycleRegression.RunBatch` 在正式泳池验证排水、拾信、涨水及 R 重置，并在水位变化的连续帧检查斜体正文和不透明纸面。跨关测试使用上文的 `BathhouseFlowCheck.RunBatch`。旧池厅变体的水位、灯光和相机测试结果保存在 `docs/archive/TidePool/Development/` 供历史对照。

## 文档、图与 Git 规则

- Spec 结构：可用时运行 spec_validate，检查重复 id、悬空链接与 parent 环；再检查根节点子树是否覆盖索引列出的节点。
- Markdown：检查此次新增／修订文档的相对链接和锚点，链接到历史资料不等于采纳其设计。
- `git diff --check`：检查空白错误，注意未跟踪新文件也应纳入文档核对。
- `git check-ignore -v --no-index <路径>`：测试缓存、通信文件被忽略；同时测试场景、meta、manifest、Spec、报告、sources 和历史基线不被误忽略。
- `git check-attr filter text -- <路径>`：验证 LFS 与文本边界；不把所有 `.asset` 强制文本或 LFS。
- 对照 CONTRIBUTING 的分支正则测试正／反例；Git ref 合法和符合仓库命名规范不是同一检查。
- 核对新导入文档 `.meta` 配对／GUID，以及最终改动范围；无脚本／场景改动不代表已做 Unity 编译验证。
