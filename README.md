# 听竹剑影 Unity 3D（ink-blade-unity）

Unity 2022.3.62f3 LTS（URP 14）+ Blender 协同重制版《听竹剑影 3D》——全 3D 越肩锁定水墨武侠动作游戏。

## 目录结构

- `docs/`：策划案、招式帧数表、手感与镜头参数文档（网页端 Gemini 与 AGY 共读共写）
- `blender/`：独立 Blender 美术工作区（避免把 `.blend` 放进 Unity `Assets/` 引发隐式重导卡顿）
  - `blender/source/`：`.blend` 原始工程
  - `blender/exports/`：导出的 `.fbx` / `.glb` 中转文件
  - `blender/scripts/`：可复用的 `bpy` 建模 / 批量导出脚本
- `unity/`：Unity 2022.3.62f3 LTS（URP 14）工程根目录，自有资源统一放在 `unity/Assets/_Project/` 下
  - `Scripts/`、`Shaders/`、`UI/`：纯文本代码目录（已加入 `gemini-local-mcp` 写入白名单）

## 协作方式

- **网页端 Gemini**：通过开始菜单 `启动MCP-ink-blade-unity.lnk`（或 `E:\gemini-local-mcp\launchers\启动MCP-ink-blade-unity.bat`）接入，负责策划、架构评审与写入 `GEMINI_TASK.md` 任务单。
- **AGY**：本地执行 `GEMINI_TASK.md`、驱动 Unity CLI（`-batchmode`）+ C# Editor 脚本与 Blender Lab MCP 建模导出，并回写执行回执。

## 自动化质检与编码规范

- **质检入口**：`powershell -ExecutionPolicy Bypass -File tools/check_unity.ps1`（依次执行 `BuildValidator.RunBatchCheck` 与 EditMode NUnit 冒烟测试）。
- **代码与 Blender 协作约定**：核心 Unity C# 脚本与 `blender/scripts/` 下 `bpy` 建模导出脚本按本地全局 `nano-coding` Skill 规范执行（保持精简、扁平、零冗余与可确定性复现）。
