# 808s&Genetics QoL Mod (`v1.1.1`)

为 Steam 解谜游戏 **《808s&Genetics》**（AppID `2550630`）制作的轻量级 BepInEx 5 体验增强 Mod，主打**纯鼠标操作**与**贴合原版画风的极简竖排 UI**。

> **制作与维护说明**
> - 本 Mod 由 **Gemini Neon** 制作完成。
> - 本仓库**可能不定期维护**，不保证及时跟进后续游戏更新或修复全部反馈问题。
> - 完整单文件源码（`GeneticsQoLPlugin.cs`）与零依赖编译脚本（`build.ps1`）已全部开源；**如有使用问题、版本适配或个性化需求，建议使用者直接将 `GeneticsQoLPlugin.cs` 交给任意 AI 自行维护与修改。**

---

## 功能特性

1. **纯鼠标批量多选 + 键鼠兼容**
   - 左键单击：单选格子。
   - 左键拖拽框选：直接在盘面或空白处拖拽框选多个格子。
   - `Ctrl + 左键` / `Ctrl + 拖拽`：加选或反选不相邻的格子。
   - 多选状态下点击基因型按钮、原版标记、`清空` 或右键点击已选格，都会**批量作用于全部选中格**。
2. **格内候选基因型（笔记模式）**
   - 点击右侧 **`候选[Tab]`** 按钮，或按 **`Tab`** / **`C`** 键快速切换候选 / 正式模式（开启时按钮切换为原版黄色高亮 `候选中`；快捷键可在 `BepInEx/config/com.local.808sgenetics.qol.cfg` 中自定义）。
   - 候选模式下点击下方基因型按钮，可对选中空格批量**添加 / 再次点击移除**候选基因型；自动校验预设表现型颜色，不覆盖正式填入的格子，并根据格底明暗自动调整字色。
   - 填入正式基因型时自动隐藏候选；清空或撤销时可完整恢复。
3. **候选显性基因计数**
   - 在每行、每列原版计数数字旁实时追加括号小字，统计口径为：**正式格显性数 + 已填候选格显性数**。
   - 单值显示如 `(4)`，有波动时显示区间如 `(4~5)`；下限超目标标红预警、精确等于目标标绿、待定显示蓝色。
4. **棋盘与画板完全解耦的独立撤销**
   - **推理区** `撤销` / `重做`（及 `Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z`）：**仅**撤回/重做填入的基因型、候选笔记、原版蓝字标记与清空操作（最多 200 步）。
   - **画板区** `撤笔`：**仅**撤回上一笔手绘/擦除或 `清画` 操作（最多 100 步），与棋盘完全互不影响。
5. **局内自由手绘画笔草稿层**
   - 点击 **`画笔`** 按钮（或任意色块）开启画笔，提供原版配色 **红 / 蓝 / 绿 / 黑** 4 色。
   - 左键拖拽绘制，右键拖拽擦除，点击 **`清画`** 一键清空（支持 `撤笔` 恢复）。
   - 关闭画笔后线条留在屏幕上，且**不阻挡正常点选格子**。
6. **贴近原版画风 + 右侧双组独立竖排 UI**
   - 自动采样原游戏按钮的纹理、阴影、描边、悬停缩放手感与 `ColorManager` 调色板。
   - 拆分为 **`推理`** 与 **`画板`** 两组无底板独立竖排按钮停靠右侧，拖动各自小标题即可自由挪动位置。
7. **支持自由拖动调整窗口大小与最大化**
   - 自动为窗口启用 `WS_THICKFRAME | WS_MAXIMIZEBOX`（从全屏切回窗口时也会自动恢复）。
   - 自动将 `CanvasScaler` 切换为 `Expand`，画板层居中锁定 16:9 比例，调整窗口大小或比例时 UI 不裁切、线条不拉伸。

---

## 安装方法

1. 前往 [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases) 下载 **BepInEx 5.4.x（`win_x64`）** 压缩包，解压到《808s&Genetics》游戏根目录（与 `808s&Genetics.exe` 同级）。
2. 从本仓库 [Releases](../../releases) 下载 `808sGeneticsQoL-v1.1.1.zip`，将其中的 `BepInEx/plugins/GeneticsQoL.dll` 放到游戏目录下的 `BepInEx/plugins/` 中。
3. 正常启动游戏即可生效（如首次安装未生效，重启一次游戏）。

**卸载方式**：删除游戏目录下的 `BepInEx/plugins/GeneticsQoL.dll`（或连同 `winhttp.dll`、`doorstop_config.ini`、`BepInEx/` 一并删除）。

---

## 自行修改与编译（AI 友好）

本 Mod 为**单文件 C# 5.0 源码**，无需安装 Visual Studio 或 .NET SDK，直接使用 Windows 自带的 `csc.exe` 即可编译：

1. 直接编辑 [GeneticsQoLPlugin.cs](./GeneticsQoLPlugin.cs)（或将其发给 AI 说明你想修改的功能）。
2. 在 PowerShell 中运行：
   ```powershell
   .\build.ps1
   # 若游戏不在常见 Steam 路径，可显式指定目录：
   .\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\808s&Genetics"
   ```
3. 脚本会自动编译并将 `GeneticsQoL.dll` 复制到游戏的 `BepInEx/plugins/` 目录。

> 注意：源码使用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` 编译，**请保持 C# 5.0 语法**（不要使用 `?.`、`$""`、`nameof`、`=>` 表达式体等 C# 6+ 语法）。

---

## English Summary

A lightweight **BepInEx 5 (x64 Mono)** QoL mod for **808s&Genetics** (`AppID 2550630`) focused on mouse-first ergonomics and native visual styling:
- Mouse drag marquee & `Ctrl+Click` batch multi-selection
- Candidate genotype notes with batch toggle (`Tab` / `C`, configurable in `BepInEx/config/com.local.808sgenetics.qol.cfg`) & phenotype filtering
- Live candidate-aware dominant-allele row/column counters (e.g. `(4)` / `(4~5)`)
- Decoupled board undo/redo (`Ctrl+Z` / `Ctrl+Y`) and freehand pencil undo (`撤笔`)
- Freehand 4-color drawing overlay (left-drag draw, right-drag erase, click-through when off)
- Native-styled right-side vertical button groups (`推理` / `画板`, independently draggable)
- Resizable game window (`WS_THICKFRAME | WS_MAXIMIZEBOX`) with `CanvasScaler.Expand`

**Author & Maintenance:** Made with **Gemini Neon**. Maintained intermittently — full single-file C# 5.0 source (`GeneticsQoLPlugin.cs`) and `build.ps1` are provided so users can easily maintain or customize it with any AI.

---

## License

[MIT License](./LICENSE)
