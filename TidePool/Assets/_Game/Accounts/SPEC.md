---
id: tidepool-accounts
type: submodule-design
status: draft
title: 本机课程账号与 MySQL
parent: tidepool-game
tags: [accounts, mysql, course]
---

# 本机课程账号与 MySQL

## 职责与数据

支持 Windows 课程演示的登录、注册与账号增删改查。账号服务拥有输入校验、进程内登录态和数据库结果到可显示状态的映射。菜单通过账号服务调用这些操作。数据存储访问本机 MySQL，表定义在 [schema.sql](../../Database/schema.sql)。用户表包含标识、唯一登录名、昵称、密码哈希和创建时间。用户名重复由数据库唯一约束判定。

数据库读写使用参数化命令，Unity 使用仅获课程表所需权限的账号。修改和删除按当前登录用户的 ID 定位，删除再次验证密码。数据库确认成功后清理登录态。用户密码采用带独立随机盐的 PBKDF2-SHA256，玩家输入的密码不在客户端持久化，也不写入日志。

## 环境与验收

应用账号凭据从工程目录外的本机配置读取。连接只允许回环地址，Windows Unity 使用 TLS 1.2。连接配置缺失、连接失败、超时、用户名重复和登录失败应得到可理解的反馈，请求结束后允许重试。账号状态只在进程内保留，关闭应用后需要重新登录。

本机设置使用 `%LOCALAPPDATA%/TidePool/mysql.json`，也可把 `TIDEPOOL_MYSQL_CONFIG` 指向另一个本地 JSON 文件。下面是无凭据模板。

```json
{
  "host": "127.0.0.1",
  "port": 3317,
  "database": "tidepool_demo",
  "user": "tidepool_app",
  "password": ""
}
```

由数据库管理员先在专用库执行 `schema.sql`，给应用账号授予 `users` 表的 SELECT、INSERT、UPDATE 和 DELETE，并要求 TLS。MySQL 重新启动后，应用可以直接重试。如果使用本机专用便携实例，用其 `mysqld.exe --defaults-file=<本机实例配置路径>` 启动，配置文件与数据应保存在工程之外。

在课程使用的 Unity 编辑器和 Windows 独立可执行程序中分别验证真实连接、注册、登录、读取、更新和删除，并检查断库后的界面恢复。连接器具体版本及其依赖以实际兼容性验证记录为准。
