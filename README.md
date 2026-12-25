[README.md](https://github.com/user-attachments/files/36848466/README.md)
# 挖宝会计 TreasureHunter

<p align="center">
  <img src="TreasureHunter/Assets/icon.png" width="128" alt="挖宝会计图标" />
</p>

<p align="center">
  FF14 国服卫月（Dalamud）原生挖宝统计插件 · 二次元粉彩 UI · 可折叠悬浮球<br/>
  功能模块对齐 ACT 触发器《挖宝会计(分离版) v7.50.6》
</p>

---

## 简介

**挖宝会计** 是一个运行在 [卫月 / Dalamud CN](https://github.com/ottercorp/Dalamud) 框架下的 FF14 国服插件，把 ACT 高级触发器版「挖宝会计」的核心能力搬进游戏内悬浮面板：监听聊天日志自动统计挖宝数据、实时计算盈亏、分段结算、生成整合版报表，并支持经 **鲶鱼精邮差 PostNamazu** 自动发送到小队。

不需要开 ACT 也能统计；开了 ACT + 邮差则能自动喊话汇报。

## 功能一览

| 模块 | 说明 |
|---|---|
| 基础统计 | 地图数 / 绿图数 / 魔纹(出洞)数 / 下底数 / 神殿数 / 系统金 / 交易工资，全部由聊天日志自动识别 |
| 分层掉落 | G8 / G10 / G12 / G14 / G15 / G17 / G18 / 绿图 分层归属物品计数，单价与加工资可配置 |
| 转盘层数 | 下/小梦、中/中梦、上/大梦、变动、特/奇梦 自动计数 |
| 选门路线 | 各层选门序列记录（含终区 `X`）、深层运河序列、选门/转盘下底 boss 识别 |
| 额外怪 | 洋葱 / 宝团 / 大象 成功/失败统计 |
| 重置类 | 进招募 / 自开招募 / 加小队自动重置（同队长不重复重置）；默语 `挖宝重置` 手动重置 |
| 盈亏计算 | 工资/图钱/附加成本/物品加工资 → 收入、成本、盈亏实时显示 |
| 分段结算 | 一键分段保存快照，历史回看（最多 50 段） |
| 成果导出 | 分段历史导出 CSV（UTF8 BOM，Excel 直开）、当前报表导出 TXT |
| 报表发送 | 整合版报表格式；优先经邮差 IPC / HTTP 代发 `/p`，不可用时回退默语+剪贴板 |
| 提醒 | roll 点提醒、门发光提醒、出洞计图默语 |
| 手动命令 | 默语 `地图+N / 地图-N / 地图*N / 地图N`、`招募内容：xxx`、`挖宝查询` |
| UI | 樱花粉×薰衣草紫渐变横幅、圆角卡片、胶囊徽章、四分页（总览/掉落/路线/历史） |
| 悬浮球 | 圆形头像悬浮球：单击展开、按住拖动、滚轮调大小（48–160px） |

## 环境要求

- Windows + FF14 国服客户端 + [XIVLauncher CN（蓝月/卫月启动器）](https://github.com/ottercorp/FFXIVQuickLauncher)
- 卫月 API 15（.NET 10）
- 编译：[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- 可选：ACT 整合版 + [鲶鱼精邮差 PostNamazu](https://github.com/Natsukage/PostNamazu)（开启 HTTP 监听，默认端口 2019），用于自动小队发送

## 编译

```powershell
# 国服 dev 目录与国际服不同，必要时用环境变量指定：
$env:DALAMUD_HOME = "$env:APPDATA\XIVLauncherCN\addon\Hooks\dev"

cd TreasureHunter
dotnet build
```

或直接双击仓库根目录的 `build.bat`（编译 + 自动部署到卫月 devPlugins）。

> 前置：启动器至少运行过一次游戏，使 `%APPDATA%\XIVLauncherCN\addon\Hooks\dev\` 存在。

## 安装（一键）

**方式 A：卫月仓库安装（推荐，玩家最省事）**
1. 游戏内 `/xlsettings` → 实验性 → 自定义插件仓库 → 添加：
   ```
   https://raw.githubusercontent.com/Fengy813/TreasureHunter/main/pluginmaster.json
   ```
2. `/xlplugins` → 可用插件 → 搜「挖宝会计」→ 安装 → 完成
> 若 raw.githubusercontent 连不上，把 URL 前缀换成你可用的 GitHub 加速镜像即可。

**方式 B：双击一键安装**
下载 [Release 包](../../releases) 解压，双击 `一键安装.bat` → 自动识别国服/国际服启动器并复制到 devPlugins → 重启游戏。

**方式 C：手动复制（兜底）**
把 `TreasureHunter.dll`、`TreasureHunter.json`、`Assets\` 复制到：
```
%APPDATA%\XIVLauncherCN\devPlugins\TreasureHunter\
```
重启游戏即自动加载。

维护者更新发布：双击 `pack-release.bat`（编译+打 Release 包+刷新 `dist/latest.zip`），把 `dist/latest.zip` 提交到仓库即完成更新推送。

## 使用

| 命令 | 作用 |
|---|---|
| `/treasure` 或 `/th` | 展开面板 / 折叠为悬浮球 |
| `/treasure settings` | 设置（工资 / 物品价格 / 模块开关 / 发送方式） |
| `/treasure split` | 分段结算 |
| `/treasure send` | 生成报表（默语 + 剪贴板） |
| `/treasure reset` | 重置当前段 |
| 队聊 `挖宝查询` | 经邮差自动发送报表到小队 |

悬浮球：单击展开面板，按住拖动移动，悬停滚轮调整大小。

### 邮差连接

设置 → 发送 页可切换模式（自动 / 仅IPC / 仅HTTP / 仅剪贴板）、改端口、点「测试连接」。
桥接顺序：Dalamud IPC 探测 → 回环 `POST http://127.0.0.1:{端口}/command` → 回退默语+剪贴板。
玩的时候请保持 ACT 与邮差 HTTP 监听开启；未开启时自动回退，不会丢报表。

## 项目结构

```
├── build.bat                  # 一键编译+部署（自用）
├── pack-release.bat           # 一键编译+打发布包+刷新dist（维护者）
├── 一键安装.bat                # 玩家双击安装（随Release包分发）
├── pluginmaster.json          # 自定义仓库清单
├── dist/latest.zip            # 仓库分发包
└── TreasureHunter/
    ├── TreasureHunter.csproj  # net10.0-windows / API15 引用
    ├── TreasureHunter.json    # 卫月插件清单
    ├── Plugin.cs              # 入口：命令/窗口/事件/导出/发送
    ├── Configuration.cs       # 配置与分段快照模型
    ├── TreasureData.cs        # 统计引擎（对齐XML变量语义）
    ├── LogParser.cs           # 聊天日志正则状态机
    ├── ReportBuilder.cs       # 整合版报表生成
    ├── PostNamazuBridge.cs    # 邮差 IPC/HTTP 桥接
    ├── MainWindow.cs          # 粉彩主面板（四分页）
    ├── SettingsWindow.cs      # 设置面板
    ├── FloatBallWindow.cs     # 可拖拽/缩放悬浮球
    └── Assets/                # 图标与悬浮球贴图（嵌入DLL）
```

## 声明

- 本项目含 AI 辅助开发成分，按社区规范如实披露。
- 第三方插件存在被官方处罚的风险，使用后果自负；请遵守 Square Enix 用户协议与社区准则。
- 贴图素材版权归原作者所有，仅供个人学习使用；商用或再分发前请自行确认授权。
- 与 ACT 版《挖宝会计》无隶属关系，仅为功能对齐的独立实现。

## License

[MIT](LICENSE)
