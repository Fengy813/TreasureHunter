# 挖宝会计 TreasureHunter

<p align="center">
  <img src="icon.png" width="128" alt="挖宝会计图标" />
</p>

<p align="center">
  FF14 国服卫月（Dalamud）原生挖宝统计插件 · 不开 ACT 也能完整统计<br/>
  当前版本：2.0.0.0
</p>

---

## 简介

**挖宝会计** 运行在 [卫月 / Dalamud CN](https://github.com/ottercorp/Dalamud) 框架下，通过游戏物体表差集 + 函数 Hook 双通道感知怪物，基于精确系统消息/网络包的任务流状态机驱动层号与逐层记录，自动统计挖宝全流程数据；支持内置原生小队发送，也可通过 [鲶鱼精邮差 PostNamazu](https://github.com/Natsukage/PostNamazu) 代发。

## 核心功能

### 统计与记账
- **基础统计**：地图/绿图/魔纹/下底/神殿/系统金/面对面交易收付钱，全自动识别，金币精确到个位（系统金与交易收钱分账）
- **盈亏计算**：收入 = 掉落估值 + 系统金 + 交易收钱；成本 = 交易付钱 + 附加 + 传送费 + 买图；悬停查看明细
- **买图支出**：金币余额减少 + 悬停藏宝图物品自动记账（自动避开交易付钱/传送费重复计算）
- **掉落统计**：特殊掉落物分层归属，Universalis 自动估值，手动单价可锁定
- **分段结算**：快照保存与历史回看；报表过滤；CSV/TXT 导出

### 副本逐层记录
- **门图状态机**：精确系统消息「把手放到了门上」当帧记录选门方向（2 门按 X 排序为左/右，3 门为左/中/右）；「打开了通往第X区的大门」才结算并换层；闸区封锁/解除提示自动校正层号；失败只认强制传送，无开门事件不建下一层
- **盘图（神殿）状态机**：「启动了召唤魔法阵」+5 秒换层，HUD「第N/5召唤」校验目标层；进本 L0 不记录
- **逐层记录**：层 / 怪物 / 特殊怪 / 选门 / 结果 / 全站预测（API 可用时）；转盘召唤与开门结果按检测顺序从第 1 层往下填入；特殊怪按 ObjectId 去重不跨层重复；出本保留最近 50 次（可折叠回看）
- **开门结果**：优先使用网络包实时预测（成功/失败），未进动画无预测时按开门事件兜底判定
- **全站样本预测**：逐层按当前怪物组合（含特殊怪）查询观测站全站样本，显示 Wilson 95% 置信下界推荐门
- **宝箱推送**：开箱后自动推送下一层的全站样本选门预测
- **深层分裂继承**：G10 运河进入 G10_DEEP 深层时继承 map_index

### 实时预测
- **网络包预测**：转盘召唤结果（下级/中级/上级/特殊/召唤失败/召唤式变动，含 G18 对应召唤）与开门结果的网络包级实时预测（早于 UI 显示）；「转盘结束」不是召唤结果
- **观测站建议**：检测到「获得了宝物库的钥匙」且怪物清完后，按怪物组合查询全站样本，Wilson 置信下界排序推荐；每层选门前只播报一次；选门建议频道选小队但处于单人状态时自动改发默语
- **自动同步与缓存**：进图自动同步当前地图预测数据（密钥被拒时自动回退公开样本库），预测结果本地缓存，重载即用

### 发送与提醒
- **报表发送**：内置原生小队发送（默认）/ 邮差 IPC → HTTP 代发 / 仅剪贴板，三种后端可切换
- **提醒**：roll 点/门发光/出洞计图，语句与频道可自定义
- **选门骰子**：二选一/三选一，结果可发送至小队
- **小队协议字段**：上传体 `party_ids` 按当前队伍成员 Entity ID 实时采集（无队伍回退自己 ID，去重/大写/升序/最多 8 个）

### 界面与体验
- **外观**：三套主题、八级文字调色、头像自定义、分辨率自适应、可拖拽悬浮球（360°贴边隐藏，位置松手即保存，下次启动恢复到上次位置）
- **掉线保护**：会话每 15 秒 + 退出时落盘，重启自动恢复
- **过场保护**：进入副本动画时窗口状态自动保持，结束后恢复
- **计时器**：手动开始/暂停

### 开发者工具（可选）
- **包级观察**：ActorControl 只读 Hook，原始包落盘校准（需知情同意 + 版本闸门）
- **校准捕获**：物体差分落盘 object_capture.jsonl，用于离线分析
- **自检导出**：一键打包配置/队列/校准文件供排查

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

悬浮球：单击展开，拖动移动（位置自动记忆到下次启动），悬停滚轮调整大小，双击复位；主窗口叉掉恢复悬浮球。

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
    ├── TreasureData.cs        # 统计引擎 + 副本逐层记录状态机
    ├── LogParser.cs           # 精确系统消息 ID + 聊天日志解析
    ├── MonsterDetector.cs     # 双通道怪物感知（物体表差集 + 函数Hook）
    ├── TreasurePredictor.cs   # 网络包实时预测（转盘/开门）
    ├── PacketObserver.cs      # ActorControl 只读观察（校准用）
    ├── SiteApi.cs             # 观测站开放 API（推荐/缓存/公开回退，上传硬锁关闭）
    ├── GilTracker.cs          # 金币余额监控（买图支出）
    ├── ExportService.cs       # CSV/TXT/待传队列/自检导出
    ├── ReportBuilder.cs       # 报表生成
    ├── PriceService.cs        # Universalis 市价
    ├── MainWindow.cs          # 主面板
    ├── SettingsWindow.cs      # 设置面板
    ├── FloatBallWindow.cs     # 悬浮球（位置持久化）
    ├── AvatarUtil.cs          # 头像绘制与解析工具
    ├── Theme.cs               # 主题配色
    ├── UiUtil.cs              # ImGui 控件封装
    ├── NativeChat.cs          # 内置原生小队发送
    └── PostNamazuBridge.cs    # 鲶鱼精邮差 IPC/HTTP 桥接
```

## 声明

- 本项目含 AI 辅助开发成分，按社区规范如实披露。
- 第三方插件存在被官方处罚的风险，使用后果自负；请遵守 Square Enix 用户协议与社区准则。
- 贴图素材版权归原作者所有，仅供个人学习使用。

## License

[MIT](LICENSE)
