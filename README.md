# 挖宝会计 TreasureHunter

<p align="center">
  <img src="icon.png" width="128" alt="挖宝会计图标" />
</p>

<p align="center">
  FF14 国服卫月（Dalamud）原生挖宝统计插件 · FF14 原生风格 UI · 可折叠悬浮球<br/>
  当前版本：1.8.0.0
</p>

---

## 简介

**挖宝会计** 运行在 [卫月 / Dalamud CN](https://github.com/ottercorp/Dalamud) 框架下，监听游戏聊天日志自动统计挖宝数据：地图/魔纹/下底/分层掉落/选门路线/转盘层数/额外怪，实时计算盈亏，支持分段结算、成果导出，并可通过 **鲶鱼精邮差 PostNamazu** 把整合版报表自动发送到小队。

不开 ACT 也能完整统计；开启邮差后获得自动喊话能力。

## 功能一览

| 模块 | 说明 |
|---|---|
| 基础统计 | 地图数 / 绿图数 / 魔纹(出洞)数 / 下底数 / 神殿数 / 系统金 / 交易工资，全部由聊天日志自动识别，金币精确到个位 |
| 掉落统计 | 只统计水晶晶簇、金币与物品模块配置的特殊掉落物；分层归属；细分开关；列表可下滑；Universalis 自动估值；**市场价/手动单价/加工资分列、按地图版本折叠分组、估价可锁定手动编辑** |
| 路线记录 | 各层选门序列（含终区 `X`）、深层运河序列、转盘层数（下/中/上/变动/特）、选门/转盘下底 boss 识别、额外怪(洋葱/宝团/大象)成功/失败 |
| 工资模块 | 总开关 + 人数/每人每图工资/附加成本 + 反推计算器；关闭时成本按交易记录工资计算 |
| 支出记录 | 传送费日志自动记录 + 手动补录；买图手动录入且**记忆上次输入**；**买图自动记录开关**（仅wiki白名单地图，金额取市价或手动地图单价）；全部纳入成本与报表 |
| 盈亏计算 | 收入 = 掉落估值 + 系统金；成本 = 工资支出 + 物品加工资 + 传送费 + 买图 (+附加)；悬停查看明细 |
| 分段结算 | 一键分段保存快照，历史回看（上限 10,000,000）；**历史一键重置（二次确认）** |
| 额外怪修正 | 按"每个魔纹"结算洋葱/宝团/大象成败，修复跨魔纹串计与未进洞误计失败 |
| 报表过滤 | 「报表只输出特殊掉落物」勾选；CSV 增加额外怪六列 |
| 事件日志 | 上限 2000 条环形裁剪；历史页折叠查看（滚动显示最近 200 条） |
| 安全重置 | 重置二次确认弹窗，可选重置前自动导出 CSV |
| 成果导出 | 分段历史 CSV（UTF8 BOM，Excel 直开）、当前报表 TXT、一键打开导出目录 |
| 报表发送 | 整合版报表（含工资支出/传送费/买图）；优先邮差 IPC → HTTP 代发 `/p`；不可用时回退默语+剪贴板 |
| 提醒 | roll 点提醒、门发光提醒、出洞计图默语 |
| 手动命令 | 默语 `挖宝重置`、`地图+N/-N/*N/N`、`招募内容：xxx`、`挖宝查询` |
| 界面 | 三主题（原生/工业风/像素风）**仅改配色**；主操作置顶；支出折叠收纳；五分页（总览/掉落/路线/历史/预测）；窗口可拖拽拉伸；**全部输入框宽度随内容自适应** |
| 头像自定义 | 文件选择对话框或路径指定图片，悬浮球与主面板横幅共用，可恢复默认；**方形/任意比例上传自动圆形适配（中心裁剪防拉伸）** |
| 文字颜色分级 | 标题/正文/次级/盈利/亏损/信息/警示/横幅 八级自由调色，可一键恢复主题默认 |
| 物品排版 | 两行式（名称+市价 / 手动+加工资+锁+版本+删），按内容自动间距，列表支持横向滚动 |
| 分辨率适配 | 按屏幕高度自动缩放布局与字体；可改手动整体缩放 0.75–2.0、基础字号 0.8–1.6 |
| 悬浮球 | 单击展开、拖动移动、滚轮调大小、双击回默认位置、靠边自动吸附；**悬停显示盈亏金额**；主窗口叉掉自动恢复悬浮球 |
| 新手引导 | 首次打开 4 步气泡引导（含计时/预测/自动记录等新功能），可跳过；设置→模块可重看（按钮宽度随字数自适应） |
| 耗时计时 | 手动开始/暂停开关，暂停期间不计入耗时 |
| 选门骰子 | 左/右二选一、左/中/右三选一；结果自动发小队；响应队聊/默语「选门」「选门3」关键词；保留最近10次 |
| 选门样本库 | 只记录选门图(G8/G10/G12/G14/G17/绿图)：点选实际选的门(左/中/右)，成败由聊天自动判定；本地持久化+层×门成功率统计 |
| 线上样本库 | 可选配置服务器后上传本地样本、拉取**所有使用者**聚合统计；附 Cloudflare Worker 服务端(server/) |
| 特殊掉落物 | 物品栏每物品「特」勾选；主界面掉落页特殊掉落物卡片展示；报表过滤同源 |
| 输入体验 | 全部输入框宽度随内容自适应且预留步进按钮空间，最小宽度加大，不再截字 |

## 环境要求

- Windows + FF14 国服客户端 + [XIVLauncher CN（蓝月/卫月启动器）](https://github.com/ottercorp/FFXIVQuickLauncher)
- 卫月 API 15（.NET 10）
- 编译：[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- 可选：[鲶鱼精邮差 PostNamazu](https://github.com/Natsukage/PostNamazu)（运行于 ACT 内，开启 HTTP 监听，默认端口 2019）

## 安装（仅在线仓库一种方式）

1. 游戏内 `/xlsettings` → 实验性 → 自定义插件仓库 → 添加：
   ```
   https://raw.githubusercontent.com/Fengy813/TreasureHunter/main/pluginmaster.json
   ```
2. `/xlplugins` → 可用插件 → 搜「挖宝会计」→ 安装 → 完成

> 若 raw.githubusercontent 连不上，把 URL 前缀换成你可用的 GitHub 加速镜像即可。
> 当前分发包为仓库根目录 `TreasureHunter.zip`（raw 直链，首次发布前的过渡方案）。
> 建立首个 Release（推 tag 触发 CI）后，可把 pluginmaster 下载链切回 `releases/latest/download/TreasureHunter.zip` 以避开 raw 缓存。

## 使用

| 命令 | 作用 |
|---|---|
| `/treasure` 或 `/th` | 展开面板 / 折叠为悬浮球 |
| `/treasure settings` | 设置（外观 / 物品 / 工资 / 模块 / 发送） |
| `/treasure split` | 分段结算 |
| `/treasure send` | 生成报表（默语 + 剪贴板） |
| `/treasure reset` | 重置当前段 |
| 队聊 `挖宝查询` | 经邮差自动发送报表到小队 |

默语（/e）命令：`挖宝重置`、`手动重置`、`金币重置`、`地图+5`、`地图-2`、`地图*3`、`地图50`、`招募内容：xxx`、`挖宝查询`。

悬浮球：单击展开面板，按住拖动移动，悬停滚轮调整大小。
主窗口标题栏叉掉 → 恢复悬浮球；设置窗口标题栏叉掉 → 直接关闭。

### 邮差连接

设置 → 发送 页可切换模式（自动 / 仅IPC / 仅HTTP / 仅剪贴板）、改端口、点「测试连接」。
桥接顺序：Dalamud IPC 探测 → 回环 `POST http://127.0.0.1:{端口}/command` → 回退默语+剪贴板。
使用自动发送时请保持邮差及其 HTTP 监听开启；未开启时自动回退，不会丢报表。

### 外观与适配

设置 → 外观 页：自定义头像（选择文件/应用/恢复默认+预览）、分辨率自动适配开关、手动整体缩放、字体自动调整开关、基础字号、配色预览。

## 编译（开发者）

```powershell
# 国服 dev 目录与国际服不同，必要时用环境变量指定：
$env:DALAMUD_HOME = "$env:APPDATA\XIVLauncherCN\addon\Hooks\dev"

cd TreasureHunter
dotnet build
```

> 前置：启动器至少运行过一次游戏，使 `%APPDATA%\XIVLauncherCN\addon\Hooks\dev\` 存在。

维护者发布更新：
1. 双击 `pack-release.bat`（编译 + 刷新 `dist/` 与 `icon.png`）
2. 提交 `dist/`、`icon.png` 及源码改动
3. 过渡期：同时提交根目录 `TreasureHunter.zip`（pack-release 后手动压缩 dist 或沿用现有包），玩家即可安装
4. `git tag v1.6.0 && git push --tags` → GitHub Actions 自动打包 `dist/` 发布 Release；之后可将下载链切回 Releases
> 无 git 时也可网页操作：上传改动后在 Releases 页手动新建 release 并上传 zip（资产名必须为 TreasureHunter.zip）。
> 网页上传提示：拖**单个文件**最稳；拖文件夹后务必确认仓库中子文件齐全。

## 项目结构

```
├── pack-release.bat           # 维护者：编译+刷新分发文件
├── pluginmaster.json          # 自定义仓库清单
├── icon.png                   # 安装器图标（根目录单文件）
├── dist/                      # CI 发布源（dll+json+Assets）
├── .github/workflows/release.yml  # tag 触发自动发布
└── TreasureHunter/
    ├── TreasureHunter.csproj  # net10.0-windows / API15 引用
    ├── TreasureHunter.json    # 卫月插件清单
    ├── Plugin.cs              # 入口：命令/窗口/事件/导出/发送
    ├── Configuration.cs       # 配置与分段快照模型
    ├── TreasureData.cs        # 统计引擎
    ├── LogParser.cs           # 聊天日志正则状态机
    ├── ReportBuilder.cs       # 整合版报表生成
    ├── PostNamazuBridge.cs    # 邮差 IPC/HTTP 桥接
    ├── SampleLib.cs           # 选门样本库(本地+线上)
    ├── PriceService.cs        # Universalis 市价服务
    ├── Theme.cs               # FF14 原生主题调色板
    ├── MainWindow.cs          # 主面板（四分页）
    ├── SettingsWindow.cs      # 设置面板（五分页）
    ├── FloatBallWindow.cs     # 可拖拽/缩放悬浮球
    └── Assets/                # 内置图标与悬浮球贴图（嵌入DLL）
```

## 线上样本库部署（可选）

1. 安装 [wrangler](https://developers.cloudflare.com/workers/wrangler/) 并登录 Cloudflare
2. `cd server && wrangler kv namespace create SAMPLES` → 把返回 id 填入 `wrangler.toml`
3. `wrangler deploy` → 得到 `https://treasure-samples.<你的子域>.workers.dev`
4. 游戏内 设置→模块→线上样本库 填该地址；勾选自动上传或手动「上传本地样本」
5. 所有配置同一地址的使用者共享聚合统计（`/stats`）

> 不部署则样本库仅本地统计，功能不受影响。

## 声明

- 本项目含 AI 辅助开发成分，按社区规范如实披露。
- 第三方插件存在被官方处罚的风险，使用后果自负；请遵守 Square Enix 用户协议与社区准则。
- 贴图素材版权归原作者所有，仅供个人学习使用；商用或再分发前请自行确认授权。

## License

[MIT](LICENSE)
