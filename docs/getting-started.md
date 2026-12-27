# 第一次运行 TidePool

本文以 Windows 和 PowerShell 为例。只调试巨手或澡堂可以先跳过数据库配置。要检查登录、开场和换关，请从主菜单完整走一遍。

## 取回工程

安装 Git、Git LFS 和 Unity Hub。通过 Hub 安装并激活 [ProjectVersion.txt](../TidePool/ProjectSettings/ProjectVersion.txt) 指定的 Unity 编辑器，当前为 `6000.6.7f1`。运行仓库检查另需 Node.js 24。

```powershell
git lfs install
git clone https://github.com/zui-mu/TIDEPOOL.git
Set-Location TIDEPOOL
git lfs pull
git status -sb
```

在 Unity Hub 中添加仓库下的 `TidePool/`，等包解析和脚本编译结束。保留同级的 `sources/`，因为 [manifest.json](../TidePool/Packages/manifest.json) 通过相对路径使用其中的 JigglePhysics。遇到版本升级提示时先核对编辑器版本。

## 选择调试入口

打开 Project 窗口中的 `Assets/_Game/Scenes/`，双击目标场景，按 Play 后单击 Game 窗口取得输入焦点。各次调试先结束上一轮 Play。

| 场景 | 适合检查的内容 | 起点 |
| --- | --- | --- |
| `MainMenu.unity` | 注册、登录、账号管理、开场和完整流程 | 先完成下方数据库配置 |
| `PoolHall_ArmLab_01.unity` | 角色、水位、巨手抓取和换关 | 直接从泳池试跑 |
| `Bathhouse_Spiral_03.unity` | 眼珠、喷水、花洒伤害和结尾 | 直接从井底入口试跑 |

直接打开关卡会跳过登录和主菜单的镜头交接。验证这两项时回到 `MainMenu`。

## 配置本机 MySQL

准备独立的本机测试实例，确认它支持 TLS 1.2。以下示例使用主机端口 `3317`。若使用容器，请核对容器运行状态和映射到本机的端口。

1. 用管理员连接**测试实例**，执行下列 SQL。已有专用库时可直接选中它。

   ```sql
   CREATE DATABASE IF NOT EXISTS tidepool_demo CHARACTER SET utf8mb4;
   USE tidepool_demo;
   ```

2. 在同一连接执行 [schema.sql](../TidePool/Assets/Database/schema.sql)，确认已创建 `users` 表。在数据库管理工具中新建专用应用账号 `tidepool_app`，设置独立密码并要求 SSL。仅授予该库 `users` 表的 `SELECT`、`INSERT`、`UPDATE`、`DELETE`。账号的来源主机须匹配服务端看到的本机连接，容器映射时请核对实际来源。游戏不使用管理员账号。
3. 在 Windows 文件资源管理器的地址栏输入 `%LOCALAPPDATA%`，创建或打开 `TidePool` 文件夹。在里面创建 `mysql.json`，将[账号模块的空凭据模板](../TidePool/Assets/_Game/Accounts/SPEC.md#环境与验收)复制进去。填写实际端口、库名、应用账号和密码，保存为 UTF-8。请确认文件没有额外的 `.txt` 后缀。
4. 用应用账号连接同一实例并选择 `tidepool_demo`，运行下列查询。第一条应返回当前连接的加密套件，第二条应能读取记录数，空库返回零。

   ```sql
   SHOW SESSION STATUS LIKE 'Ssl_cipher';
   SELECT COUNT(*) FROM users;
   ```

数据库应用账号用于游戏连接 MySQL。玩家账号通过游戏里的 **Create account** 注册，使用单独的测试密码。请勿将两者的密码发进 Issue、PR 或日志。

### 本地回归与环境文件

在仓库根目录运行以下命令生成个人配置，已有文件会保留。

```powershell
if (!(Test-Path -LiteralPath .env.local)) { Copy-Item -LiteralPath .env.example -Destination .env.local }
```

在 `.env.local` 的 `UNITY_EDITOR` 填实际的 `Unity.exe` 绝对路径，例如 `C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe`。默认配置下留空 `TIDEPOOL_MYSQL_CONFIG`，自定义时填仓库外 JSON 的绝对路径。数据库密码只存在本机 JSON 中。

`node --env-file=.env.local` 会把变量提供给它启动的进程。手动从 Hub 打开的 Editor 不会自动读取该文件。[账号存储代码](../TidePool/Assets/_Game/Accounts/Runtime/MySqlUserStore.cs) 优先读取**当前进程**的 `TIDEPOOL_MYSQL_CONFIG`，为空才使用上面的默认路径。

## 手动验收

1. **登录**。创建未使用过的测试用户名，使用 3–32 个英文字母、数字或下划线，填写昵称和至少 8 位的测试密码。成功后重新输入密码并点 **Log in**。确认等待画面切到可移动的第三人称视角。具体表单见[主菜单](../TidePool/Assets/_Game/MainMenu/SPEC.md)。
2. **泳池**。检查巨手抓起、扣血、放下和恢复移动。靠近控制点按 E 排水，拾取池底信件并合上，在水涨满前通过巨手右下方门洞。错过时间可按 R 复位。详见[水位与信件](../TidePool/Assets/_Game/WaterCycle/SPEC.md)。
3. **澡堂**。踏上楼梯并站稳，按 Q 瞄准，左键命中随动眼。确认眼球转身、落泪，重复命中不增加计数。按 Esc 退出瞄准。读完顶层信件，确认镜头进入提示区后出现文字，从平台跃下到井底检查眨眼和结尾。详见[井底澡堂](../TidePool/Assets/_Game/Bathhouse/Spiral/SPEC.md)。

提交前按[测试指南](testing.md)选择对应检查。Unity 批处理会占用工程，部分专项检查会模拟输入或写入测试账号，请使用独立检出和专用测试库。GitHub Actions 运行仓库规则，不验证实际游戏画面。

## 常见问题

| 现象 | 首先检查 |
| --- | --- |
| 找不到 JigglePhysics，模型导入失败 | 在仓库根核对 `sources/JigglePhysics/package.json`，重新执行 `git lfs pull`，再看 Console 首个错误。 |
| 直接进泳池，没有登录页 | 退出 Play，打开 `MainMenu.unity` 再启动。 |
| 登录提示本机数据库不可用 | 核对 JSON 路径和端口，用应用账号复查 TLS 与表权限。默认端口可在 PowerShell 中用 `Test-NetConnection 127.0.0.1 -Port 3317` 检查 TCP 连通性。 |
| Q 没有反应 | 在螺旋楼梯上站稳，先关闭信件和设置。井底和顶端平台只允许漫游。 |
| 没听到开发者试听的歌曲 | 新检出默认使用合成环境音。检查 Settings 中的音量和静音，参见[声音来源](third-party.md#声音与美术)。 |

开始修改前阅读[协作指南](../CONTRIBUTING.md)，按[模块索引](README.md)找到相关规范。复现问题时记录 `git rev-parse --short HEAD`、场景、Unity 版本、操作顺序和首条异常，分享前遮去个人路径及账号信息。
