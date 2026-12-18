# 参与贡献

欢迎提交 Issue 与 Pull Request！

## 开发环境

- Windows 10/11 x64
- 游戏《Gamble With Your Friends》（Steam 正版）
- BepInEx 5.4.23.5 x64（安装到游戏目录，需包含 `BepInEx/core/BepInEx.dll` 与 `0Harmony.dll`）
- .NET SDK（包含 Roslyn 的 `csc.dll`；本项目在 10.0.405 下验证）
- Node.js 18+（仅用于重建、校验前端）

## 编译插件

```powershell
# 自动探测 Steam 库中的游戏目录
powershell -ExecutionPolicy Bypass -File .\build.ps1
# 手动指定游戏目录 / dotnet
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Gamble With Your Friends" -Dotnet "C:\Program Files\dotnet\dotnet.exe"
```

成功后在仓库根目录生成 `OpenBook.dll`。部署时将其复制到游戏的 `BepInEx/plugins/OpenBook.dll`（覆盖前先退出游戏）。

## 前端开发

```bash
cd web
# 由 index.v1.html + panel.v2.js + panel.v2.css 生成单文件 index.html
node build.v2.mjs
# 语法与必需 DOM 校验
node check.v2.mjs
```

- 改样式或交互时改 `panel.v2.css` / `panel.v2.js`，然后重新运行 `build.v2.mjs`，不要直接手改生成的 `index.html`。
- `index.v1.html` 是构建输入（旧版基础模板），请保留。
- 修改完把 `index.html` 复制到 `BepInEx/config/openbook/index.html`（服务每次请求都会重新读盘，无需重启游戏）。

## 提交 PR 前

- 运行 `node web/check.v2.mjs`，确保前端校验通过；如改了插件源码请确认 `build.ps1` 重新编译成功（`csc exit=0`）。
- **不要提交**：游戏本体文件、反编译源码（如 `gwyf-src/`）、存档、日志、`prefab_params*.json`、任何 `*.bak*` 备份或未公开的第三方 Mod。
- 新功能请尽量小步、可复现；涉及新小游戏的预测时，请在 PR 描述里说明随机数来源与验证方式。
