# 挖宝会计 TreasureHunter

<p align="center">
  <img src="icon.png" width="128" alt="挖宝会计图标" />
</p>

<p align="center">
  FF14 国服卫月（Dalamud）原生挖宝统计插件 · 不开 ACT 也能完整统计<br/>
  当前版本：1.20.12.0
</p>

---

## 简介

**挖宝会计** 运行在 [卫月 / Dalamud CN](https://github.com/ottercorp/Dalamud) 框架下，监听游戏日志与物体表，自动统计挖宝数据：地图/魔纹/下底/分层掉落/选门路线/转盘层数/怪物与特殊怪，实时计算盈亏，支持分段结算与成果导出；开启 [鲶鱼精邮差 PostNamazu](https://github.com/Natsukage/PostNamazu) 后可将报表自动发送到小队。

## 核心功能

- **基础统计**：地图/绿图/魔纹/下底/神殿/系统金/交易工资，全自动识别，金币精确到个位
- **掉落统计**：特殊掉落物分层归属，Universalis 自动估值，手动单价可锁定
- **副本记录**：逐层记录怪物/特殊怪/战利品/选门/成败，层数按门坐标定位，出本保留最近 50 次（可折叠回看）
- **路线记录**：选门序列（左1/中2/右3 阿拉伯数字连写）、转盘层数、下底 boss
- **实时预测**：转盘召唤与开门结果网络包预测 + 观测站选门样本建议（Wilson 95% 置信下界推荐，密钥被拒时自动回退公开样本库）
- **盈亏计算**：收入 = 掉落估值 + 系统金；成本 = 工资 + 传送费 + 买图；悬停查看明细
- **分段结算**：快照保存与历史回看；报表过滤；CSV/TXT 导出
- **报表发送**：优先邮差 IPC → HTTP 代发 `/p`，不可用时回退默语 + 剪贴板
- **提醒**：roll 点/门发光/出洞计图，语句与频道可自定义
- **计时器**：手动开始/暂停
- **外观**：三套主题、八级文字调色、头像自定义、分辨率自适应、可拖拽悬浮球
- **掉线保护**：会话每 15 秒 + 退出时落盘，重启自动恢复

## 环境要求

- Windows + FF14 国服客户端 + [XIVLauncher CN](https://github.com/ottercorp/FFXIVQuickLauncher)
- 卫月 API 15（.NET 10）
- 可选：鲶鱼精邮差 PostNamazu（ACT 内，HTTP 监听，默认端口 2019）

## 安装

1. 游戏内 `/xlsettings` → 实验性 → 自定义插件仓库 → 添加：
   ```
   https://raw.githubusercontent.com/Fengy813/TreasureHunter/main/pluginmaster.json
   ```
2. `/xlplugins` → 可用插件 → 搜「挖宝会计」→ 安装

## 使用

| 命令 | 作用 |
|---|---|
| `/treasure` 或 `/th` | 展开面板 / 折叠为悬浮球 |
| `/treasure settings` | 打开设置 |
| `/treasure split` | 分段结算 |
| `/treasure send` | 生成报表（默语 + 剪贴板） |
| `/treasure reset` | 重置当前段 |
| 队聊 `挖宝查询` | 经邮差发送报表到小队 |

默语命令：`挖宝重置`、`地图+5`、`地图-2`、`招募内容：xxx`、`挖宝查询`。

悬浮球：单击展开，拖动移动，悬停滚轮调整大小；主窗口叉掉恢复悬浮球。

## 编译（开发者）

```powershell
$env:DALAMUD_HOME = "$env:APPDATA\XIVLauncherCN\addon\Hooks\dev"
cd TreasureHunter
dotnet build
```

> 前置：启动器至少运行过一次游戏，使 `%APPDATA%\XIVLauncherCN\addon\Hooks\dev\` 存在。

维护者发布：双击 `pack-release.bat` 编译并刷新 `dist/`，提交源码与 `dist/`、`icon.png`；`git tag vX.Y.Z && git push --tags` 触发 Release。

## 项目结构

```
├── pluginmaster.json          # 自定义仓库清单
├── icon.png                   # 安装器图标
├── dist/                      # 发布源（dll + json + Assets）
└── TreasureHunter/
    ├── TreasureHunter.csproj  # net10.0-windows / API15
    ├── TreasureHunter.json    # 卫月插件清单
    ├── Plugin.cs              # 入口：命令/窗口/事件/导出/发送
    ├── Configuration.cs       # 配置与分段快照
    ├── TreasureData.cs        # 统计引擎 + 副本采集状态机/交叉验证
    ├── LogParser.cs           # 聊天日志解析
    ├── MonsterDetector.cs     # 怪物感知
    ├── PacketObserver.cs      # ActorControl 只读观察
    ├── SiteApi.cs             # 观测站开放 API
    ├── ReportBuilder.cs       # 报表生成
    ├── PriceService.cs        # Universalis 市价
    ├── MainWindow.cs          # 主面板
    ├── SettingsWindow.cs      # 设置面板
    └── FloatBallWindow.cs     # 悬浮球
```

## 声明

- 本项目含 AI 辅助开发成分，按社区规范如实披露。
- 第三方插件存在被官方处罚的风险，使用后果自负；请遵守 Square Enix 用户协议与社区准则。
- 贴图素材版权归原作者所有，仅供个人学习使用。

## License

[MIT](LICENSE)
