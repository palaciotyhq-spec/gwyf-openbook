<div align="center">

# ♠ OpenBook · 开卷考

**《Gamble With Your Friends》非官方 BepInEx 插件 + 本地实时预测网页面板**

下注之前，答案已在手边。

[![License: MIT](https://img.shields.io/badge/License-MIT-c9a15a.svg)](LICENSE)
[![Platform: Windows x64](https://img.shields.io/badge/Platform-Windows%20x64-3f8cff.svg)](#环境要求)
[![BepInEx 5](https://img.shields.io/badge/BepInEx-5.4.23.5%20x64-27c281.svg)](#快速开始)

</div>

> ⚠️ 非官方、爱好者项目。仓库只包含作者自写的插件与网页代码，**不包含**游戏本体、反编译源码或第三方 Mod。仅供学习、单机以及与朋友的私密房间娱乐使用。

---

## ✨ 它能做什么

游戏里绝大多数小游戏都使用**确定性伪随机数**（由 `SeededRandomManager` 与各台机器的 `GetSeededRandom(ctx)` 派生）。OpenBook 用 Harmony 在关键随机函数上挂钩，直接读取本局将要使用的随机流并提前复算，于是可以在**你下注之前**就把结果算出来，显示在浏览器里的实时面板上。

| 能力 | 说明 |
| --- | --- |
| 🎯 下注前预测 | 每台机器单独预测下一局结果、应押选项、预计倍率，每 0.25 秒刷新 |
| 🃏 桌面卡片实时化 | 面板把预测拆成老虎机卷轴、轮盘号码、Keno 号码球、龙蛋塔楼层、鸭子到达时间等可视化组件 |
| 📢 本桌速报 | 自动从牌桌预测里提炼出 4 条可执行提示，放在页面顶部 |
| 🔍 搜索与筛选 | `/` 聚焦搜索、`Esc` 清空；按牌桌类型一键筛选 |
| 📤 参数导出 | 点网页「导出机器参数」或按 `F9`，把每台机器的配置写为 `prefab_params.json` |
| 🎛️ 游戏内覆盖层 | 按 `F8` 可显示/隐藏旧版 IMGUI 面板（默认隐藏，以网页面板为主）；`F7` 开关提示 |
| 🔒 纯本地 | 只监听 `127.0.0.1`，单文件离线网页，无 CDN、无统计、无外连 |

### 预测覆盖范围

- **确定性复算（下注前可算）**：Crash（爆点）、Dragon Tower（每层安全按钮）、Minesweeper（雷格位置）、HiLo（本轮点数与大小）、Crossy Road（最多安全步数）、Duck Race（各鸭到达时间 → 应押索引）、Slots（每列转出符号与预计中奖）、Keno（揭示顺序、建议选号与命中数）、Money Wheel（定格颜色）、Roulette（出号与稳押建议）、Wheel of Fortune。
- **信息辅助**：Blackjack / Poker / Baccarat 提供牌堆、手牌与牌局状态等实时信息，方便算牌与决策。
- **提示为主**：Plinko、Craps 等依赖物理或逐步状态的玩法只给出相应提示，以游戏内面板为准。
- 预测依赖游戏内部的随机实现；**游戏更新后某些机器可能失效**，此时面板会显示“预测受限/不可用”，欢迎提交 Issue（附上游戏版本与日志）。

---

## 📸 界面预览

> 网页是暗蓝 + 暖金的「私人牌桌」风格：顶部实时连接状态与本桌速报，中间是每台机器的结构化预测卡片，底部是实时动态与导出按钮。

![OpenBook 实时预测面板预览](web/preview.png)

```
┌──────────────────────────────────────────────────────────────────────┐
│ ♠ OPENBOOK  PRIVATE TABLE           ● 实时同步中 · CasinoScene        │
│ 下注之前，答案已在手边。                                              │
│ [牌桌总数 13] [可预测 9] [对局中 0] [最近同步 21:10:05]  [导出机器参数] │
├──────────────────────────────────────────────────────────────────────┤
│ ✦ 本桌速报  SMART PICKS                                              │
│  ● Slots #3   预计中奖 2.5x         ● Roulette #2  押单号 16 (36x)    │
├──────────────────────────────────────────────────────────────────────┤
│ 牌桌预测  [ 搜索牌桌名称、编号或关键词            / ]                 │
│ 全部 · 老虎机 · Keno · 金钱轮盘 · 轮盘 · 鸭子赛跑 · …                 │
│ ┌──────────────┐ ┌──────────────┐ ┌──────────────┐                   │
│ │ 🎰 Slots #3  │ │ 🎡 MoneyWheel │ │ 🎲 Roulette   │  …               │
│ │ 2 3 3 | 1 1 1 │ │ ● Blue        │ │      16       │                  │
│ │ 预计中奖 2.5x │ │ 应选 Blue 3x  │ │ 押单号 16 36x │                  │
│ └──────────────┘ └──────────────┘ └──────────────┘                   │
└──────────────────────────────────────────────────────────────────────┘
```

---

## 🧩 环境要求

| 组件 | 版本 / 说明 |
| --- | --- |
| 系统 | Windows 10 / 11 x64 |
| 游戏 | 《Gamble With Your Friends》（Steam） |
| 加载器 | [BepInEx 5.4.23.5 x64](https://github.com/BepInEx/BepInEx/releases)（已解压到游戏根目录，存在 `BepInEx/core/BepInEx.dll`、`0Harmony.dll` 与 `winhttp.dll`） |
| 编译（仅自行构建需要） | .NET SDK（自带 Roslyn `csc.dll`；本项目在 10.0.405 下验证通过） |
| 前端（仅改网页需要） | Node.js 18+ |

不需要安装其他 Mod；旧的 ModMenu 与本插件完全独立，本项目已移除全部附加菜单。

---

## 🚀 快速开始

### 1. 安装 BepInEx

如果游戏目录里还没有 BepInEx：下载 BepInEx 5.4.x **x64** 发行包，解压到游戏根目录（与 `Gamble With Your Friends.exe` 同级），先启动一次游戏让 BepInEx 生成 `BepInEx/plugins` 等目录，然后退出。

### 2. 安装插件

把编译好的 `OpenBook.dll` 复制到：

```
<游戏目录>/BepInEx/plugins/OpenBook.dll
```

（`OpenBook.dll` 是本地构建产物，不随源码提交；请按下一节「自行编译」生成。）

### 3. 部署网页

把仓库里的 `web/index.html` 复制到：

```
<游戏目录>/BepInEx/config/openbook/index.html
```

> 插件启动时会读取该文件；如果文件不存在，会回退到内置的极简提示页。之后修改网页只需再次覆盖这个文件，**不用重启游戏、不用重新编译**。

### 4. 启动并打开面板

1. 通过 Steam 启动游戏（直接双击 exe 可能因 SteamAPI 初始化失败而卡在网络初始化场景）。
2. 正常进入主菜单 → 开始游戏 → 进入赌场房间，机器加载出来后预测自动出现。
3. 浏览器打开 **<http://127.0.0.1:18765/>**（如果该端口被占用会自动顺延到 `18766–18774`，实际地址写在 `BepInEx/LogOutput.log` 的 `WEBUI listening at ...` 里）。

面板会显示：牌桌总数、可预测数量、对局中数量、最近同步时间；左侧本桌速报与下方按类型排列的牌桌卡片。点「导出机器参数」或按 `F9`，会把当前房间所有机器的参数写入 `BepInEx/config/openbook/prefab_params.json`。

---

## 🔧 自行编译

### 插件（C#）

```powershell
# 在仓库根目录执行；脚本会自动查找 Steam 库与已安装的 .NET SDK
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 也可以手动指定路径（可选）
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Gamble With Your Friends" -Dotnet "C:\Program Files\dotnet\dotnet.exe"
```

脚本做的事情：定位游戏目录（注册表 SteamPath → `steamapps/libraryfolders.vdf` → 常见盘符 `SteamLibrary`）→ 找到带 Roslyn 的 `dotnet.exe` 与 `sdk/<ver>/Roslyn/bincore/csc.dll` → 用游戏 `Managed/` 下的程序集与 `BepInEx/core/` 的 `BepInEx.dll`、`0Harmony.dll` 作为引用，以 `-langversion:9 -nostdlib+` 编译 `src/OpenBookPlugin.cs`，输出 `OpenBook.dll`。

> 依赖的是已安装在游戏目录的 UnityEngine / Assembly-CSharp / Mirror / BepInEx 等 DLL，仓库本身不附带这些二进制文件。

### 前端（单文件网页）

```bash
cd web
node build.v2.mjs      # 由 index.v1.html + panel.v2.js + panel.v2.css 生成 index.html
node check.v2.mjs      # 校验生成脚本语法、必需 DOM id，以及插件源码里没有旧 F10 测试驱动残留
```

`web/build.v2.mjs` 会把 `panel.v2.js` 与 `panel.v2.css` 覆盖/拼接到旧版模板 `web/index.v1.html` 上并写出 `web/index.html`。CI 会检查重新构建后的 `index.html` 与提交版本一致。

---

## 📁 目录结构

```
gwyf-openbook/
├─ src/
│  └─ OpenBookPlugin.cs        # 插件全部源码：反射助手、Harmony 挂钩、预测引擎、覆盖层、导出器、WebUi
├─ web/
│  ├─ index.html               # 构建产物：可直接部署的单文件网页面板
│  ├─ index.v1.html            # 构建输入：旧版基础模板
│  ├─ panel.v2.css             # “Private Table” 主题样式（响应式：1600 三列 / 1100 两列 / 820·430 单列）
│  ├─ panel.v2.js              # v2 渲染逻辑：速报、结构化卡片、搜索/筛选、DOM 差异更新、轮询
│  ├─ build.v2.mjs             # 拼接生成 index.html
│  ├─ check.v2.mjs             # 静态校验
│  ├─ cdp-qa.v2.mjs            # 可选的 Edge 无头回归脚本（需本机游戏运行并另开 CDP:9333）
│  └─ preview.png               # README 中使用的面板预览截图
├─ build.ps1                   # 编译脚本（自动探测游戏目录与 SDK）
├─ LICENSE                     # MIT
├─ SECURITY.md
├─ CONTRIBUTING.md
└─ .github/workflows/ci.yml    # 前端重建一致性与静态校验
```

---

## ⚙️ 工作方式（给开发者的速览）

- **种子**：`SeededRandomManager` 保存存档种子；`GameBase.GetSeededRandom(additionalContext)` 不消耗全局 RNG，而是用当前种子、天数、`gameTurn`、机器坐标和上下文做位混合后返回一个 `System.Random`。
- **挂钩**：插件用 Harmony 对 `Crash.SetCrashPoint`、`Minesweeper.SetMines`、`DragonTower.SetEggs`、`HiLoGame.RollDice`、`CrossyRoad.StartGame`、`Slots.GetWinningPatterns`、`Wheel.FindResult`、`DuckRace.OnDuckFinish`、`CoinFlip.DecideWinner`、`Plinko.OnPuckEnteredPocket`、`Craps.HandleDiceRolled`、`FathF.GetUniqueRandomNumbers` 等方法做前后置拦截，一方面复算预测，另一方面在实际结果出现时记录 `VERIFY` 对照日志。
- **牌桌**：对 Blackjack / Poker / Baccarat 通过反射读取私有 `deck` / 手牌同步列表等字段，实时给出牌面与点数信息。
- **鸭子赛跑**：原版 `DuckRaceDuck` 的两个协程共享同一个 `System.Random`（叫声协程会吃掉步长随机数，导致直接回放不确定），插件用前缀替换 `DuckQuackRoutine` 改用独立随机源，使比赛流变为纯 `步长, 延迟, 步长, 延迟…`，从而可在下注前模拟到达时间。
- **Slots**：按 `SlotReel` 的几何（`_symbolPosY`、`_step`、`_reelLenght`、`_botY`、`atlas.Length`）与 `seed → _currentSeed` 的哈希公式重放每卷轴停下的符号。
- **Keno**：共享全局 `SeededRandomManager` 流，通过克隆 `System.Random` 内部状态模拟 `Range` 序列；若期间有别处消耗全局随机流可能偏差，面板会提示先按预测选号。
- **网页**：插件内 `TcpListener` 只绑定 `IPAddress.Loopback`，每 0.25 秒把 `{seq,ready,scene,time,hints,entries}` 写入快照；`GET /` 返回网页、`GET /api/state` 返回快照、`POST /api/export` 触发主线程导出。没有 `Access-Control-Allow-Origin` 跨域头、没有外网绑定。

---

## ❓ 常见问题

**Q：网页打不开 / 一直显示“连接中”？** 先确认游戏已经进入赌场场景且日志里有 `WEBUI listening at http://127.0.0.1:18765/`；若端口被占用会顺延，请以日志里的实际端口为准。

**Q：预测和实际结果不一致？** 看 `BepInEx/LogOutput.log` 里带 `VERIFY` 的行（会同时打印预测值与实际值）。预测基于游戏当前版本的随机实现；若游戏更新或装着其他改随机逻辑的 Mod，可能导致偏差。

**Q：为什么黑杰克/扑克没有下注前“必赢”预测？** 它们使用多副牌洗牌与多轮抽牌，插件提供的是牌堆与手牌实时信息（相当于算牌辅助），而不是固定结果预测。

**Q：插件是怎么拿到“答案”的？** 它没有改游戏文件，也没有向服务器发包——只是把游戏本来就已经确定、但还没展示给你的随机结果提前算出来，显示在**你自己的浏览器**里。不过它确实依赖读取本机游戏进程的内存并挂钩随机函数，请在单机或与朋友的私人房间里使用，尊重其他玩家的游戏体验。

**Q：会修改我的存档吗？** 不会。插件只读游戏内存并把导出文件写到 `BepInEx/config/openbook/`。

---

## 📄 许可与致谢

- 代码以 [MIT License](LICENSE) 开源。
- 感谢 [BepInEx](https://github.com/BepInEx/BepInEx) 与 [Harmony](https://github.com/pardeike/Harmony) 提供的加载与挂钩基础设施。
- 感谢每一位提交 Issue / PR 的玩家。

---

<sub>English summary: OpenBook is an unofficial BepInEx 5 plugin plus a local single-file web dashboard for *Gamble With Your Friends*. It recomputes deterministic PRNG outcomes of each casino machine before you bet, shows per-machine predictions on http://127.0.0.1:18765/ (loopback only), and can export machine parameters to JSON. Source only — no game files are included. MIT licensed.</sub>
